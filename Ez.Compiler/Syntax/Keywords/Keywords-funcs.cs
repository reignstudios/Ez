namespace Ez;

public class FuncDefine : KeyDefine
{
	public Parameter[]? parameters;
	//public Node? typeNode;

	internal bool isUsedByOtherModules;

	public FuncDefine(
		Module? ownModule,
		KeyDefine? ownDefine,
		CodeScope? ownScope,
		Token keyToken,
		Token? meToken,
		Token nameToken,
		Token[]? genericTokens,
		Parameter[]? parameters,
		Attribute[]? attributes,
		Node? typeNode
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		keyToken,
		meToken,
		nameToken,
		genericTokens,
		typeNode,
		attributes
	)
	{
		this.parameters = parameters;
		//this.typeNode = typeNode;
	}

	public override void injectPostResolve(Module? ownModule, CodeScope? ownScope, Node? context)
	{
		if (this.keyToken.kind == Token.Kind.InitKeyword)
		{
			if (this.ownDefine == null) throw new Compiler.Error("Failed to inject init setup code: OwnDefine is null");
			if (this.definition is not CodeScope codeDef) throw new Compiler.Error("Failed to inject init setup code: Definition is not a CodeScope");

			switch (this.ownDefine.keyToken.kind)
			{
				case Token.Kind.StructKeyword:
					//this.injectUnsetMemberDefaults(codeDef);
					this.injectMeStackVariable(codeDef);
					this.injectMeReturn(codeDef);
					break;

				case Token.Kind.ObjectKeyword:
					//this.injectUnsetMemberDefaults(codeDef);
					this.injectMeHeapVariable(codeDef);
					this.injectMeReturn(codeDef);
					break;

				case Token.Kind.EntityKeyword:
					this.injectEntitySetup(codeDef);
					this.injectMeHeapVariable(codeDef);
					//this.injectUnsetMemberDefaults(codeDef);
					this.injectMeReturn(codeDef);
					break;

				//case Token.Kind.PieceKeyword:
				//case Token.Kind.TupleKeyword:
				//	this.injectUnsetMemberDefaults(codeDef);
				//	break;

				default:
					throw new Compiler.Error("Failed to inject init setup code: Invalid type kind.");
			}
		}

		base.injectPostResolve(ownModule, ownScope, context);
	}

	private void injectMeStackVariable(CodeScope codeDef, int line = 0)
	{
		var varToken = Token.VarKeyword(line);
		var meToken = Token.MeKeyword(line);

		var tyepName = this.getTypeName();
		if (tyepName == null) throw new Compiler.Error("Failed to inject init setup code: Type node is null.");

		// Ez: `var me Type`
		var meVarDef = new VarDefine(
			this.ownModule,
			this,
			codeDef,
			varToken,
			null,
			meToken,
			tyepName,
			null, null, null
		);

		codeDef.insertNode(meVarDef);
		meVarDef.resolveStructure(this.ownModule, codeDef, null);
	}

	private void injectMeHeapVariable(CodeScope codeDef, int line = 0)
	{
		var varToken = Token.VarKeyword(line);
		var cModuleToken = Token.C(line);
		var sizeofToken = Token.C_sizeof(line);
		var libModuleToken = Token.C_Lib(line);
		var mallocToken = Token.C_Lib_malloc(line);

		var meToken = Token.MeKeyword(line);
		var dotOpToken = Token.DotOperator(line);
		var equalOpToken = Token.EqualOperator(line);

		var openParamToken = Token.OpenParameter(line);
		var closeParamToken = Token.CloseParameter(line);

		var meTypeName = this.getTypeName(); // NOTE: We depend on `init` overload to get TypeName here?
		//var meTypeName = this.ownDefine.getTypeName();
		if (meTypeName == null) throw new Compiler.Error("Failed to inject init setup code: Type node is null.");

		// Ez: `var me Type = C.Lib.malloc(C.Lib.sizeof(Type))`
		var meVarDef = new VarDefine(
			this.ownModule,
			this,
			codeDef,
			varToken,
			null,
			meToken,
			meTypeName,//this.typeDefine!.typeName,
			null, null,
			new Assignment(
				equalOpToken,
				new Call(
					new Operator(
						dotOpToken,
						new Operator(
							dotOpToken,
							new TypeName(cModuleToken, null, null),
							new TypeName(libModuleToken, null, null)
						),
						new Name(mallocToken)
					),
					openParamToken,
					closeParamToken,
					new Node[]
					{
						new Call(
							new Operator(
								dotOpToken,
								new Operator(
									dotOpToken,
									new TypeName(cModuleToken, null, null),
									new TypeName(libModuleToken, null, null)
								),
								new Name(sizeofToken)
							),
							openParamToken,
							closeParamToken,
							new Node[] { meTypeName }
						)
					}
				)
			)
		);

		codeDef.insertNode(meVarDef);
		meVarDef.resolveStructure(this.ownModule, codeDef, null);
	}

	private void injectUnsetMemberDefaults(CodeScope codeDef, int line = 0)
	{
		var typeScope = this.ownDefine!.definition as CodeScope;
		if (typeScope == null) throw new Compiler.Error($"Failed to inject unset member defaults for {this.ownDefine!.nameToken.toText()}: Invalid definition scope.");
		if (typeScope.varDefines.IsNullOrEmpty()) return;

		var meToken = Token.MeKeyword(line);
		var eqOpToken = Token.EqualOperator(line);
		var nilToken = Token.NoneLiteral(line);
		var zeroToken = Token.ZeroLiteral(line);
		var dotOpToken = Token.DotOperator(line);

		// Go through all the variables of the type.
		var missingAssignmentNodes = new Node[] { };
		foreach (var varDef in typeScope.varDefines!)
		{
			if (!varDef.isMember()) continue;
			if (varDef.hasAttribute<UnsetAttribute>()) continue; // Explicitly skip `@unset` definitions.

			var varTypeName = varDef.getTypeName()!;
			var varTypeDef = varDef.getTypeDefine();
			if (varTypeName == null) throw new Compiler.Error($"Failed to get varDef's TypeName: {varDef.nameToken.toText()}");
			if (varTypeDef == null) throw new Compiler.Error($"Failed to get varDef's TypeDefine: {varDef.nameToken.toText()}");

			//System.Console.WriteLine($"??--------->> var {varDef.nameToken.toText()} {varTypeName.token.toText()} ---- {this.ownDefine!.nameToken.toText()}");

			// See if the init function has explictly assigned them or not.
			var hasAssignedVarDef = false;
			foreach (var node in codeDef.nodes)
			{
				if (node is Operator eqEper && eqEper.token.kind == Token.Kind.EqualOperator)
				{
					if (eqEper.nodeA is not Operator dotOper || dotOper.token.kind != Token.Kind.DotOperator) continue;
					if (dotOper.nodeA is not Name meName || meName.token.kind != Token.Kind.MeKeyword) continue;
					//if (dotOper.nodeB is not Name memberNode || memberNode.token.kind != Token.Kind.LowerCaseWord) continue;
					if (dotOper.nodeB is not Name memberName) continue;

					//var memberTypeDef = memberName.getTypeDefine();
					//if (memberTypeDef == null) throw new Compiler.Error($"Failed to get varDef's TypeDefine: {varDef.nameToken.toText()}");

					if (varDef.nameToken.isText(memberName.token))
					{
						//System.Console.WriteLine($"----------->> ?? >>> {varTypeName.token.toText()}");
						hasAssignedVarDef = true;
						//break; // HACK: For now just assume a simple flat assignment with no branches or loops.
					}
				}
			}

			if (!hasAssignedVarDef)
			{
				System.Console.WriteLine($"----------->> var {varDef.nameToken.toText()} {varTypeName.token.toText()} ---- {this.ownDefine!.nameToken.toText()}");

				var assignToken = varTypeDef.isPointerWhenMember() ? nilToken : zeroToken;
				var assignNode = new Operator(
					eqOpToken,
					new Operator(
						dotOpToken,
						new Name(meToken),
						new Name(varDef.nameToken)
					),
					new Literal(assignToken)
				);

				// Ez: `me.member = <default>`
				missingAssignmentNodes = missingAssignmentNodes.Add(assignNode);
				//codeDef.insertNode(assignNode);
			}
		}

		if (missingAssignmentNodes.Length > 0)
		{
			codeDef.insertNodes(missingAssignmentNodes);
		}
	}

	private void injectMeReturn(CodeScope codeDef, int line = 0)
	{
		var returnToken = Token.ReturnKeyword(line);
		var meToken = Token.MeKeyword(line);

		// Ez: `return me`
		codeDef.addNode(
			new ReturnAction(
				this.ownModule,
				this,
				codeDef,
				returnToken,
				new Name(meToken)
			)
		);
	}

	private void injectEntitySetup(CodeScope codeDef, int line = 0)
	{
		var entityArrayToken = Token.Name("entityArray", line);
		var entityIndexToken = Token.Name("entityIndex", line);
		var entityCountToken = Token.Name("entityCount", line);

		var meToken = Token.MeKeyword(line);
		var dotOpToken = Token.DotOperator(line);
		
		var mulOpToken = Token.MultiplyOperator(line);
		var plusOpToken = Token.PlusOperator(line);
		var equalOpToken = Token.EqualOperator(line);

		var openBracketToken = Token.OpenBracket(line);
		var closeBracketToken = Token.CloseBracket(line);
		var openParamToken = Token.OpenParameter(line);
		var closeParamToken = Token.CloseParameter(line);

		var oneLitToken = Token.OneLiteral(line);

		var nodes = new Node[]
		{
			// Ez: `me.entityIndex = entityCount`
			new Operator(
				equalOpToken,
				new Operator(
					dotOpToken,
					new Name(meToken),
					new Name(entityIndexToken)
				),
				new Name(entityCountToken)
			),
			// Ez: `entityCount = entityCount + 1`
			new Operator(
				equalOpToken,
				new Name(entityCountToken),
				new Operator(
					plusOpToken,
					new Name(entityCountToken),
					new Literal(oneLitToken)
				)
			)
		};

		if (this.ownDefine!.definition is CodeScope typeCodeDef && typeCodeDef.varDefines != null)
		{
			var cModuleToken = Token.C(line);
			var libModuleToken = Token.C_Lib(line);
			var reallocToken = Token.C_Lib_realloc(line);
			var sizeofToken = Token.C_sizeof(line);
			var toVoidPtrToken = Token.Name("toVoidPtr", line);

			// Ez:
			//	```
			//	entityArray = C.Lib.realloc(
			//		C.toVoidPtr(EntityType.entityArray),
			//		entityCount * C.Lib.sizeof(EntityType)
			//	)
			//	```
			var entityTypeName = new TypeName(this.ownDefine.nameToken, null, null);
			nodes = nodes.Add(
				new Operator(
					equalOpToken,
					new Name(entityArrayToken),
					new Call(
						new Operator(
							dotOpToken,
							new Operator(
								dotOpToken,
								new TypeName(cModuleToken, null, null),
								new TypeName(libModuleToken, null, null)
							),
							new Name(reallocToken)
						),
						openParamToken,
						closeParamToken,
						new Node[]
						{
							new Call(
								new Operator(
									dotOpToken,
									new TypeName(cModuleToken, null, null),
									new Name(toVoidPtrToken)
								),
								openParamToken,
								closeParamToken,
								new Node[]
								{
									new Operator(
										dotOpToken,
										entityTypeName,
										new Name(entityArrayToken)
									)
								}
							),
							new Operator(
								mulOpToken,
								new Name(entityCountToken),
								new Call(
									new Operator(
										dotOpToken,
										new Operator(
											dotOpToken,
											new TypeName(cModuleToken, null, null),
											new TypeName(libModuleToken, null, null)
										),
										new Name(sizeofToken)
									),
									openParamToken,
									closeParamToken,
									new Node[] { entityTypeName }
								)
							)
						}
					)
				)
			);

			// Ez: `entityArray[me.entityIndex] = me`
			nodes = nodes.Add(
				new Operator(
					equalOpToken,
					new Bracket(
						new Name(entityArrayToken),
						openBracketToken,
						closeBracketToken,
						new Node[]
						{
							new Operator(
								dotOpToken,
								new Name(meToken),
								new Name(entityIndexToken)
							)
						}
					),
					new Name(meToken)
				)
			);

			foreach (var varDef in typeCodeDef.varDefines)
			{
				var varTypeDef = varDef.getTypeDefine()!;
				if (varDef.meToken != null && varTypeDef.keyToken.kind == Token.Kind.AspectKeyword)
				{
					var aspectNameToken = Token.Name(varDef.getAspectsName(), line);

					var varNameToken = varDef.nameToken;
					var varTypeToken = varTypeDef.nameToken;

					// Ez: `varAspects = C.Lib.realloc(varAspects, entityCount * C.Lib.sizeof(VarType))`
					nodes = nodes.Add(
						new Operator(
							equalOpToken,
							new Name(aspectNameToken),
							new Call(
								new Operator(
									dotOpToken,
									new Operator(
										dotOpToken,
										new TypeName(cModuleToken, null, null),
										new TypeName(libModuleToken, null, null)
									),
									new Name(reallocToken)
								),
								openParamToken,
								closeParamToken,
								new Node[]
								{
									new Name(aspectNameToken),
									new Operator(
										mulOpToken,
										new Name(entityCountToken),
										new Call(
											new Operator(
												dotOpToken,
												new Operator(
													dotOpToken,
													new TypeName(cModuleToken, null, null),
													new TypeName(libModuleToken, null, null)
												),
												new Name(sizeofToken)
											),
											openParamToken,
											closeParamToken,
											new Node[] { new TypeName(varTypeToken, null, null) }
										)
									)
								}
							)
						)
					);

					// Ez: `me.var = varAspects[me.entityIndex]`
					nodes = nodes.Add(
						new Operator(
							equalOpToken,
							new Operator(
								dotOpToken,
								new Name(meToken),
								new Name(varNameToken)
							),
							new Bracket(
								new Name(aspectNameToken),
								openBracketToken,
								closeBracketToken,
								new Node[]
								{
									new Operator(
										dotOpToken,
										new Name(meToken),
										new Name(entityIndexToken)
									)
								}
							)
						)
					);
				}
			}

			codeDef.insertNodes(nodes);
		}
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		if (this.parameters != null)
		{
			foreach (var param in this.parameters)
			{
				param.resolveStructure(ownModule, ownScope, null);
			}
		}

		base.resolveStructure(ownModule, ownScope, null);
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		if (this.parameters != null)
		{
			foreach (var param in this.parameters)
			{
				param.resolveStatements(ownModule, ownScope, null, caller);
			}
		}

		base.resolveStatements(ownModule, ownScope, null, caller);
	}

	// ---

	public bool hasMatchingMeParameter(TypeDefine typeDef)
	{
		if (this.meToken == null) return false;
		if (this.ownDefine == null) return false;
		if (this.ownDefine is not TypeDefine ownTypeDef) return false;

		if (ownTypeDef.isNumeric && typeDef.isNumeric) return true; // NOTE: Special exception - We ALWAYS match Numeric types (regardless of Int or Num).
		if (ownTypeDef != typeDef) return false;

		return true; // Match!
	}

	public bool hasMatchingParameter(int index, TypeDefine typeDef)
	{
		if (this.parameters == null) return false;
		if (this.parameters.Length != 1) return false;

		var param = this.parameters[index];
		var paramTypeDef = param.getTypeDefine();
		if (paramTypeDef == null) throw new Compiler.Error($"Parameter TypeDefine is null: {param.nameToken.toText()}");

		if (paramTypeDef.isNumeric && typeDef.isNumeric) return true; // NOTE: Special exception - We ALWAYS match Numeric types (regardless of Int or Num).
		if (paramTypeDef != typeDef) return false;

		return true; // Match!
	}

	public bool hasMatchingMeParameters(TypeDefine typeDefA, TypeDefine typeDefB)
	{
		var typeADefine = typeDefA.getTypeDefine();
		var typeBDefine = typeDefB.getTypeDefine();

		if (typeADefine == null) throw new Compiler.Error($"A TypeDefine is null: {typeDefA.nameToken.toText()}");
		if (typeBDefine == null) throw new Compiler.Error($"B TypeDefine is null: {typeDefB.nameToken.toText()}");

		if (!this.hasMatchingMeParameter(typeADefine)) return false;
		if (!this.hasMatchingParameter(0, typeBDefine)) return false;

		return true; // Match!
	}

	public bool hasMatchingParameters(Call call)
	{
		//Console.WriteLine($"> MATCHING: {call.openToken.toError()}");

		if (this.parameters == null && call.arguments != null) return false;
		if (this.parameters != null && call.arguments == null) return false;

		if (this.parameters == null && call.arguments == null) return true; // Match!

		if (this.parameters != null && call.arguments != null)
		{
			if (this.parameters.Length != call.arguments.Length) return false;

			for (int i = 0; i < this.parameters.Length; ++i)
			{
				var param = this.parameters[i];
				var paramTypeDef = param.getTypeDefine()!.getTypeDefine(); // HACK TODO: Make `getActualTypeDefine()` to find aliased type.
				if (paramTypeDef == null) throw new Compiler.Error("Parameter TypeDefine is null.");

				// NOTE: Special Exception - We ALWAYS match Void parameters to ANY argument.
				if (paramTypeDef == Compiler.literalType_C_Void) continue;

				var arg = call.arguments[i];
				var argTypeDef = arg.getTypeDefine()!.getTypeDefine(); // HACK TODO: Make `getActualTypeDefine()` to find aliased type.
				if (argTypeDef == null) throw new Compiler.Error("Argument TypeDefine is null.");

				// Special Exception: All all numeric types to pass to each-other.
				if (paramTypeDef.isNumeric && argTypeDef.isNumeric) continue;

				var argTypeName = argTypeDef.getTypeName();
				var paramTypeName = param.getTypeName();

				// Special Exception: Match Ez Text to C Char* and visa-versa.
				if (paramTypeName!.isTextual() && argTypeName!.isTextual()) continue;

				// Special Exception: We allow `nil` to be passed to any nilable parameter.
				if (paramTypeName!.isNilable() && argTypeName!.isNilable()) continue;

				// Otherwise.. check if types match!
				if (argTypeDef != paramTypeDef) return false;
			}
		}

		return true; // Match!
	}
}
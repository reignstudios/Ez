namespace Ez;

public class FuncDefine : KeyDefine
{
	public Parameter[]? parameters;
	public Token? returnKeyToken;
	//public Node? typeNode;

	internal bool isUsedByOtherModules;

	public bool isRefReturn() { return this.returnKeyToken?.kind == Token.Kind.RefKeyword; }
	public bool isOutReturn() { return this.returnKeyToken?.kind == Token.Kind.OutKeyword; }

	public FuncDefine(
		Module? ownModule,
		KeyDefine? ownDefine,
		CodeScope? ownScope,
		Token keyToken,
		Token? meToken,
		Token nameToken,
		Parameter[]? parameters,
		Attribute[]? attributes,
		Token? returnKeyToken,
		Node? typeNode
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		keyToken,
		meToken,
		nameToken,
		typeNode,
		attributes
	)
	{
		this.parameters = parameters;
		this.returnKeyToken = returnKeyToken;
		//this.typeNode = typeNode;
	}

	public bool isIndirectRefReturn(TypeName? resolvedTypeName = null)
	{
		var checkTypeName = resolvedTypeName ?? this.typeName;
		return Parameter.isIndirectRefType(this.isRefReturn(), checkTypeName);
	}

	public override bool hasMemoryAddress()
	{
		return this.isIndirectRefReturn();
	}

	public override int getPointerDepth(DefineContext context, int depth)
	{
		return base.getPointerDepth(context, depth) + (this.isIndirectRefReturn() ? 1 : 0);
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

	private void injectMeStackVariable(CodeScope codeDef)
	{
		var tyepName = this.getTypeName();
		if (tyepName == null) throw new Compiler.Error("Failed to inject init setup code: Type node is null.");

		// Ez: `var me Type`
		var meVarDef = new VarDefine(
			this.ownModule,
			this,
			codeDef,
			Token.VarKeyword,
			null,
			Token.MeKeyword,
			tyepName,
			null, null
		);

		codeDef.insertNode(meVarDef);
		meVarDef.resolveStructure(this.ownModule, codeDef, null);
	}

	private void injectMeHeapVariable(CodeScope codeDef)
	{
		//var meTypeName = this.ownDefine.getTypeName();
		var meTypeName = this.getTypeName(); // NOTE: We depend on `init` overload to get TypeName here?
		if (meTypeName == null) throw new Compiler.Error("Failed to inject init setup code: Type node is null.");

		var meKeyToken = (this.ownDefine?.keyToken.kind == Token.Kind.EntityKeyword)
			? Token.RefKeyword
			: Token.OutKeyword;

		// Ez: `out/ref me Type = C.Lib.malloc(C.Lib.sizeof(Type))`
		var meVarDef = new VarDefine(
			this.ownModule,
			this,
			codeDef,
			meKeyToken,
			null,
			Token.MeKeyword,
			meTypeName,//this.typeDefine!.typeName,
			null,
			new Assignment(
				Token.EqualOperator,
				new Call(
					new DotOperator(
						Token.DotOperator,
						new DotOperator(
							Token.DotOperator,
							new TypeName(Token.C, null, null),
							new TypeName(Token.C_Lib, null, null)
						),
						new Name(Token.C_Lib_malloc)
					),
					Token.OpenParameter,
					Token.CloseParameter,
					new Node[]
					{
						new Call(
							new DotOperator(
								Token.DotOperator,
								new DotOperator(
									Token.DotOperator,
									new TypeName(Token.C, null, null),
									new TypeName(Token.C_Lib, null, null)
								),
								new Name(Token.C_sizeof)
							),
							Token.OpenParameter,
							Token.CloseParameter,
							new Node[] { meTypeName }
						)
					}
				)
			)
		);

		codeDef.insertNode(meVarDef);
		meVarDef.resolveStructure(this.ownModule, codeDef, null);
	}

	private void injectUnsetMemberDefaults(CodeScope codeDef)
	{
		var typeScope = this.ownDefine!.definition as CodeScope;
		if (typeScope == null) throw new Compiler.Error($"Failed to inject unset member defaults for {this.ownDefine!.nameToken.toText()}: Invalid definition scope.");
		if (typeScope.varDefines.IsNullOrEmpty()) return;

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
				if (node is BinaryOperator eqEper && eqEper.token.kind == Token.Kind.EqualOperator)
				{
					if (eqEper.nodeA is not DotOperator dotOper) continue;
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

				var assignToken = varTypeDef.isPointerWhenMember() ? Token.NoneLiteral : Token.ZeroLiteral;
				var assignNode = new BinaryOperator(
					Token.EqualOperator,
					new DotOperator(
						Token.DotOperator,
						new Name(Token.MeKeyword),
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

	private void injectMeReturn(CodeScope codeDef)
	{
		var returnToken = Token.ReturnKeyword;

		// Ez: `return me`
		codeDef.addNode(
			new ReturnAction(
				this.ownModule,
				this,
				codeDef,
				returnToken,
				new Name(Token.MeKeyword)
			)
		);
	}

	private void injectEntitySetup(CodeScope codeDef)
	{
		var nodes = new Node[]
		{
			// Ez: `me.entityIndex = entityCount`
			new BinaryOperator(
				Token.EqualOperator,
				new DotOperator(
					Token.DotOperator,
					new Name(Token.MeKeyword),
					new Name(TypeDefine.entityIndex_NameToken)
				),
				new Name(TypeDefine.entityCount_NameToken)
			),
			// Ez: `entityCount = entityCount + 1`
			new BinaryOperator(
				Token.EqualOperator,
				new Name(TypeDefine.entityCount_NameToken),
				new BinaryOperator(
					Token.PlusOperator,
					new Name(TypeDefine.entityCount_NameToken),
					new Literal(Token.OneLiteral)
				)
			)
		};

		if (this.ownDefine!.definition is CodeScope typeCodeDef && typeCodeDef.varDefines != null)
		{
			// Ez:
			//	```
			//	entityArray = C.Lib.realloc(
			//		C.toVoidPtr(EntityType.entityArray),
			//		entityCount * C.Lib.sizeof(EntityType)
			//	)
			//	```
			var entityTypeName = new TypeName(this.ownDefine.nameToken, null, null);
			nodes = nodes.Add(
				new BinaryOperator(
					Token.EqualOperator,
					new Name(TypeDefine.entityArray_NameToken),
					new Call(
						new DotOperator(
							Token.DotOperator,
							new DotOperator(
								Token.DotOperator,
								new TypeName(Token.C, null, null),
								new TypeName(Token.C_Lib, null, null)
							),
							new Name(Token.C_Lib_realloc)
						),
						Token.OpenParameter,
						Token.CloseParameter,
						new Node[]
						{
							new Call(
								new DotOperator(
									Token.DotOperator,
									new TypeName(Token.C, null, null),
									new Name(Token.C_toVoidPtr)
								),
								Token.OpenParameter,
								Token.CloseParameter,
								new Node[]
								{
									new DotOperator(
										Token.DotOperator,
										entityTypeName,
										new Name(TypeDefine.entityArray_NameToken)
									)
								}
							),
							new BinaryOperator(
								Token.MultiplyOperator,
								new Name(TypeDefine.entityCount_NameToken),
								new Call(
									new DotOperator(
										Token.DotOperator,
										new DotOperator(
											Token.DotOperator,
											new TypeName(Token.C, null, null),
											new TypeName(Token.C_Lib, null, null)
										),
										new Name(Token.C_sizeof)
									),
									Token.OpenParameter,
									Token.CloseParameter,
									new Node[] { entityTypeName }
								)
							)
						}
					)
				)
			);

			// Ez: `entityArray[me.entityIndex] = me`
			nodes = nodes.Add(
				new BinaryOperator(
					Token.EqualOperator,
					new Bracket(
						new Name(TypeDefine.entityArray_NameToken),
						Token.OpenBracket,
						Token.CloseBracket,
						new Node[]
						{
							new DotOperator(
								Token.DotOperator,
								new Name(Token.MeKeyword),
								new Name(TypeDefine.entityIndex_NameToken)
							)
						}
					),
					new Name(Token.MeKeyword)
				)
			);

			foreach (var varDef in typeCodeDef.varDefines)
			{
				var varTypeDef = varDef.getTypeDefine()!;
				if (varDef.meToken != null && varTypeDef.keyToken.kind == Token.Kind.AspectKeyword)
				{
					var aspectNameToken = Token.Name(varDef.getAspectsName());

					var varNameToken = varDef.nameToken;
					var varTypeToken = varTypeDef.nameToken;

					// Ez: `varAspects = C.Lib.realloc(varAspects, entityCount * C.Lib.sizeof(VarType))`
					nodes = nodes.Add(
						new BinaryOperator(
							Token.EqualOperator,
							new Name(aspectNameToken),
							new Call(
								new DotOperator(
									Token.DotOperator,
									new DotOperator(
										Token.DotOperator,
										new TypeName(Token.C, null, null),
										new TypeName(Token.C_Lib, null, null)
									),
									new Name(Token.C_Lib_realloc)
								),
								Token.OpenParameter,
								Token.CloseParameter,
								new Node[]
								{
									new Name(aspectNameToken),
									new BinaryOperator(
										Token.MultiplyOperator,
										new Name(TypeDefine.entityCount_NameToken),
										new Call(
											new DotOperator(
												Token.DotOperator,
												new DotOperator(
													Token.DotOperator,
													new TypeName(Token.C, null, null),
													new TypeName(Token.C_Lib, null, null)
												),
												new Name(Token.C_sizeof)
											),
											Token.OpenParameter,
											Token.CloseParameter,
											new Node[] { new TypeName(varTypeToken, null, null) }
										)
									)
								}
							)
						)
					);

					// Ez: `me.var = varAspects[me.entityIndex]`
					nodes = nodes.Add(
						new BinaryOperator(
							Token.EqualOperator,
							new DotOperator(
								Token.DotOperator,
								new Name(Token.MeKeyword),
								new Name(varNameToken)
							),
							new Bracket(
								new Name(aspectNameToken),
								Token.OpenBracket,
								Token.CloseBracket,
								new Node[]
								{
									new DotOperator(
										Token.DotOperator,
										new Name(Token.MeKeyword),
										new Name(TypeDefine.entityIndex_NameToken)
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
		validateReturnType(this, this.typeName, this.typeDefine);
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
		validateReturnType(this, this.typeName, this.typeDefine);
	}

	internal static void validateReturnType(FuncDefine funcDef, TypeName? resolvedTypeName, TypeDefine? resolvedTypeDef)
	{
		if (resolvedTypeName == null || resolvedTypeDef == null || resolvedTypeDef is GenericDefine) return;

		var actualTypeDef = resolvedTypeDef.getTypeDefine() ?? resolvedTypeDef;

		if (funcDef.isRefReturn() && resolvedTypeName.isUnowned())
		{
			throw new Compiler.Error($"`ref` return cannot be combined with weak `!` mark: {funcDef.nameToken.toError()}");
		}

		if (funcDef.isOutReturn() &&
			(resolvedTypeName.isUnowned() || resolvedTypeName.hasPointerMarks() || actualTypeDef.keyToken.kind != Token.Kind.ObjectKeyword))
		{
			throw new Compiler.Error($"`out` return can only be used with owned `object` types: {funcDef.nameToken.toError()}");
		}
	}

	// ---

	public bool hasMatchingMeParameter(TypeDefine typeDef)
	{
		if (this.meToken == null) return false;
		if (this.ownDefine == null) return false;
		if (this.ownDefine is not TypeDefine ownTypeDef) return false;

		if (ownTypeDef.isNumeric && typeDef.isNumeric) return true; // NOTE: Special exception - We ALWAYS match Numeric types (regardless of Int or Num).
		if (!typeDef.isSameOrDerivedFrom(ownTypeDef)) return false;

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
		if (!typeDef.isSameOrDerivedFrom(paramTypeDef)) return false;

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

			var genericContextTypeName = call.getGenericContextTypeName();

			for (int i = 0; i < this.parameters.Length; ++i)
			{
				var param = this.parameters[i];
				var paramTypeName = param.getTypeName()?.substituteGenerics(genericContextTypeName);
				var paramTypeDef = paramTypeName?.getTypeDefine()?.getTypeDefine(); // HACK TODO: Make `getActualTypeDefine()` to find aliased type.
				if (paramTypeDef == null) throw new Compiler.Error("Parameter TypeDefine is null.");

				// NOTE: Special Exception - We ALWAYS match Void parameters to ANY argument.
				if (paramTypeDef == Compiler.literalType_C_Void) continue;

				var arg = call.arguments[i];
				var argTypeDef = arg.getTypeDefine()!.getTypeDefine(); // HACK TODO: Make `getActualTypeDefine()` to find aliased type.
				if (argTypeDef == null) throw new Compiler.Error("Argument TypeDefine is null.");

				if (Parameter.isIndirectRefType(param.isRef(), paramTypeName) && !arg.hasMemoryAddress())
				{
					return false;
				}

				// Special Exception: All all numeric types to pass to each-other.
				if (paramTypeDef.isNumeric && argTypeDef.isNumeric) continue;

				var argTypeName = argTypeDef.getTypeName();

				// Special Exception: Match Ez Text to C Char* and visa-versa.
				if (paramTypeName!.isTextual() && argTypeName!.isTextual()) continue;

				// Special Exception: We allow `nil` to be passed to any nilable parameter.
				if (paramTypeName!.isNilable() && argTypeName!.isNilable()) continue;

				// Otherwise.. check if types match (including base-type inheritance)!
				if (!argTypeDef.isSameOrDerivedFrom(paramTypeDef)) return false;
			}
		}

		return true; // Match!
	}
}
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
					this.injectMeStackVariable(codeDef);
					this.injectMeReturn(codeDef);
					break;

				case Token.Kind.ObjectKeyword:
					this.injectMeHeapVariable(codeDef);
					this.injectMeReturn(codeDef);
					break;

				case Token.Kind.EntityKeyword:
					this.injectEntitySetup(codeDef);
					this.injectMeHeapVariable(codeDef); // HACK NOTE: This injects BEFORE the `entitySetup` because it injects AT THE TOP (and is called after).
					this.injectMeReturn(codeDef);
					break;

				default:
					throw new Compiler.Error("Failed to inject init setup code: Invalid type kind.");
			}
		}

		base.injectPostResolve(ownModule, ownScope, context);
	}

	private void injectMeStackVariable(CodeScope codeDef)
	{
		var varSource = new Source("var");
		var varToken = new Token(varSource)
		{
			kind = Token.Kind.VarKeyword,
			last = varSource.text.Length
		};

		var meSource = new Source("me");
		var meToken = new Token(meSource)
		{
			kind = Token.Kind.MeKeyword,
			last = meSource.text.Length
		};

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

	private void injectMeHeapVariable(CodeScope codeDef)
	{
		var varSource = new Source("var");
		var varToken = new Token(varSource)
		{
			kind = Token.Kind.VarKeyword,
			last = varSource.text.Length
		};

		var cModuleSource = new Source("C");
		var cModuleToken = new Token(cModuleSource)
		{
			kind = Token.Kind.UpperCaseWord,
			last = cModuleSource.text.Length
		};

		var libModuleSource = new Source("Lib");
		var libModuleToken = new Token(libModuleSource)
		{
			kind = Token.Kind.UpperCaseWord,
			last = libModuleSource.text.Length
		};

		var mallocSource = new Source("malloc");
		var mallocToken = new Token(mallocSource)
		{
			kind = Token.Kind.LowerCaseWord,
			last = mallocSource.text.Length
		};

		var sizeofSource = new Source("sizeof");
		var sizeofToken = new Token(sizeofSource)
		{
			kind = Token.Kind.LowerCaseWord,
			last = sizeofSource.text.Length
		};

		var meSource = new Source("me");
		var meToken = new Token(meSource)
		{
			kind = Token.Kind.MeKeyword,
			last = meSource.text.Length
		};

		//var meToken = new Token { kind = Token.Kind.MeKeyword };
		var dotOpToken = new Token { kind = Token.Kind.DotOperator };

		var equalOpToken = new Token(new Source("=")) { kind = Token.Kind.EqualOperator, last = 1 };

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
					new Token { kind = Token.Kind.OpenParameter },
					new Token { kind = Token.Kind.CloseParameter },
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
							new Token { kind = Token.Kind.OpenParameter },
							new Token { kind = Token.Kind.CloseParameter },
							new Node[] { meTypeName }
						)
					}
				)
			)
		);

		codeDef.insertNode(meVarDef);
		meVarDef.resolveStructure(this.ownModule, codeDef, null);
	}

	private void injectMeReturn(CodeScope codeDef)
	{
		var returnSource = new Source("return");
		var returnToken = new Token(returnSource)
		{
			kind = Token.Kind.ReturnKeyword,
			last = returnSource.text.Length
		};

		var meSource = new Source("me");
		var meToken = new Token(meSource)
		{
			kind = Token.Kind.MeKeyword,
			last = meSource.text.Length
		};

		//var meToken = new Token { kind = Token.Kind.MeKeyword };
		var dotOpToken = new Token { kind = Token.Kind.DotOperator };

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

	private void injectEntitySetup(CodeScope codeDef)
	{
		var entityArraySource = new Source("entityArray");
		var entityArrayToken = new Token(entityArraySource)
		{
			kind = Token.Kind.LowerCaseWord,
			last = entityArraySource.text.Length
		};

		var entityIndexSource = new Source("entityIndex");
		var entityIndexToken = new Token(entityIndexSource)
		{
			kind = Token.Kind.LowerCaseWord,
			last = entityIndexSource.text.Length
		};

		var entityCountSource = new Source("entityCount");
		var entityCountToken = new Token(entityCountSource)
		{
			kind = Token.Kind.LowerCaseWord,
			last = entityCountSource.text.Length
		};

		var meToken = new Token { kind = Token.Kind.MeKeyword };
		var dotOpToken = new Token { kind = Token.Kind.DotOperator };

		var mulOpToken = new Token(new Source("*")) { kind = Token.Kind.MultiplyOperator, last = 1 };
		var plusOpToken = new Token(new Source("+")) { kind = Token.Kind.PlusOperator, last = 1 };
		var equalOpToken = new Token(new Source("=")) { kind = Token.Kind.EqualOperator, last = 1 };

		var oneLitToken = new Token(new Source("1")) { kind = Token.Kind.IntLiteral, last = 1 };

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
			var cModuleSource = new Source("C");
			var cModuleToken = new Token(cModuleSource)
			{
				kind = Token.Kind.UpperCaseWord,
				last = cModuleSource.text.Length
			};

			var libModuleSource = new Source("Lib");
			var libModuleToken = new Token(libModuleSource)
			{
				kind = Token.Kind.UpperCaseWord,
				last = libModuleSource.text.Length
			};

			var reallocSource = new Source("realloc");
			var reallocToken = new Token(reallocSource)
			{
				kind = Token.Kind.LowerCaseWord,
				last = reallocSource.text.Length
			};

			var sizeofSource = new Source("sizeof");
			var sizeofToken = new Token(sizeofSource)
			{
				kind = Token.Kind.LowerCaseWord,
				last = sizeofSource.text.Length
			};

			var toVoidPtrSource = new Source("toVoidPtr");
			var toVoidPtrToken = new Token(toVoidPtrSource)
			{
				kind = Token.Kind.LowerCaseWord,
				last = toVoidPtrSource.text.Length
			};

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
						new Token { kind = Token.Kind.OpenParameter },
						new Token { kind = Token.Kind.CloseParameter },
						new Node[]
						{
							new Call(
								new Operator(
									dotOpToken,
									new TypeName(cModuleToken, null, null),
									new Name(toVoidPtrToken)
								),
								new Token { kind = Token.Kind.OpenParameter },
								new Token { kind = Token.Kind.CloseParameter },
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
									new Token { kind = Token.Kind.OpenParameter },
									new Token { kind = Token.Kind.CloseParameter },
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
						new Token { kind = Token.Kind.OpenBracket },
						new Token { kind = Token.Kind.CloseBracket },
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
					var aspectNameSource = new Source(varDef.getAspectsName());
					var aspectNameToken = new Token(aspectNameSource)
					{
						kind = Token.Kind.LowerCaseWord,
						last = aspectNameSource.text.Length
					};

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
								new Token { kind = Token.Kind.OpenParameter },
								new Token { kind = Token.Kind.CloseParameter },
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
											new Token { kind = Token.Kind.OpenParameter },
											new Token { kind = Token.Kind.CloseParameter },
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
								new Token { kind = Token.Kind.OpenBracket },
								new Token { kind = Token.Kind.CloseBracket },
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
namespace Ez;

public class FuncDefine : KeyDefine
{
	public Parameter[]? parameters;
	public Node? typeNode;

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
		attributes
	)
	{
		this.parameters = parameters;
		this.typeNode = typeNode;
	}

	public override void injectPostResolve(Module? ownModule, CodeScope? ownScope, Node? context)
	{
		//if (this.ownModule == null) return;
		//if (this.ownDefine == null) return;

		if (this.keyToken.kind == Token.Kind.InitKeyword)
		{
			// Inject entity specifics into type definition.
			if (this.ownDefine != null && this.ownDefine.keyToken.kind == Token.Kind.EntityKeyword)
			{
				if (this.definition is CodeScope codeDef)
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

						var sizeOfSource = new Source("sizeOf");
						var sizeOfToken = new Token(sizeOfSource)
						{
							kind = Token.Kind.LowerCaseWord,
							last = sizeOfSource.text.Length
						};

						var toVoidPtrSource = new Source("toVoidPtr");
						var toVoidPtrToken = new Token(toVoidPtrSource)
						{
							kind = Token.Kind.LowerCaseWord,
							last = toVoidPtrSource.text.Length
						};

						// Ez: `entityArray = C.Lib.realloc(
						//			C.toVoidPtr(EntityType.entityArray),
						//			entityCount * C.Lib.sizeOf(EntityType)
						//		)`
						var entityTypeName = new TypeName(this.ownDefine.nameToken, null, null, null);
						nodes = nodes.Add(
							new Operator(
								equalOpToken,
								new Name(entityArrayToken),
								new Call(
									new Operator(
										dotOpToken,
										new Operator(
											dotOpToken,
											new TypeName(cModuleToken, null, null, null),
											new TypeName(libModuleToken, null, null, null)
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
												new TypeName(cModuleToken, null, null, null),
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
														new TypeName(cModuleToken, null, null, null),
														new TypeName(libModuleToken, null, null, null)
													),
													new Name(sizeOfToken)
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
							if (varDef.meToken != null && varDef.typeDefine!.keyToken.kind == Token.Kind.AspectKeyword)
							{
								var aspectNameSource = new Source(varDef.getAspectsName());
								var aspectNameToken = new Token(aspectNameSource)
								{
									kind = Token.Kind.LowerCaseWord,
									last = aspectNameSource.text.Length
								};

								var varNameToken = varDef.nameToken;
								var varTypeToken = varDef.typeName!.token;

								// Ez: `varAspects = C.Lib.realloc(varAspects, entityCount * C.Lib.sizeOf(VarType))`
								nodes = nodes.Add(
									new Operator(
										equalOpToken,
										new Name(aspectNameToken),
										new Call(
											new Operator(
												dotOpToken,
												new Operator(
													dotOpToken,
													new TypeName(cModuleToken, null, null, null),
													new TypeName(libModuleToken, null, null, null)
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
																new TypeName(cModuleToken, null, null, null),
																new TypeName(libModuleToken, null, null, null)
															),
															new Name(sizeOfToken)
														),
														new Token { kind = Token.Kind.OpenParameter },
														new Token { kind = Token.Kind.CloseParameter },
														new Node[] { new TypeName(varTypeToken, null, null, null) }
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
					}

					codeDef.insertNodes(nodes);

					//codeDef.injectCall("entitySetup", new Node[0], null, null, null, false);
				}
			}
		}

		base.injectPostResolve(ownModule, ownScope, context);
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

		if (this.typeNode != null)
		{
			this.typeNode.resolveStructure(ownModule, ownScope, null);

			this.typeName = this.typeNode.getTypeName();
			this.typeDefine = this.typeName!.getTypeDefine();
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

		this.typeNode?.resolveStatements(ownModule, ownScope, null, caller);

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
		var paramType = param.typeDefine;
		if (paramType == null) return false;

		if (paramType.isNumeric && typeDef.isNumeric) return true; // NOTE: Special exception - We ALWAYS match Numeric types (regardless of Int or Num).
		if (paramType != typeDef) return false;

		return true; // Match!
	}

	public bool hasMatchingMeParameters(TypeDefine typeDefA, TypeDefine typeDefB)
	{
		if (!this.hasMatchingMeParameter(typeDefA)) return false;
		if (!this.hasMatchingParameter(0, typeDefB)) return false;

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
				var paramTypeDef = param.typeDefine;
				if (paramTypeDef == null) throw new Compiler.Error("Failed to Match parameters: Parameter TypeDefine is null.");

				// NOTE: Special Exception - We ALWAYS match Void parameters to ANY argument.
				if (paramTypeDef == Compiler.literalType_C_Void) continue;

				var arg = call.arguments[i];
				var argTypeDef = arg.getTypeDefine();
				if (argTypeDef == null) throw new Compiler.Error("Failed to Match parameters: Argument TypeDefine is null.");

				// Special Exception: All all numeric types to pass to each-other.
				if (paramTypeDef.isNumeric && argTypeDef.isNumeric) continue;

				var argTypeName = argTypeDef.typeName;
				var paramTypeName = param.typeName;

				// Special Exception: Match Ez Text to C Char* and visa-versa.
				if (paramTypeName!.isTextual() && argTypeName!.isTextual()) continue;

				// Special Exception: We allow `nil` to be passed to any nilable parameter.
				if (paramTypeName!.isNilable() && argTypeName!.isNilable()) continue;

				// Otherwise.. check if types match!
				if (argTypeDef != paramTypeDef)
				{
					return false;
				}
			}
		}

		return true; // Match!
	}
}
using System;

namespace Ez;

// ---

public abstract class KeyAction : ScopedNode
{
	public Token keyToken;

	public KeyAction(
		Module? ownModule,
		KeyDefine? ownDefine,
		CodeScope? ownScope,
		Token keyToken
	) : base(
		ownModule,
		ownDefine,
		ownScope
	) {
		this.keyToken = keyToken;
	}
}

// ---

public class BreakAction : KeyAction
{
	public BreakAction(
		Module? ownModule,
		KeyDefine? ownDefine,
		CodeScope? ownScope,
		Token keyToken
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		keyToken
	) { }

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context) { }
	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller) { }
}

// ---

public class ReturnAction : KeyAction
{
	public Node? result;

	public ReturnAction(
		Module? ownModule,
		KeyDefine? ownDefine,
		CodeScope? ownScope,
		Token keyToken,
		Node? result
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		keyToken
	) {
		this.result = result;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		this.result?.resolveStructure(ownModule, ownScope, null);
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		this.result?.resolveStatements(ownModule, ownScope, null, caller);
	}
}

// ---

public abstract class BranchAction : KeyAction
{
	public Node? condition;
	public LocalScope definition;

	public BranchAction(
		Module? ownModule,
		KeyDefine? ownDefine,
		CodeScope? ownScope,
		Token keyToken,
		Node? condition,
		LocalScope definition
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		keyToken
	) {
		this.condition = condition;
		this.definition = definition;
	}

	public override void injectPreResolve(Module? ownModule, CodeScope? ownScope, Node? context)
	{
		this.definition.injectPreResolve(ownModule, ownScope);
		//base.injectPreResolve(ownModule, ownScope, context);
	}

	public override void injectPostResolve(Module? ownModule, CodeScope? ownScope, Node? context)
	{
		this.definition.injectPostResolve(ownModule, ownScope);
		//base.injectPostResolve(ownModule, ownScope, context);
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		this.condition?.resolveStructure(ownModule, ownScope, null);
		this.definition.resolveStructure(ownModule, ownScope);
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		this.condition?.resolveStatements(ownModule, ownScope, null, caller);
		this.definition.resolveStatements(ownModule, ownScope);
	}
}

public class IfAction : BranchAction
{
	public IfAction(
		Module? ownModule,
		KeyDefine? ownDefine,
		CodeScope? ownScope,
		Token keyToken,
		Node? condition,
		LocalScope definition
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		keyToken,
		condition,
		definition
	) {}
}

public class ElseAction : BranchAction
{
	public ElseAction(
		Module? ownModule,
		KeyDefine? ownDefine,
		CodeScope? ownScope,
		Token keyToken,
		Node? condition,
		LocalScope definition
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		keyToken,
		condition,
		definition
	) {}
}

// ---

public class ForAction : KeyAction
{
	public Node? condition;
	public LocalScope definition;

	public ForAction(
		Module? ownModule,
		KeyDefine? ownDefine,
		CodeScope? ownScope,
		Token keyToken,
		Node? condition,
		LocalScope definition
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		keyToken
	)
	{
		this.condition = condition;
		this.definition = definition;
	}

	public override void injectPreResolve(Module? ownModule, CodeScope? ownScope, Node? context)
	{
		this.definition.injectPreResolve(ownModule, ownScope);
		//base.injectPreResolve(ownModule, ownScope, context);
	}

	public override void injectPostResolve(Module? ownModule, CodeScope? ownScope, Node? context)
	{
		this.definition.injectPostResolve(ownModule, ownScope);
		//base.injectPostResolve(ownModule, ownScope, context);
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		this.condition?.resolveStructure(ownModule, ownScope, null);
		this.definition.resolveStructure(ownModule, ownScope);
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		this.condition?.resolveStatements(ownModule, ownScope, null, caller);
		this.definition.resolveStatements(ownModule, ownScope);
	}
}

// ---

public class AllAction : KeyAction
{
	public Parameter[] parameters;
	public LocalScope definition;

	private static int id;

	public AllAction(
		Module? ownModule,
		KeyDefine? ownDefine,
		CodeScope? ownScope,
		Token keyToken,
		Parameter[] parameters,
		LocalScope definition
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		keyToken
	)
	{
		this.parameters = parameters;
		this.definition = definition;
	}

	public override void injectPreResolve(Module? ownModule, CodeScope? ownScope, Node? context)
	{
		this.definition.injectPreResolve(ownModule, ownScope);
		//base.injectPreResolve(ownModule, ownScope, context);
	}

	public override void injectPostResolve(Module? ownModule, CodeScope? ownScope, Node? context)
	{
		var structKeySource = new Source("struct");
		var structKeyToken = new Token(structKeySource)
		{
			kind = Token.Kind.StructKeyword,
			last = structKeySource.text.Length
		};

		var funcKeySource = new Source("func");
		var funcKeyToken = new Token(funcKeySource)
		{
			kind = Token.Kind.FuncKeyword,
			last = funcKeySource.text.Length
		};

		var varKeySource = new Source("var");
		var varKeyToken = new Token(varKeySource)
		{
			kind = Token.Kind.VarKeyword,
			last = varKeySource.text.Length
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

		var mallocCallSource = new Source("malloc");
		var mallocCallToken = new Token(mallocCallSource)
		{
			kind = Token.Kind.LowerCaseWord,
			last = mallocCallSource.text.Length
		};

		var sizeOfCallSource = new Source("sizeOf");
		var sizeOfCallToken = new Token(sizeOfCallSource)
		{
			kind = Token.Kind.LowerCaseWord,
			last = sizeOfCallSource.text.Length
		};

		var listSource = new Source("list");
		var listToken = new Token(listSource)
		{
			kind = Token.Kind.LowerCaseWord,
			last = listSource.text.Length
		};

		var countSource = new Source("count");
		var countToken = new Token(countSource)
		{
			kind = Token.Kind.LowerCaseWord,
			last = countSource.text.Length
		};

		var entityCountSource = new Source("entityCount");
		var entityCountToken = new Token(entityCountSource)
		{
			kind = Token.Kind.LowerCaseWord,
			last = entityCountSource.text.Length
		};

		var intTypeSource = new Source("Int");
		var intTypeToken = new Token(intTypeSource)
		{
			kind = Token.Kind.UpperCaseWord,
			last = intTypeSource.text.Length
		};

		var setupSource = new Source("setup");
		var setupToken = new Token(setupSource)
		{
			kind = Token.Kind.LowerCaseWord,
			last = setupSource.text.Length
		};

		var meToken = new Token { kind = Token.Kind.MeKeyword };
		var dotToken = new Token { kind = Token.Kind.DotOperator };

		var mulOpToken = new Token(new Source("*")) { kind = Token.Kind.MultiplyOperator, last = 1 };
		var equalToken = new Token(new Source("=")) { kind = Token.Kind.EqualOperator, last = 1 };

		var ptrToken = new Token { kind = Token.Kind.MultiplyOperator };
		var ptrTypeMarks = new TypeMark[] { new TypeMark(ptrToken, null) };

		// Inject generated "all type" into module.
		// TODO: Inject into `Ez` module instead.
		if (this.ownModule != null && this.ownModule.definition is CodeScope moduleCode)
		{
			id++; // Increment ID so each struct is unique.

			var allStructSource = new Source($"All{id}"); // TODO: Make unique name.
			var allStructToken = new Token(allStructSource)
			{
				kind = Token.Kind.UpperCaseWord,
				last = allStructSource.text.Length
			};

			var allStruct = new TypeDefine(
				this.ownModule,
				this.ownModule,
				moduleCode,
				structKeyToken,
				null,
				allStructToken,
				null,
				null
			);

			var allStructCode = new CodeScope();
			allStruct.setDefinition(allStructCode);

			// Ez: `var list AllStruct*`
			var listVarDef = new VarDefine(
				this.ownModule,
				allStruct,
				allStructCode,
				varKeyToken,
				null,
				listToken,
				new TypeName(allStructToken, null, null, ptrTypeMarks),
				null, null, null
			);

			// Ez: `var list AllStruct*`
			var countVarDef = new VarDefine(
				this.ownModule,
				allStruct,
				allStructCode,
				varKeyToken,
				null,
				countToken,
				new TypeName(intTypeToken, null, null, null),
				null, null, null
			);

			// Ez: `var me.entityCount Int*`
			var entityCountVarDef = new VarDefine(
				this.ownModule,
				allStruct,
				allStructCode,
				varKeyToken,
				meToken,
				entityCountToken,
				new TypeName(intTypeToken, null, null, ptrTypeMarks),
				null, null, null
			);

			allStructCode.addNode(listVarDef);
			allStructCode.addNode(countVarDef);
			allStructCode.addNode(entityCountVarDef);

			// Ez: `var me.paramAspects AspectType*`
			foreach (var param in this.parameters)
			{
				var paramTypeName = (param.typeNode as TypeName)!;

				var paramVarNameSource = new Source(param.getAspectsName());
				var paramVarNameToken = new Token(paramVarNameSource)
				{
					kind = Token.Kind.LowerCaseWord,
					last = paramVarNameSource.text.Length
				};

				var paramVarDef = new VarDefine(
					this.ownModule,
					allStruct,
					allStructCode,
					varKeyToken,
					meToken,
					paramVarNameToken,
					new TypeName(paramTypeName.token, null, null, ptrTypeMarks), // <---------------- TODO: use `param.typeName!.token` in `injectPostResolve` instead!
					null, null, null
				);

				allStructCode.addNode(paramVarDef);
			}

			// Ez: `func setup() {}`
			var setupFuncDef = new FuncDefine(
				this.ownModule,
				allStruct,
				allStructCode,
				funcKeyToken,
				null,
				setupToken,
				null,
				new Parameter[] {},
				null, null
			);

			var setupFuncCode = new CodeScope();
			setupFuncDef.setDefinition(setupFuncCode);
			allStructCode.addNode(setupFuncDef);

			// Build list of entity types which match aspect parameters.
			var entityDefs = this.findMatchingEntityTypes();
			if (entityDefs.Length == 0)
			{
				// TODO: Don't throw error here.. instead make a warning and avoid generating anything.
				throw new Compiler.Error("No entities match `all` statement parameters.");
			}

			// Ez: `count = 1`
			var countLenSource = new Source(entityDefs.Length.ToString());
			setupFuncCode.addNode(
				new Operator(
					equalToken,
					new Name(countToken),
					new Literal(new Token(countLenSource)
					{
						kind = Token.Kind.IntLiteral,
						last = countLenSource.text.Length
					})
				)
			);

			// Ez: `list = C.Lib.malloc(count * C.Lib.sizeOf(All))`
			setupFuncCode.addNode(
				new Operator(
					equalToken,
					new Name(listToken),
					new Call(
						new Operator(
							dotToken,
							new Operator(
								dotToken,
								new TypeName(cModuleToken, null, null, null),
								new TypeName(libModuleToken, null, null, null)
							),
							new Name(mallocCallToken)
						),
						new Token { kind = Token.Kind.OpenParameter },
						new Token { kind = Token.Kind.CloseParameter },
						new Node[]
						{
							new Operator(
								mulOpToken,
								new Name(countToken),
								new Call(
									new Operator(
										dotToken,
										new Operator(
											dotToken,
											new TypeName(cModuleToken, null, null, null),
											new TypeName(libModuleToken, null, null, null)
										),
										new Name(sizeOfCallToken)
									),
									new Token { kind = Token.Kind.OpenParameter },
									new Token { kind = Token.Kind.CloseParameter },
									new Node[]
									{
										new TypeName(allStructToken, null, null, null)
									}
								)
							)
						}
					)
				)
			);

			for (int i = 0; i < entityDefs.Length; i++)
			{
				var entityDef = entityDefs[i];

				var rowIndexString = i.ToString();
				var rowIndexSource = new Source(rowIndexString);
				var rowIndexToken = new Token(rowIndexSource)
				{
					kind = Token.Kind.IntLiteral,
					last = rowIndexSource.text.Length
				};

				var rowVarSource = new Source($"row{rowIndexString}");
				var rowVarToken = new Token(rowVarSource)
				{
					kind = Token.Kind.LowerCaseWord,
					last = rowVarSource.text.Length
				};

				// Ez: `var row All* = list[i]`
				var rowVarDef = new VarDefine(
					this.ownModule,
					setupFuncDef,
					setupFuncCode,
					varKeyToken,
					null,
					rowVarToken,
					new TypeName(allStructToken, null, null, ptrTypeMarks),
					null, null,
					new Assignment(
						equalToken,
						new Bracket(
							new Name(listToken),
							new Token { kind = Token.Kind.OpenBracket },
							new Token { kind = Token.Kind.CloseBracket },
							new Node[] { new Literal(rowIndexToken) }
						)
					)
				);

				setupFuncCode.addNode(rowVarDef);

				// Ez: `row.entityCount = EntityType.entityCount`
				setupFuncCode.addNode(
					new Operator(
						equalToken,
						new Operator(
							dotToken,
							new Name(rowVarDef.nameToken),
							new Name(entityCountToken)
						),
						new Operator(
							dotToken,
							new TypeName(entityDef.typeName!.token, null, null, null),
							new Name(entityCountToken)
						)
					)
				);

				// Ez: `row.aspectsType = EntityType.aspectsType`
				foreach (var param in this.parameters)
				{
					var aspectsNameSource = new Source(param.getAspectsName());
					var aspectsNameToken = new Token(aspectsNameSource)
					{
						kind = Token.Kind.LowerCaseWord,
						last = aspectsNameSource.text.Length
					};

					var entityVarDef = findMatchingEntityVarDef(param, entityDef);
					var entityVarSource = new Source(entityVarDef.getAspectsName());
					var entityVarToken = new Token(entityVarSource)
					{
						kind = Token.Kind.LowerCaseWord,
						last = entityVarSource.text.Length
					};

					setupFuncCode.addNode(
						new Operator(
							equalToken,
							new Operator(
								dotToken,
								new Name(rowVarDef.nameToken),
								new Name(aspectsNameToken)
							),
							new Operator(
								dotToken,
								new TypeName(entityDef.typeName!.token, null, null, null),
								new Name(entityVarToken)
							)
						)
					);
				}
			}

			// Add struct to module.
			// TODO: Add to `Ez` module instead so entire program can reference it.
			moduleCode.addNode(allStruct);

			// Need to resolve the new All struct.
			allStruct.resolveStructure(this.ownModule, moduleCode, null);

			// ---

			// Ez: `var param1 Param1Type = ...`
			foreach (var param in this.parameters)
			{
				var paramVarDef = new VarDefine(
					this.ownModule,
					this.ownDefine,
					this.definition,
					varKeyToken,
					null,
					param.nameToken,
					param.typeNode,
					null, null,
					null // TODO: Assign to aspects instance!
				);

				// Add local vars to loop scope.
				this.definition.insertNode(paramVarDef);
			
				// Need to resovle each var added.
				paramVarDef.resolveStructure(this.ownModule, this.definition, null);
			}
		}

		this.definition.injectPostResolve(ownModule, ownScope);
		//base.injectPostResolve(ownModule, ownScope, context);
	}

	private TypeDefine[] findMatchingEntityTypes()
	{
		var entityDefs = new TypeDefine[] { };

		foreach (var entityDef in Compiler.entityDefines)
		{
			if (entityDef.definition is not CodeScope entityCode) continue;
			if (entityCode.varDefines == null) continue;

			var isMatch = true;
			foreach (var param in this.parameters)
			{
				var hasParam = false;
				foreach (var entityVarDef in entityCode.varDefines)
				{
					if (param.typeDefine == entityVarDef.typeDefine)
					{
						hasParam = true;
						break;
					}
				}

				if (!hasParam)
				{
					isMatch = false;
					break;
				}
			}

			if (isMatch)
			{
				entityDefs = entityDefs.Add(entityDef);
			}
		}

		return entityDefs;
	}

	private static VarDefine findMatchingEntityVarDef(Parameter parameter, TypeDefine entityDef)
	{
		if (entityDef.definition is not CodeScope entityCode)
		{
			throw new Compiler.Error("Entity define must have CodeScope definition.");
		}

		if (entityCode.varDefines == null)
		{
			throw new Compiler.Error("Entity define must have variable definitions.");
		}

		foreach (var varDef in entityCode.varDefines)
		{
			if (varDef.typeDefine == parameter.typeDefine)
			{
				return varDef; // TODO: Check for `me` here.
			}
		}

		throw new Compiler.Error("Failed to find aspect var define in entity definition.");
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		foreach (var param in this.parameters)
		{
			param.resolveStructure(ownModule, ownScope, null);
		}

		this.definition.resolveStructure(ownModule, ownScope);
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		foreach (var param in this.parameters)
		{
			param.resolveStatements(ownModule, ownScope, null, caller);
		}

		this.definition.resolveStatements(ownModule, ownScope);
	}
}

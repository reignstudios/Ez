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
	private static TypeDefine[] allStructs = [];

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

	public static void injectAllSetup()
	{
		var mainFunc = Compiler.findMainFunc();
		if (mainFunc.definition is not CodeScope mainCode) throw new Compiler.Error("Failed to inject All setup: Invalid main function");
		
		var setupCallSource = new Source("setup");
		var setupCallToken = new Token(setupCallSource)
		{
			kind = Token.Kind.LowerCaseWord,
			last = setupCallSource.text.Length
		};

		var dotToken = new Token { kind = Token.Kind.DotOperator };

		foreach (var allStruct in allStructs)
		{
			//var libModuleSource = new Source("Lib");
			//var libModuleToken = new Token(libModuleSource)
			//{
			//	kind = Token.Kind.UpperCaseWord,
			//	last = libModuleSource.text.Length
			//};

			var allStructTypeName = allStruct.getTypeName();
			if (allStructTypeName == null) throw new Compiler.Error($"Failed to inject All setup: TypeName is null - {allStruct.nameToken.toText()}");

			mainCode.insertNode(
				new Call(
					new Operator(
						dotToken,
						allStructTypeName,
						new Name(setupCallToken)
					),
					new Token { kind = Token.Kind.OpenParameter },
					new Token { kind = Token.Kind.CloseParameter },
					new Node[] {}
				)
			);
		}
	}

	public override void injectPreResolve(Module? ownModule, CodeScope? ownScope, Node? context)
	{
		this.definition.injectPreResolve(ownModule, ownScope);
		//base.injectPreResolve(ownModule, ownScope, context);
	}

	public override void injectPostResolve(Module? ownModule, CodeScope? ownScope, Node? context)
	{
		var allStruct = this.findOrMakeAllStruct();

		var varKeySource = new Source("var");
		var varKeyToken = new Token(varKeySource)
		{
			kind = Token.Kind.VarKeyword,
			last = varKeySource.text.Length
		};

		var forKeySource = new Source("for");
		var forKeyToken = new Token(forKeySource)
		{
			kind = Token.Kind.ForKeyword,
			last = forKeySource.text.Length
		};

		var intTypeSource = new Source("Int");
		var intTypeToken = new Token(intTypeSource)
		{
			kind = Token.Kind.UpperCaseWord,
			last = intTypeSource.text.Length
		};

		var countSource = new Source("count");
		var countToken = new Token(countSource)
		{
			kind = Token.Kind.LowerCaseWord,
			last = countSource.text.Length
		};

		var listSource = new Source("list");
		var listToken = new Token(listSource)
		{
			kind = Token.Kind.LowerCaseWord,
			last = listSource.text.Length
		};

		var entityTypeSource = new Source("_entityType");
		var entityTypeToken = new Token(entityTypeSource)
		{
			kind = Token.Kind.LowerCaseWord,
			last = entityTypeSource.text.Length
		};

		var entityGroupSource = new Source("_entityGroup");
		var entityGroupToken = new Token(entityGroupSource)
		{
			kind = Token.Kind.LowerCaseWord,
			last = entityGroupSource.text.Length
		};

		var entityCountSource = new Source("_entityCount");
		var entityCountToken = new Token(entityCountSource)
		{
			kind = Token.Kind.LowerCaseWord,
			last = entityCountSource.text.Length
		};

		var entityCountMemberSource = new Source("entityCount");
		var entityCountMemberToken = new Token(entityCountMemberSource)
		{
			kind = Token.Kind.LowerCaseWord,
			last = entityCountMemberSource.text.Length
		};

		var entityIndexSource = new Source("_entityIndex");
		var entityIndexToken = new Token(entityIndexSource)
		{
			kind = Token.Kind.LowerCaseWord,
			last = entityIndexSource.text.Length
		};

		var meToken = new Token { kind = Token.Kind.MeKeyword };
		var dotToken = new Token { kind = Token.Kind.DotOperator };

		var mulOpToken = new Token(new Source("*")) { kind = Token.Kind.MultiplyOperator, last = 1 };
		var plusOpToken = new Token(new Source("+")) { kind = Token.Kind.PlusOperator, last = 1 };

		var equalToken = new Token(new Source("=")) { kind = Token.Kind.EqualOperator, last = 1 };
		var lessThanToken = new Token(new Source("<")) { kind = Token.Kind.LessThanOperator, last = 1 };

		var zeroLitToken = new Token(new Source("0")) { kind = Token.Kind.IntLiteral, last = 1 };
		var oneLitToken = new Token(new Source("1")) { kind = Token.Kind.IntLiteral, last = 1 };

		var ptrToken = new Token { kind = Token.Kind.MultiplyOperator };
		//var ptrTypeMarks = new TypeMarks(null, [new TypeMark(ptrToken, null)]);

		var nodes = new Node[] {};

		// Ez: `var entityType Int = 0`
		var entityTypeVarDef = new VarDefine(
			this.ownModule,
			this.ownDefine,
			this.definition,
			varKeyToken,
			null,
			entityTypeToken,
			new TypeName(intTypeToken, null, null),
			null, null,
			new Assignment(
				equalToken,
				new Literal(zeroLitToken)
			)
		);

		nodes = nodes.Add(entityTypeVarDef);

		var allStructTypeName = allStruct.getTypeName();
		if (allStructTypeName == null) throw new Compiler.Error($"Failed to inject All setup: TypeName is null - {allStruct.nameToken.toText()}");

		// Ez: `for entityType < All.count`
		var entityTypeForScope = new LocalScope();
		var entityTypeForAciton = new ForAction(
			this.ownModule,
			this.ownDefine,
			this.definition,
			forKeyToken,
			new Operator(
				lessThanToken,
				new Name(entityTypeToken),
				new Operator(
					dotToken,
					allStructTypeName,
					new Name(countToken)
				)
			),
			entityTypeForScope
		);

		entityTypeForScope.owner = entityTypeForAciton;
		nodes = nodes.Add(entityTypeForAciton);

		// Ez: `var entityGroup All* = All.list[entityType]`
		var entityGroupVarDef = new VarDefine(
			this.ownModule,
			this.ownDefine,
			entityTypeForScope,
			varKeyToken,
			null,
			entityGroupToken,
			allStructTypeName,//new TypeName(allStructTypeName.token, null, ptrTypeMarks), // NOTE: Technically we could do a local copy instead of poointer here.. which might be more effecient.
			null, null,
			new Assignment(
				equalToken,
				new Bracket(
					new Operator(
						dotToken,
						allStructTypeName,
						new Name(listToken)
					),
					new Token { kind = Token.Kind.OpenBracket },
					new Token { kind = Token.Kind.CloseBracket },
					new Node[] { new Name(entityTypeToken) }
				)
			)
		);

		// Ez: `var entityCount Int = entityGroup.entityCount`
		var entityCountVarDef = new VarDefine(
			this.ownModule,
			this.ownDefine,
			entityTypeForScope,
			varKeyToken,
			null,
			entityCountToken,
			new TypeName(intTypeToken, null, null),
			null, null,
			new Assignment(
				equalToken,
				new Operator(
					dotToken,
					new Name(entityGroupToken),
					new Name(entityCountMemberToken)
				)
			)
		);

		// Ez: `var entityIndex Int = 0`
		var entityIndexVarDef = new VarDefine(
			this.ownModule,
			this.ownDefine,
			entityTypeForScope,
			varKeyToken,
			null,
			entityIndexToken,
			new TypeName(intTypeToken, null, null),
			null, null,
			new Assignment(
				equalToken,
				new Literal(zeroLitToken)
			)
		);

		entityTypeForScope.addNode(entityGroupVarDef);
		entityTypeForScope.addNode(entityCountVarDef);
		entityTypeForScope.addNode(entityIndexVarDef);

		// Ez: `var paramAspects Aspect = entityGroup.paramAspects`
		foreach (var param in this.parameters)
		{
			//if (param.typeDefine!.keyToken.kind != Token.Kind.AspectKeyword)
			//{
			//	continue; // Don't generate variable for entity type params.
			//}

			var paramTypeName = param.getTypeName();
			if (paramTypeName == null) throw new Compiler.Error($"Failed to get All action parameter TypeName: {param.nameToken.toText()}");

			var paramAspectSource = new Source(param.getAspectsName());
			var paramAspectToken = new Token(paramAspectSource)
			{
				kind = Token.Kind.LowerCaseWord,
				last = paramAspectSource.text.Length
			};

			var paramTypeVarDef = findMatchingEntityVarDef(param, allStruct);
			if (paramTypeVarDef == null) throw new Compiler.Error($"Failed to find matching aspects for all parameter: {param.nameToken.toText()}");

			var paramAspectVarDef = new VarDefine(
				this.ownModule,
				this.ownDefine,
				entityTypeForScope,
				varKeyToken,
				null,
				paramAspectToken,
				paramTypeName, //new TypeName(paramTypeName.token, null, null, null),
				null, null,
				new Assignment(
					equalToken,
					new Operator(
						dotToken,
						new Name(entityGroupToken),
						new Name(paramTypeVarDef.nameToken)
					)
				)
			);

			entityTypeForScope.addNode(paramAspectVarDef);
		}

		// Ez: `for entityIndex < entityCount`
		var entityIndexForScope = new LocalScope();
		var entityIndexForAciton = new ForAction(
			this.ownModule,
			this.ownDefine,
			entityTypeForScope,
			forKeyToken,
			new Operator(
				lessThanToken,
				new Name(entityIndexToken),
				new Name(entityCountToken)
			),
			entityIndexForScope
		);

		entityIndexForScope.owner = entityIndexForAciton;
		entityTypeForScope.addNode(entityIndexForAciton);

		// Ez: `var aspect Aspect = paramAspects[entityIndex]`
		foreach (var param in this.parameters)
		{
			//if (param.typeDefine!.keyToken.kind != Token.Kind.AspectKeyword)
			//{
			//	continue; // Don't generate variable for entity type params.
			//}

			var paramAspectSource = new Source(param.getAspectsName());
			var paramAspectToken = new Token(paramAspectSource)
			{
				kind = Token.Kind.LowerCaseWord,
				last = paramAspectSource.text.Length
			};

			var paramTypeName = param.getTypeName();
			var paramVarDef = new VarDefine(
				this.ownModule,
				this.ownDefine,
				entityIndexForScope,
				varKeyToken,
				null,
				param.nameToken,
				paramTypeName,
				null, null,
				new Assignment(
					equalToken,
					new Bracket(
						new Name(paramAspectToken),
						new Token { kind = Token.Kind.OpenBracket },
						new Token { kind = Token.Kind.CloseBracket },
						new Node[] { new Name(entityIndexToken) }
					)
				)
			);

			// Add local vars to loop scope.
			entityIndexForScope.addNode(paramVarDef);
		}

		// Move defintion nodes to inner for loop, and replace definition with nodes.
		foreach (var allNode in this.definition.nodes)
		{
			entityIndexForScope.addNode(allNode);

			if (allNode is ScopedNode scopedNode)
			{
				scopedNode.ownScope = entityIndexForScope;
			}
		}

		this.definition.nodes = [];
		this.definition.insertNodes(nodes);

		// Ez: `entityIndex = entityIndex + 1`
		entityIndexForScope.addNode(
			new Operator(
				equalToken,
				new Name(entityIndexToken),
				new Operator(
					plusOpToken,
					new Name(entityIndexToken),
					new Literal(oneLitToken)
				)
			)
		);

		// Ez: `entityType = entityType + 1`
		entityTypeForScope.addNode(
			new Operator(
				equalToken,
				new Name(entityTypeToken),
				new Operator(
					plusOpToken,
					new Name(entityTypeToken),
					new Literal(oneLitToken)
				)
			)
		);

		// Resolve structure here AFTER injection instead of the normal resolve structure step.
		this.definition.resolveStructure(ownModule, ownScope);

		this.definition.injectPostResolve(ownModule, ownScope);
		//base.injectPostResolve(ownModule, ownScope, context);
	}

	private TypeDefine findOrMakeAllStruct()
	{
		if (this.ownModule == null) throw new Compiler.Error("FAiled to find All struct: Module is null");
		if (this.ownModule.definition is not CodeScope moduleCode) throw new Compiler.Error("FAiled to find All struct: Module definition is not CodeScope");

		// Look through existing all struct defines for a match.
		foreach (var existingAllStruct in allStructs)
		{
			if (this.hasMatchingAspects(existingAllStruct))
			{
				return existingAllStruct;
			}
		}

		// Otherwise, we generate a new all struct and return it.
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

		var sizeofCallSource = new Source("sizeof");
		var sizeofCallToken = new Token(sizeofCallSource)
		{
			kind = Token.Kind.LowerCaseWord,
			last = sizeofCallSource.text.Length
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
		var ptrTypeMarks = new TypeMarks(null, [new TypeMark(ptrToken, null)]);

		// Inject generated "all type" into module.
		// TODO: Inject into `Ez` module instead.
		id++; // Increment ID so each struct is unique.

		var allStructSource = new Source($"_All{id}"); // TODO: Make unique name.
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
			new TypeName(allStructToken, null, ptrTypeMarks),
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
			new TypeName(intTypeToken, null, null),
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
			new TypeName(intTypeToken, null, ptrTypeMarks),
			null, null, null
		);

		allStructCode.addNode(listVarDef);
		allStructCode.addNode(countVarDef);
		allStructCode.addNode(entityCountVarDef);

		// Ez: `var me.paramAspects AspectType*`
		foreach (var param in this.parameters)
		{
			//if (param.typeDefine!.keyToken.kind != Token.Kind.AspectKeyword)
			//{
			//	continue; // Don't generate variable for entity type params.
			//}

			var paramTypeName = param.getTypeName()!;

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
				new TypeName(paramTypeName.token, null, ptrTypeMarks), // <---------------- TODO: use `param.typeName!.token` in `injectPostResolve` instead!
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
			new Parameter[] { },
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

		// Ez: `list = C.Lib.malloc(count * C.Lib.sizeof(All))`
		setupFuncCode.addNode(
			new Operator(
				equalToken,
				new Name(listToken),
				new Call(
					new Operator(
						dotToken,
						new Operator(
							dotToken,
							new TypeName(cModuleToken, null, null),
							new TypeName(libModuleToken, null, null)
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
										new TypeName(cModuleToken, null, null),
										new TypeName(libModuleToken, null, null)
									),
									new Name(sizeofCallToken)
								),
								new Token { kind = Token.Kind.OpenParameter },
								new Token { kind = Token.Kind.CloseParameter },
								new Node[]
								{
									new TypeName(allStructToken, null, null)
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
			var entityTypeName = entityDef.getTypeName();
			if (entityTypeName == null) throw new Compiler.Error($"Failed to generate All action: Entity's type name is null - {entityDef.nameToken.toText()}");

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
				new TypeName(allStructToken, null, ptrTypeMarks),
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
						entityTypeName,//new TypeName(entityTypeName.token, null, null),
						new Name(entityCountToken)
					)
				)
			);

			// Ez: `row.aspectsType = EntityType.aspectsType`
			foreach (var param in this.parameters)
			{
				//if (param.typeDefine!.keyToken.kind != Token.Kind.AspectKeyword)
				//{
				//	continue; // Don't generate variable for entity type params.
				//}

				var aspectsNameSource = new Source(param.getAspectsName());
				var aspectsNameToken = new Token(aspectsNameSource)
				{
					kind = Token.Kind.LowerCaseWord,
					last = aspectsNameSource.text.Length
				};

				var entityVarDef = findMatchingEntityVarDef(param, entityDef);
				if (entityVarDef == null) throw new Compiler.Error("Failed to find aspect var define in entity definition.");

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
							entityTypeName,//new TypeName(entityTypeName.token, null, null),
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

		// Add new struct to global list for reuse.
		allStructs = allStructs.Add(allStruct);

		return allStruct;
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
				var paramTypeDef = param.getTypeDefine();
				foreach (var entityVarDef in entityCode.varDefines)
				{
					var entityVarTypeDef = entityVarDef.getTypeDefine();
					if (entityVarTypeDef == paramTypeDef)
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

	private static VarDefine? findMatchingEntityVarDef(Parameter parameter, TypeDefine entityDef)
	{
		if (entityDef.definition is not CodeScope entityCode)
		{
			throw new Compiler.Error("Entity define must have CodeScope definition.");
		}

		if (entityCode.varDefines == null)
		{
			throw new Compiler.Error("Entity define must have variable definitions.");
		}

		var paramTypeDef = parameter.getTypeDefine();
		foreach (var varDef in entityCode.varDefines)
		{
			var varTypeDef = varDef.getTypeDefine();
			if (varTypeDef == paramTypeDef)
			{
				return varDef; // TODO: Check for `me` here.
			}
		}

		return null;
	}

	private bool hasMatchingAspectCount(TypeDefine allStruct)
	{
		if (allStruct.definition is not CodeScope allCode)
		{
			throw new Compiler.Error("Entity define must have CodeScope definition.");
		}

		if (allCode.varDefines == null)
		{
			throw new Compiler.Error("Entity define must have variable definitions.");
		}

		var memberCount = 0;
		foreach (var varDef in allCode.varDefines)
		{
			var varTypeDef = varDef.getTypeDefine()!;
			if (varTypeDef.keyToken.kind == Token.Kind.AspectKeyword)
			{
				memberCount++;
			}
		}

		return this.parameters.Length == memberCount;
	}

	private bool hasMatchingAspects(TypeDefine allStruct)
	{
		// NOTE: It's important to check matching counts first.
		// Otherwise we will match with existing all-structs which contain MORE aspects then we're looking for and
		// they will not match every entity type with ONLY the aspects we're currently trying to match.
		if (!this.hasMatchingAspectCount(allStruct))
		{
			return false;
		}

		foreach (var param in this.parameters)
		{
			var varDef = findMatchingEntityVarDef(param, allStruct);
			if (varDef == null) return false;
		}

		return true;
	}

	// ---

	private static bool isParamEntityOrAspect(Parameter param)
	{
		var paramTypeDef = param.getTypeDefine()!;
		switch (paramTypeDef.keyToken.kind)
		{
			//case Token.Kind.EntityKeyword:
			case Token.Kind.AspectKeyword:
				return true;
		}

		return false;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		foreach (var param in this.parameters)
		{
			param.resolveStructure(ownModule, ownScope, null);

			if (!isParamEntityOrAspect(param))
			{
				throw new Compiler.Error($"All statement parameter must be Aspect type: {param.nameToken.toText()}");
				//throw new Compiler.Error($"All statement parameter must be Aspect or Entity type: {param.nameToken.toText()}");
			}
		}

		// NOTE: Do NOT resolve definition here as it gets resolved AFTER the injection process!
		//this.definition.resolveStructure(ownModule, ownScope);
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

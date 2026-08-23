using Ez;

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

	public static void injectAllSetup(int line = 0)
	{
		var mainFunc = Compiler.findMainFunc();
		if (mainFunc.definition is not CodeScope mainCode) throw new Compiler.Error("Failed to inject All setup: Invalid main function");

		var setupCallToken = Token.Name("setup", line);

		var dotToken = Token.DotOperator(line);
		var openParamToken = Token.OpenParameter(line);
		var closeParamToken = Token.CloseParameter(line);

		foreach (var allStruct in allStructs)
		{
			var allStructTypeName = allStruct.getTypeName();
			if (allStructTypeName == null) throw new Compiler.Error($"Failed to inject All setup: TypeName is null - {allStruct.nameToken.toText()}");

			mainCode.insertNode(
				new Call(
					new Operator(
						dotToken,
						allStructTypeName,
						new Name(setupCallToken)
					),
					openParamToken,
					closeParamToken,
					new Node[] { }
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
		var line = 0; // TODO: pass to function.

		var allStruct = this.findOrMakeAllStruct();

		var varKeyToken = Token.VarKeyword(line);
		var forKeyToken = Token.ForKeyword(line);

		var intTypeToken = Token.Ez_Int(line);

		var countToken = Token.Name("count", line);
		var listToken = Token.Name("list", line);

		var entityTypeToken = Token.Name("_entityType", line);
		var entityGroupToken = Token.Name("_entityGroup", line);
		var entityCountToken = Token.Name("_entityCount", line);
		var entityIndexToken = Token.Name("_entityIndex", line);
		var entityCountMemberToken = Token.Name("entityCount", line);

		var meToken = Token.MeKeyword(line);
		var dotToken = Token.DotOperator(line);
		
		var mulOpToken = Token.MultiplyOperator(line);
		var plusOpToken = Token.PlusOperator(line);
		var equalToken = Token.EqualOperator(line);
		var lessThanToken = Token.LessThanOperator(line);

		var zeroLitToken = Token.ZeroLiteral(line);
		var oneLitToken = Token.OneLiteral(line);

		var ptrToken = Token.MultiplyOperator(line);
		//var ptrTypeMarks = new TypeMarks(null, [new TypeMark(ptrToken, null)]);

		var openBracketToken = Token.OpenBracket(line);
		var closeBracketToken = Token.CloseBracket(line);

		var nodes = new Node[] { };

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
					openBracketToken,
					closeBracketToken,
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

			var paramAspectToken = Token.Name(param.getAspectsName(), line);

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
						openBracketToken,
						closeBracketToken,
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

	private TypeDefine findOrMakeAllStruct(int line = 0)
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

		var structKeyToken = Token.StructKeyword(line);
		var funcKeyToken = Token.FuncKeyword(line);
		var varKeyToken = Token.VarKeyword(line);

		var cModuleToken = Token.C(line);
		var libModuleToken = Token.C_Lib(line);
		var mallocCallToken = Token.C_Lib_malloc(line);
		var sizeofCallToken = Token.C_sizeof(line);

		var setupToken = Token.Name("setup", line);
		var listToken = Token.Name("list", line);
		var countToken = Token.Name("count", line);
		var entityCountToken = Token.Name("entityCount", line);

		var intTypeToken = Token.Ez_Int(line);

		var meToken = Token.MeKeyword(line);
		var dotToken = Token.DotOperator(line);

		var mulOpToken = Token.MultiplyOperator(line);
		var equalToken = Token.EqualOperator(line);

		var ptrToken = Token.MultiplyOperator(line);
		var ptrTypeMarks = new TypeMarks(null, [new TypeMark(ptrToken, null)]);

		var openParamToken = Token.OpenParameter(line);
		var closeParamToken = Token.CloseParameter(line);
		var openBracketToken = Token.OpenBracket(line);
		var closeBracketToken = Token.CloseBracket(line);

		// Inject generated "all type" into module.
		// TODO: Inject into `Ez` module instead.
		id++; // Increment ID so each struct is unique.

		var allStructToken = Token.TypeName($"_All{id}", line);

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
		var countLenText = entityDefs.Length.ToString();
		setupFuncCode.addNode(
			new Operator(
				equalToken,
				new Name(countToken),
				new Literal(Token.IntLiteral(countLenText, line))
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
					openParamToken,
					closeParamToken,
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
								openParamToken,
								closeParamToken,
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
			var rowIndexToken = Token.IntLiteral(rowIndexString, line);
			var rowVarToken = Token.Name($"row{rowIndexString}", line);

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
						openBracketToken,
						closeBracketToken,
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

				var entityVarDef = findMatchingEntityVarDef(param, entityDef);
				if (entityVarDef == null) throw new Compiler.Error("Failed to find aspect var define in entity definition.");

				var aspectsNameToken = Token.Name(param.getAspectsName(), line);
				var entityVarToken = Token.Name(entityVarDef.getAspectsName(), line);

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
using Ez;

public class AllAction : KeyAction
{
	public ParamDefine[] parameters;
	public LocalScope definition;

	private static int id; // Increments with each `all` action found.
	private static TypeDefine[] allStructs = []; // Contains every `All` type generated.

	internal static readonly Token setup_NameToken = Token.Name("setup");
	internal static readonly Token count_NameToken = Token.Name("count");
	internal static readonly Token list_NameToken = Token.Name("list");

	internal static readonly Token _entityType_NameToken = Token.Name("_entityType");
	internal static readonly Token _entityGroup_NameToken = Token.Name("_entityGroup");
	internal static readonly Token _entityCount_NameToken = Token.Name("_entityCount");
	internal static readonly Token _entityIndex_NameToken = Token.Name("_entityIndex");

	public AllAction(
		Module? ownModule,
		KeyDefine? ownDefine,
		CodeScope? ownScope,
		Token keyToken,
		ParamDefine[] parameters,
		LocalScope definition
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		keyToken
	)
	{
		foreach (var param in parameters)
		{
			if (param.isIn())
			{
				throw new Compiler.Error($"`in` modifier is not valid on `all` loop parameters: {param.nameToken.toError()}");
			}
		}

		this.parameters = parameters;
		this.definition = definition;
		definition.owner = this;
	}

	public static void injectAllSetup()
	{
		var mainFunc = Compiler.findMainFunc();
		if (mainFunc.definition is not CodeScope mainCode) throw new Compiler.Error("Failed to inject All setup: Invalid main function");

		foreach (var allStruct in allStructs)
		{
			var allStructTypeName = allStruct.getTypeName();
			if (allStructTypeName == null) throw new Compiler.Error($"Failed to inject All setup: TypeName is null - {allStruct.nameToken.toText()}");

			Node targetTypeNode = allStructTypeName;
			if (allStruct.ownModule != null && allStruct.ownModule != mainFunc.ownModule)
			{
				targetTypeNode = new DotOperator(
					Token.DotOperator,
					new TypeName(allStruct.ownModule.nameToken, null, null),
					allStructTypeName
				);
			}

			mainCode.insertNode(
				new Call(
					new DotOperator(
						Token.DotOperator,
						targetTypeNode,
						new Name(setup_NameToken)
					),
					Token.OpenParameter,
					Token.CloseParameter,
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
		var allStruct = this.findOrMakeAllStruct();

		var nodes = new Node[] { };

		// Ez: `var entityType Int = 0`
		var entityTypeVarDef = new VarDefine(
			this.ownModule,
			this.ownDefine,
			this.definition,
			Token.VarKeyword,
			null,
			_entityType_NameToken,
			new TypeName(Token.Ez_Int, null, null),
			null,
			new Assignment(
				Token.EqualOperator,
				new IntegerLiteral(Token.ZeroLiteral)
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
			Token.ForKeyword,
			new BinaryOperator(
				Token.LessThanOperator,
				new Name(_entityType_NameToken),
				new DotOperator(
					Token.DotOperator,
					allStructTypeName,
					new Name(count_NameToken)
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
			Token.VarKeyword,
			null,
			_entityGroup_NameToken,
			allStructTypeName,//new TypeName(allStructTypeName.token, null, ptrTypeMarks), // NOTE: Technically we could do a local copy instead of poointer here.. which might be more effecient.
			null,
			new Assignment(
				Token.EqualOperator,
				new Bracket(
					new DotOperator(
						Token.DotOperator,
						allStructTypeName,
						new Name(list_NameToken)
					),
					Token.OpenBracket,
					Token.CloseBracket,
					new Node[] { new Name(_entityType_NameToken) }
				)
			)
		);

		// Ez: `var entityCount Int = entityGroup.entityCount`
		var entityCountVarDef = new VarDefine(
			this.ownModule,
			this.ownDefine,
			entityTypeForScope,
			Token.VarKeyword,
			null,
			_entityCount_NameToken,
			new TypeName(Token.Ez_Int, null, null),
			null,
			new Assignment(
				Token.EqualOperator,
				new DotOperator(
					Token.DotOperator,
					new Name(_entityGroup_NameToken),
					new Name(TypeDefine.entityCount_NameToken)
				)
			)
		);

		// Ez: `var entityIndex Int = 0`
		var entityIndexVarDef = new VarDefine(
			this.ownModule,
			this.ownDefine,
			entityTypeForScope,
			Token.VarKeyword,
			null,
			_entityIndex_NameToken,
			new TypeName(Token.Ez_Int, null, null),
			null,
			new Assignment(
				Token.EqualOperator,
				new IntegerLiteral(Token.ZeroLiteral)
			)
		);

		entityTypeForScope.addNode(entityGroupVarDef);
		entityTypeForScope.addNode(entityCountVarDef);
		entityTypeForScope.addNode(entityIndexVarDef);

		// Ez: `ref paramArray Aspect = entityGroup.paramArray`
		foreach (var param in this.parameters)
		{
			var paramTypDef = param.getTypeDefine();
			var paramTypeName = param.getTypeName();
			var paramAspectToken = Token.Name(param.getItemsName());

			var paramTypeVarDef = findMatchingEntityVarDef(param, allStruct);
			if (paramTypeVarDef == null) throw new Compiler.Error($"Failed to find matching aspects for all parameter: {param.nameToken.toText()}");

			var paramAspectVarDef = new VarDefine(
				this.ownModule,
				this.ownDefine,
				entityTypeForScope,
				Token.RefKeyword, null,
				paramAspectToken,
				new TypeName(paramTypeName!.token, null, [Token.ArrayPointer]), null,
				new Assignment(
					Token.EqualOperator,
					new DotOperator(
						Token.DotOperator,
						new Name(_entityGroup_NameToken),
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
			Token.ForKeyword,
			new BinaryOperator(
				Token.LessThanOperator,
				new Name(_entityIndex_NameToken),
				new Name(_entityCount_NameToken)
			),
			entityIndexForScope
		);

		entityIndexForScope.owner = entityIndexForAciton;
		entityTypeForScope.addNode(entityIndexForAciton);

		// Ez: `ref aspect Aspect = paramAspects[entityIndex]`
		foreach (var param in this.parameters)
		{
			var paramAspectSource = new Source(param.getItemsName());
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
				Token.RefKeyword, null,
				param.nameToken,
				new TypeName(paramTypeName!.token, null, null), null,
				new Assignment(
					Token.EqualOperator,
					new Bracket(
						new Name(paramAspectToken),
						Token.OpenBracket,
						Token.CloseBracket,
						new Node[] { new Name(_entityIndex_NameToken) }
					)
				)
			);

			paramVarDef.isAllBinding = true;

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
			new BinaryOperator(
				Token.EqualOperator,
				new Name(_entityIndex_NameToken),
				new BinaryOperator(
					Token.PlusOperator,
					new Name(_entityIndex_NameToken),
					new IntegerLiteral(Token.OneLiteral)
				)
			)
		);

		// Ez: `entityType = entityType + 1`
		entityTypeForScope.addNode(
			new BinaryOperator(
				Token.EqualOperator,
				new Name(_entityType_NameToken),
				new BinaryOperator(
					Token.PlusOperator,
					new Name(_entityType_NameToken),
					new IntegerLiteral(Token.OneLiteral)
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

		var itemPtrMark = new Token[] { Token.MultiplyOperator };
		var arrayPtrMark = new Token[] { Token.ArrayPointer };
		var entitiesPtrMarks = new Token[] { Token.ArrayPointer, Token.MultiplyOperator };

		// Inject generated "all type" into module.
		// TODO: Inject into `Ez` module instead.
		id++; // Increment ID so each struct is unique.

		var allStructToken = Token.TypeName($"_All{id}");

		var allStruct = new TypeDefine(
			this.ownModule,
			this.ownModule,
			moduleCode,
			Token.StructKeyword,
			null,
			new TypeName(allStructToken, null, null),
			null,
			null
		);

		var allStructCode = new CodeScope();
		allStruct.setDefinition(allStructCode);

		// Ez: `var list AllStruct[]`
		var listVarDef = new VarDefine(
			this.ownModule,
			allStruct,
			allStructCode,
			Token.VarKeyword,
			null,
			list_NameToken,
			new TypeName(allStructToken, null, arrayPtrMark),
			null, null
		);

		// Ez: `var count Int`
		var countVarDef = new VarDefine(
			this.ownModule,
			allStruct,
			allStructCode,
			Token.VarKeyword,
			null,
			count_NameToken,
			new TypeName(Token.Ez_Int, null, null),
			null, null
		);

		// Ez: `var me.entityCount Int*`
		var entityCountVarDef = new VarDefine(
			this.ownModule,
			allStruct,
			allStructCode,
			Token.VarKeyword,
			Token.MeKeyword,
			TypeDefine.entityCount_NameToken,
			new TypeName(Token.Ez_Int, null, itemPtrMark),
			null, null
		);

		allStructCode.addNode(listVarDef);
		allStructCode.addNode(countVarDef);
		allStructCode.addNode(entityCountVarDef);

		// Ez: `var me.paramAspects AspectType[]*` (points at the entity type's backing array, which moves when it grows)
		foreach (var param in this.parameters)
		{
			var paramTypeName = param.getTypeName()!;
			
			var paramVarNameSource = new Source(param.getItemsName());
			var paramVarNameToken = new Token(paramVarNameSource) {
				kind = Token.Kind.LowerCaseWord,
				last = paramVarNameSource.text.Length
			};

			var paramVarDef = new VarDefine(
				this.ownModule,
				allStruct,
				allStructCode,
				Token.VarKeyword,
				Token.MeKeyword,
				paramVarNameToken,
				new TypeName(paramTypeName.token, null, entitiesPtrMarks),
				null, null
			);
			paramVarDef.isCompilerGenerated = true;

			allStructCode.addNode(paramVarDef);
		}

		// Ez: `func setup() {}`
		var setupFuncDef = new FuncDefine(
			this.ownModule,
			allStruct,
			allStructCode,
			Token.FuncKeyword,
			null,
			setup_NameToken,
			new ParamDefine[] { },
			null,
			null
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
			new BinaryOperator(
				Token.EqualOperator,
				new Name(count_NameToken),
				new IntegerLiteral(Token.IntLiteral(countLenText))
			)
		);

		// Ez: `list = Ez.RAM.allocFlex(count * C.Lib.sizeof(All))`
		setupFuncCode.addNode(
			new BinaryOperator(
				Token.EqualOperator,
				new Name(list_NameToken),
				new Call(
					new DotOperator(
						Token.DotOperator,
						new DotOperator(
							Token.DotOperator,
							new TypeName(Token.Ez, null, null),
							new TypeName(Token.Ez_RAM, null, null)
						),
						new Name(Token.Ez_RAM_allocFlex)
					),
					Token.OpenParameter,
					Token.CloseParameter,
					new Node[]
					{
						new BinaryOperator(
							Token.MultiplyOperator,
							new Name(count_NameToken),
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
			var rowIndexToken = Token.IntLiteral(rowIndexString);
			var rowVarToken = Token.Name($"row{rowIndexString}");

			// Ez: `var row All* = list[i]`
			var rowVarDef = new VarDefine(
				this.ownModule,
				setupFuncDef,
				setupFuncCode,
				Token.VarKeyword,
				null,
				rowVarToken,
				new TypeName(allStructToken, null, itemPtrMark),
				null,
				new Assignment(
					Token.EqualOperator,
					new Bracket(
						new Name(list_NameToken),
						Token.OpenBracket,
						Token.CloseBracket,
						new Node[] { new IntegerLiteral(rowIndexToken) }
					)
				)
			);

			setupFuncCode.addNode(rowVarDef);

			// Ez: `row.entityCount = EntityType.entityCount`
			setupFuncCode.addNode(
				new BinaryOperator(
					Token.EqualOperator,
					new DotOperator(
						Token.DotOperator,
						new Name(rowVarDef.nameToken),
						new Name(TypeDefine.entityCount_NameToken)
					),
					new DotOperator(
						Token.DotOperator,
						entityTypeName,//new TypeName(entityTypeName.token, null, null),
						new Name(TypeDefine.entityCount_NameToken)
					)
				)
			);

			// Ez: `row.aspectsType = EntityType.aspectsType`
			foreach (var param in this.parameters)
			{
				var aspectsNameToken = Token.Name(param.getItemsName());
				var entityVarToken = TypeDefine.entityArray_NameToken;
				if (param.getTypeDefine()!.keyToken.kind != Token.Kind.EntityKeyword)
				{
					var entityVarDef = findMatchingEntityVarDef(param, entityDef);
					if (entityVarDef == null) throw new Compiler.Error("Failed to find aspect var define in entity definition.");
					entityVarToken = Token.Name(entityVarDef.getItemsName());
				}

				setupFuncCode.addNode(
					new BinaryOperator(
						Token.EqualOperator,
						new DotOperator(
							Token.DotOperator,
							new Name(rowVarDef.nameToken),
							new Name(aspectsNameToken)
						),
						new DotOperator(
							Token.DotOperator,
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

	// True when the loop can reach an instance of this entity type.
	internal bool mayVisit(TypeDefine entity)
	{
		if (this.parameters.Length == 1 && this.parameters[0].getTypeDefine() is TypeDefine { } target && target.isEntity())
		{
			TypeDefine? type = entity;
			while (type != null)
			{
				if (type == target) return true;
				type = type.getBaseDefine();
			}
			return false;
		}

		foreach (var param in this.parameters)
		{
			var paramType = param.getTypeDefine();
			var found = false;
			foreach (var field in entity.entityAspectFields())
			{
				if (field.getTypeDefine() == paramType) { found = true; break; }
			}
			if (!found) return false;
		}
		return true;
	}

	private TypeDefine[] findMatchingEntityTypes()
	{
		if (this.parameters.Length == 1 && this.parameters[0].getTypeDefine() is TypeDefine entity && entity.keyToken.kind == Token.Kind.EntityKeyword)
		{
			return [entity];
		}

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
				foreach (var entityVarDef in entityDef.entityAspectFields())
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

	private static VarDefine? findMatchingEntityVarDef(ParamDefine parameter, TypeDefine entityDef)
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
		if (entityDef.isEntity())
		{
			foreach (var field in entityDef.entityAspectFields())
			{
				if (field.getTypeDefine() == paramTypeDef) return field;
			}
			return null;
		}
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
			if (varTypeDef.keyToken.kind is Token.Kind.AspectKeyword or Token.Kind.EntityKeyword)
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

	private static bool isParamEntityOrAspect(ParamDefine param)
	{
		var paramTypeDef = param.getTypeDefine()!;
		switch (paramTypeDef.keyToken.kind)
		{
			case Token.Kind.EntityKeyword:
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
				throw new Compiler.Error($"`all` parameters must be aspect or entity types: {param.nameToken.toError()}");
			}
			if (param.getTypeDefine()!.keyToken.kind == Token.Kind.EntityKeyword && this.parameters.Length != 1)
			{
				throw new Compiler.Error($"An entity must be the only parameter of an `all` loop: {param.nameToken.toError()}");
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

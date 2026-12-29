using Ez;

public class AllAction : KeyAction
{
	public ParamDefine[] parameters; // The aspects, or the one entity type.
	public ParamDefine? owner; // `all owner Entity, life Life`: the entity of the row, as a binding of a trait.
	public Node[] excluded = []; // `!Life`: the entity types with this aspect are left out.
	public Node[] excludedAbove = []; // `!up Place`: the nodes that have a node above with this aspect are left out.
	public LocalScope definition;

	// `Stage.running|loading` and `!Stage.cached`: the loop visits the hosts in these modes, or leaves them out. See `Mode`.
	public sealed class ModeFilter
	{
		internal Node type = null!;
		internal Token[] values = [];
		internal bool isExcluded;
		internal Token token;
		internal TypeDefine? define; // The `@mode` enum.
		internal ulong bits; // The values named, one bit each.
	}
	public ModeFilter[] modes = [];
	private static readonly System.Collections.Generic.Dictionary<TypeDefine, string> modeKeys = new(); // The modes each `All` type asks for.
	internal static readonly Token _start_NameToken = Token.Name("_start");
	internal static readonly Token _zero_NameToken = Token.Name("_zero");

	// What tells two loops with other modes apart: they do not share a table.
	private string modeKey()
	{
		var key = "";
		foreach (var filter in this.modes)
			key += $"{System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(filter.define!)}{(filter.isExcluded ? "!" : ":")}{filter.bits};";
		return key;
	}

	// The ranges of `entity` the loop visits, each as the first and last range (see `Mode`). Null when the loop visits
	// every row of the type, and empty when it visits none.
	private System.Collections.Generic.List<int[]>? modeRuns(TypeDefine entity)
	{
		if (this.modes.Length == 0) return null;
		var own = entity.modeEnum();
		var count = entity.modeCount();
		ulong allowed = ulong.MaxValue;
		var limited = false;
		foreach (var filter in this.modes)
		{
			if (filter.define != own)
			{
				// A host with no such mode is in none of its values: asked for, it is not visited; left out, it stays.
				if (!filter.isExcluded) return new System.Collections.Generic.List<int[]>();
				continue;
			}
			limited = true;
			if (filter.isExcluded) allowed &= ~filter.bits;
			else allowed &= filter.bits;
		}
		if (!limited) return null;

		// Value `i` is range `count - 1 - i`. Ranges side by side are visited as one.
		var runs = new System.Collections.Generic.List<int[]>();
		var first = -1;
		for (var range = 0; range <= count; ++range)
		{
			var isIn = range < count && (allowed & (1UL << (count - 1 - range))) != 0;
			if (isIn && first < 0) first = range;
			if (!isIn && first >= 0)
			{
				runs.Add(new[] { first, range - 1 });
				first = -1;
			}
		}
		if (runs.Count == 1 && runs[0][0] == 0 && runs[0][1] == count - 1) return null;
		return runs;
	}

	private void resolveModes(Module? ownModule, Scope? ownScope)
	{
		foreach (var filter in this.modes)
		{
			filter.type.resolveStructure(ownModule, ownScope, null);
			var define = filter.type.getTypeDefine();
			define = define?.getTypeDefine() ?? define;
			if (define == null || !define.isMode())
				throw new Compiler.Error($"`{filter.token.toText()}.{filter.values[0].toText()}` in an `all` loop asks for the hosts in a mode, so `{filter.token.toText()}` is a `@mode` enum: {filter.token.toError()}" + Compiler.guide("mode"));
			filter.define = define;
			filter.bits = 0;
			foreach (var value in filter.values)
			{
				var index = Mode.valueIndex(define, value);
				if (index < 0)
					throw new Compiler.Error($"`{define.nameToken.toText()}` has no value `{value.toText()}`: {value.toError()}" + Compiler.guide("mode"));
				if ((filter.bits & (1UL << index)) != 0)
					throw new Compiler.Error($"`{value.toText()}` is named twice: {value.toError()}" + Compiler.guide("mode"));
				filter.bits |= 1UL << index;
			}
			foreach (var other in this.modes)
			{
				if (other == filter) break;
				if (other.define == define)
					throw new Compiler.Error($"The loop names `{define.nameToken.toText()}` twice. Join the values with `|`, as in `{define.nameToken.toText()}.{other.values[0].toText()}|{filter.values[0].toText()}`: {filter.token.toError()}" + Compiler.guide("mode"));
			}
			var full = Mode.valueCount(define) == 64 ? ulong.MaxValue : (1UL << Mode.valueCount(define)) - 1;
			if (filter.isExcluded && filter.bits == full)
				throw new Compiler.Error($"The loop leaves out every value of `{define.nameToken.toText()}`, so it visits no host that has one. Leave out fewer: {filter.token.toError()}" + Compiler.guide("mode"));
		}
		if (this.modes.Length == 0) return;
		if (this.parameters.Length == 0 && this.owner == null && this.upTraits.Length == 0)
			throw new Compiler.Error($"An `all` loop that only names a mode binds nothing. Bind an aspect or the entity, as in `all ship Ship, {this.modes[0].token.toText()}.{this.modes[0].values[0].toText()}`: {this.keyToken.toError()}" + Compiler.guide("mode"));
		if (this.isBy)
			throw new Compiler.Error($"An `all` loop with `by` cannot name a mode yet: {this.byToken.toError()}" + Compiler.guide("mode"));
	}
	private static readonly System.Collections.Generic.Dictionary<TypeDefine, TypeDefine[]> excludedAspects = new(); // What each `All` type leaves out.
	private static readonly System.Collections.Generic.Dictionary<TypeDefine, TypeDefine[]> excludedAboveAspects = new(); // And what it leaves out by the nodes above.

	// Set when the loop is rewritten into plain loops.
	internal LocalScope? body; // The scope that holds the bindings and the written statements.
	internal readonly System.Collections.Generic.List<VarDefine> bindings = new(); // The variables of the loop.
	internal VarDefine? entityBinding; // The one that is the entity itself: the owner, or the entity parameter.
	internal bool mayGrow; // The body may create an entity the loop may visit (found by `AllLoopAnalysis`).
	internal bool isBy; // `by 64` or `by *`: the rows are handed to the workers in pieces.
	internal Token byToken;
	internal Node? by; // The number of rows in a piece; null for `*`.

	private static readonly System.Collections.Generic.Dictionary<TypeDefine, TypeDefine> ownerTraits = new(); // The trait of each `All` type that binds an owner.
	internal static readonly Token _owners_NameToken = Token.Name("_owners");
	internal static readonly Token _table_NameToken = Token.Name("_table");

	private static int id; // Increments with each `all` action found.
	private static TypeDefine[] allStructs = []; // Contains every `All` type generated.

	internal static readonly Token setup_NameToken = Token.Name("setup");
	internal static readonly Token count_NameToken = Token.Name("count");
	internal static readonly Token list_NameToken = Token.Name("list");

	internal static readonly Token _entityType_NameToken = Token.Name("_entityType");
	internal static readonly Token _entityGroup_NameToken = Token.Name("_entityGroup");
	internal static readonly Token _entityCount_NameToken = Token.Name("_entityCount");
	internal static readonly Token _sameHost_NameToken = Token.Name("_sameHost");
	private static readonly System.Collections.Generic.HashSet<TypeDefine> upStructs = new();
	internal static readonly Token _hostCount_NameToken = Token.Name("_hostCount");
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
				throw new Compiler.Error($"`in` modifier is not valid on `all` loop parameters: {param.nameToken.toError()}" + Compiler.guide("all"));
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
				// The module may be one the entry module cannot name (a block inside another module, or a module
				// made from a generic one), so the name stands for it and is not looked up.
				targetTypeNode = new DotOperator(
					Token.DotOperator,
					new TypeName(allStruct.ownModule.nameToken, null, null) { define = allStruct.ownModule, isPrebound = true },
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

		// Ez: `var hostCount Int = 0`: how many instances the first row of an entity type saw. Its other nodes
		// visit no more than that, so an entity created during the loop is not visited by a later node's row.
		nodes = nodes.Add(
			new VarDefine(
				this.ownModule, this.ownDefine, this.definition, Token.VarKeyword, null,
				_hostCount_NameToken, new TypeName(Token.Ez_Int, null, null), null,
				new Assignment(Token.EqualOperator, new IntegerLiteral(Token.ZeroLiteral))
			)
		);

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
				// A loop that names a mode starts where the range of the row starts.
				this.modes.Length != 0
					? new DotOperator(Token.DotOperator, new Name(_entityGroup_NameToken), new Name(_start_NameToken))
					: new IntegerLiteral(Token.ZeroLiteral)
			)
		);

		entityTypeForScope.addNode(entityGroupVarDef);
		entityTypeForScope.addNode(entityCountVarDef);
		entityTypeForScope.addNode(entityIndexVarDef);

		// Ez: `if entityGroup._sameHost == 0 { hostCount = entityCount }`
		var firstRowScope = new LocalScope();
		firstRowScope.addNode(new BinaryOperator(Token.EqualOperator, new Name(_hostCount_NameToken), new Name(_entityCount_NameToken)));
		entityTypeForScope.addNode(
			new IfAction(
				this.ownModule, this.ownDefine, entityTypeForScope, Token.IfKeyword,
				new BinaryOperator(
					Token.IsEqualOperator,
					new DotOperator(Token.DotOperator, new Name(_entityGroup_NameToken), new Name(_sameHost_NameToken)),
					new IntegerLiteral(Token.ZeroLiteral)
				),
				firstRowScope
			)
		);

		// Ez: `if hostCount < entityCount { entityCount = hostCount }`
		var laterRowScope = new LocalScope();
		laterRowScope.addNode(new BinaryOperator(Token.EqualOperator, new Name(_entityCount_NameToken), new Name(_hostCount_NameToken)));
		entityTypeForScope.addNode(
			new IfAction(
				this.ownModule, this.ownDefine, entityTypeForScope, Token.IfKeyword,
				new BinaryOperator(Token.LessThanOperator, new Name(_hostCount_NameToken), new Name(_entityCount_NameToken)),
				laterRowScope
			)
		);

		var storage = new System.Collections.Generic.List<Node>(); // Each array the loop reads, then where the row keeps it.

		// Ez: `ref paramArray Aspect = entityGroup.paramArray`
		foreach (var param in this.parameters)
		{
			var paramTypDef = param.getTypeDefine();
			var paramTypeName = param.getTypeName();
			var paramAspectToken = Token.Name(param.getItemsName());

			// A table with an `up` column belongs to this loop alone, so its columns have this loop's names.
			var paramTypeVarDef = this.hasUp() ? findColumn(param, allStruct) : findMatchingEntityVarDef(param, allStruct);
			if (paramTypeVarDef == null) throw new Compiler.Error($"Failed to find matching aspects for all parameter: {param.nameToken.toText()}");

			var paramAspectVarDef = new VarDefine(
				this.ownModule,
				this.ownDefine,
				entityTypeForScope,
				Token.RefKeyword, null,
				paramAspectToken,
				sameType(paramTypeName!, [Token.ArrayPointer], null), null,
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
			storage.Add(new Name(paramAspectToken));
			storage.Add(new DotOperator(Token.DotOperator, new Name(_entityGroup_NameToken), new Name(paramTypeVarDef.nameToken)));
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

		Node? entitySlot = null; // The slot of the entity the loop binds, read again after the body.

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
			Node paramValue = new Bracket(
				new Name(paramAspectToken),
				Token.OpenBracket,
				Token.CloseBracket,
				new Node[] { new Name(_entityIndex_NameToken) }
			);
			var paramVarDef = new VarDefine(
				this.ownModule,
				this.ownDefine,
				entityIndexForScope,
				Token.RefKeyword, null,
				param.nameToken,
				sameType(paramTypeName!, null, isOptionalUp(param) ? Token.QuestionMark : null), null,
				new Assignment(Token.EqualOperator, isOptionalUp(param) ? new Literal(Token.NoneLiteral) : paramValue)
			);

			paramVarDef.isAllBinding = true;
			this.bindings.Add(paramVarDef);
			if (param.getTypeDefine()!.keyToken.kind == Token.Kind.EntityKeyword)
			{
				this.entityBinding = paramVarDef;
				ownerLoops[paramVarDef] = this;
				entitySlot = new Bracket(new Name(paramAspectToken), Token.OpenBracket, Token.CloseBracket, new Node[] { new Name(_entityIndex_NameToken) });
			}

			// Add local vars to loop scope.
			entityIndexForScope.addNode(paramVarDef);

			// Ez: `if entityGroup._no_parent == 0 { parent = parentArray[entityIndex] }`
			if (isOptionalUp(param))
			{
				var foundScope = new LocalScope();
				foundScope.addNode(new BinaryOperator(Token.EqualOperator, new Name(param.nameToken), paramValue));
				entityIndexForScope.addNode(
					new IfAction(
						this.ownModule, this.ownDefine, entityIndexForScope, Token.IfKeyword,
						new BinaryOperator(
							Token.IsEqualOperator,
							new DotOperator(Token.DotOperator, new Name(_entityGroup_NameToken), new Name(missingToken(param))),
							new IntegerLiteral(Token.ZeroLiteral)
						),
						foundScope
					)
				);
			}
		}
		this.body = entityIndexForScope;

		// Ez: `ref parent Trait = { (*entityGroup._owners)[entityIndex] + entityGroup._offset_parent, entityGroup._table_parent }`
		foreach (var param in this.upTraits)
		{
			var upTypeName = new TypeName(param.getTypeName()!.token, null, null, isOptionalUp(param) ? Token.QuestionMark : null);
			// The trait may be declared inside a type (`MotherShip.Craft`), so it is not looked up by its last name.
			upTypeName.define = traitOf(param);
			upTypeName.isPrebound = true;
			var upVarDef = new VarDefine(
				this.ownModule,
				this.ownDefine,
				entityIndexForScope,
				Token.RefKeyword, null,
				param.nameToken,
				upTypeName, null,
				new Assignment(
					Token.EqualOperator,
					new AllOwner(
						new DotOperator(Token.DotOperator, new Name(_entityGroup_NameToken), new Name(_owners_NameToken)),
						new DotOperator(Token.DotOperator, new Name(_entityGroup_NameToken), new Name(upTableToken(param))),
						new Name(_entityIndex_NameToken),
						upTypeName
					)
					{
						offset = new DotOperator(Token.DotOperator, new Name(_entityGroup_NameToken), new Name(upOffsetToken(param)))
					}
				)
			);
			upVarDef.isAllBinding = true;
			entityIndexForScope.addNode(upVarDef);
			this.bindings.Add(upVarDef);
		}

		// Ez: `ref owner Trait = { (*entityGroup._owners)[entityIndex], entityGroup._table }`
		if (this.owner != null)
		{
			var ownerVarDef = new VarDefine(
				this.ownModule,
				this.ownDefine,
				entityIndexForScope,
				Token.RefKeyword, null,
				this.owner.nameToken,
				this.owner.getTypeName()!, null,
				new Assignment(
					Token.EqualOperator,
					new AllOwner(
						new DotOperator(Token.DotOperator, new Name(_entityGroup_NameToken), new Name(_owners_NameToken)),
						new DotOperator(Token.DotOperator, new Name(_entityGroup_NameToken), new Name(_table_NameToken)),
						new Name(_entityIndex_NameToken),
						this.owner.getTypeName()!
					)
				)
			);
			ownerVarDef.isAllBinding = true;
			entityIndexForScope.addNode(ownerVarDef);
			this.bindings.Add(ownerVarDef);
			this.entityBinding = ownerVarDef;
			ownerLoops[ownerVarDef] = this;
			entitySlot = new AllOwner(
				new DotOperator(Token.DotOperator, new Name(_entityGroup_NameToken), new Name(_owners_NameToken)),
				new DotOperator(Token.DotOperator, new Name(_entityGroup_NameToken), new Name(_table_NameToken)),
				new Name(_entityIndex_NameToken),
				this.owner.getTypeName()!
			);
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

		// The end of a pass: the count shrinks with what the body freed, the storage is looked up again when the
		// body may have moved it, and the index moves on unless the slot holds another entity now.
		var advance = new AllAdvance(
			this,
			new Name(_entityIndex_NameToken),
			new Name(_entityCount_NameToken),
			new DotOperator(Token.DotOperator, new Name(_entityGroup_NameToken), new Name(TypeDefine.entityCount_NameToken)),
			this.entityBinding != null && entitySlot != null ? new Name(this.entityBinding.nameToken) : null,
			entitySlot,
			storage.ToArray()
		);
		entityIndexForScope.addNode(advance);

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

	// Whether a loop of `module` may match nothing: `EmptyAll = Allow` in `[Ez]` of its `.ini`, or of a module it is in.
	private static bool allowsEmptyAll(Module? module)
	{
		while (module != null)
		{
			if (module.configFiles != null)
			{
				foreach (var config in module.configFiles)
				{
					var value = config.getValue("Ez", "EmptyAll");
					if (value == null) continue;
					value = value.Trim();
					if (value == "Allow") return true;
					if (value == "Error") return false;
					throw new Compiler.Error($"`EmptyAll = {value}` in `[Ez]` of '{config.where}': the value is `Allow` or `Error`." + Compiler.guide("all"));
				}
			}
			module = module.ownModule;
		}
		return false;
	}

	private TypeDefine findOrMakeAllStruct()
	{
		if (this.ownModule == null) throw new Compiler.Error("FAiled to find All struct: Module is null" + Compiler.guide("all"));
		if (this.ownModule.definition is not CodeScope moduleCode) throw new Compiler.Error("FAiled to find All struct: Module definition is not CodeScope" + Compiler.guide("all"));

		// Look through existing all struct defines for a match.
		foreach (var existingAllStruct in allStructs)
		{
			// The loop names the table without its module, so it shares one only with loops of its own module.
			if (existingAllStruct.ownModule != this.ownModule) continue;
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

		if (this.modes.Length != 0)
		{
			// Ez: `var me._start Int*` (where the range of the row starts) and `var _zero Int` (for a range that starts at the first row)
			var startVarDef = new VarDefine(this.ownModule, allStruct, allStructCode, Token.VarKeyword, Token.MeKeyword,
				_start_NameToken, new TypeName(Token.Ez_Int, null, itemPtrMark), null, null);
			startVarDef.isCompilerGenerated = true;
			allStructCode.addNode(startVarDef);
			var zeroVarDef = new VarDefine(this.ownModule, allStruct, allStructCode, Token.VarKeyword, null,
				_zero_NameToken, new TypeName(Token.Ez_Int, null, null), null, null);
			zeroVarDef.isCompilerGenerated = true;
			allStructCode.addNode(zeroVarDef);
		}

		// Ez: `var me._sameHost Int`: the row is another node of the entity type of the row before it.
		var sameHostVarDef = new VarDefine(
			this.ownModule, allStruct, allStructCode, Token.VarKeyword, Token.MeKeyword,
			_sameHost_NameToken, new TypeName(Token.Ez_Int, null, null), null, null
		);
		sameHostVarDef.isCompilerGenerated = true;
		allStructCode.addNode(sameHostVarDef);

		// Ez: `var me._owners Int*`, `var me._table Int*` (untyped: the entity type differs per row)
		var ownerTrait = this.owner?.getTypeDefine();
		ownerTrait = ownerTrait?.getTypeDefine() ?? ownerTrait;
		var hiddenFields = new System.Collections.Generic.List<Token>();
		if (ownerTrait != null || this.upTraits.Length != 0) hiddenFields.Add(_owners_NameToken);
		if (ownerTrait != null) hiddenFields.Add(_table_NameToken);
		foreach (var param in this.upTraits) hiddenFields.Add(upTableToken(param));
		foreach (var param in this.upTraits)
		{
			// Ez: `var me._offset_parent Int`: where the node is inside an instance.
			var offsetVarDef = new VarDefine(this.ownModule, allStruct, allStructCode, Token.VarKeyword, Token.MeKeyword,
				upOffsetToken(param), new TypeName(Token.Ez_Int, null, null), null, null);
			offsetVarDef.isCompilerGenerated = true;
			allStructCode.addNode(offsetVarDef);
		}
		{
			foreach (var hidden in hiddenFields)
			{
				var hiddenVarDef = new VarDefine(
					this.ownModule,
					allStruct,
					allStructCode,
					Token.VarKeyword,
					Token.MeKeyword,
					hidden,
					new TypeName(Token.Ez_Int, null, itemPtrMark),
					null, null
				);
				hiddenVarDef.isCompilerGenerated = true;
				allStructCode.addNode(hiddenVarDef);
			}
		}

		// Ez: `var me._no_parent Int` and `var me._empty_parent AspectType[]` (what the column points at when no node above has the aspect)
		foreach (var param in this.parameters)
		{
			if (!isOptionalUp(param)) continue;
			var missingVarDef = new VarDefine(this.ownModule, allStruct, allStructCode, Token.VarKeyword, Token.MeKeyword,
				missingToken(param), new TypeName(Token.Ez_Int, null, null), null, null);
			missingVarDef.isCompilerGenerated = true;
			allStructCode.addNode(missingVarDef);
			var emptyVarDef = new VarDefine(this.ownModule, allStruct, allStructCode, Token.VarKeyword, Token.MeKeyword,
				emptyToken(param), sameType(param.getTypeName()!, [Token.ArrayPointer], null), null, null);
			emptyVarDef.isCompilerGenerated = true;
			allStructCode.addNode(emptyVarDef);
		}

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
				sameType(paramTypeName, entitiesPtrMarks, null),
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
		var entityDefs = this.findMatchingRows();
		if (entityDefs.Count == 0 && !allowsEmptyAll(this.ownModule))
		{
			throw new Compiler.Error($"This `all` loop matches nothing: no node of the program has what it names. A module whose loops may match nothing says so with `EmptyAll = Allow` in `[Ez]` of its `.ini`: {this.keyToken.toError()}" + Compiler.guide("all"));
		}
		// With no rows the table is empty and the loop runs zero times.

		// Ez: `count = 1`
		var countLenText = entityDefs.Count.ToString();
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

		for (int i = 0; i < entityDefs.Count; i++)
		{
			var entityDef = entityDefs[i].entity;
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
						this.entityPath(entityDef),
						// The row ends where the next range starts, or with the last row of the type.
						new Name(entityDefs[i].endRange >= 0 ? Mode.startToken(entityDefs[i].endRange) : TypeDefine.entityCount_NameToken)
					)
				)
			);

			if (this.modes.Length != 0)
			{
				// Ez: `row._start = EntityType._modeStart1`, or `row._start = _zero`
				Node start = new Name(_zero_NameToken);
				if (entityDefs[i].startRange > 0) start = new DotOperator(Token.DotOperator, this.entityPath(entityDef), new Name(Mode.startToken(entityDefs[i].startRange)));
				setupFuncCode.addNode(
					new BinaryOperator(
						Token.EqualOperator,
						new DotOperator(Token.DotOperator, new Name(rowVarDef.nameToken), new Name(_start_NameToken)),
						start
					)
				);
			}

			// Ez: `row._sameHost = 0|1`
			setupFuncCode.addNode(
				new BinaryOperator(
					Token.EqualOperator,
					new DotOperator(Token.DotOperator, new Name(rowVarDef.nameToken), new Name(_sameHost_NameToken)),
					new IntegerLiteral(entityDefs[i].sameHost ? Token.OneLiteral : Token.ZeroLiteral)
				)
			);

			// Each `up` trait: the table of the node above that implements it, and where that node is in an instance.
			foreach (var param in this.upTraits)
			{
				var found = findAboveImpl(entityDef, entityDefs[i].node!, traitOf(param), param.isOwnNode, out var upPath, out var upType);
				setupFuncCode.addNode(
					new AllOwnerSetup(
						new DotOperator(Token.DotOperator, new Name(rowVarDef.nameToken), new Name(_owners_NameToken)),
						new DotOperator(Token.DotOperator, new Name(rowVarDef.nameToken), new Name(upTableToken(param))),
						new DotOperator(Token.DotOperator, this.entityPath(entityDef), new Name(TypeDefine.entityArray_NameToken)),
						entityDef,
						traitOf(param)
					)
					{
						implementer = found ? upType : null,
						path = upPath,
						offset = new DotOperator(Token.DotOperator, new Name(rowVarDef.nameToken), new Name(upOffsetToken(param)))
					}
				);
			}

			// The row's owner: where the entity type keeps its instances, and its table of the trait.
			if (ownerTrait != null)
			{
				setupFuncCode.addNode(
					new AllOwnerSetup(
						new DotOperator(Token.DotOperator, new Name(rowVarDef.nameToken), new Name(_owners_NameToken)),
						new DotOperator(Token.DotOperator, new Name(rowVarDef.nameToken), new Name(_table_NameToken)),
						new DotOperator(Token.DotOperator, this.entityPath(entityDef), new Name(TypeDefine.entityArray_NameToken)),
						entityDef,
						ownerTrait
					)
				);
			}

			// Ez: `row.aspectsType = EntityType.aspectsType`
			foreach (var param in this.parameters)
			{
				var aspectsNameToken = Token.Name(param.getItemsName());
				var entityVarToken = TypeDefine.entityArray_NameToken;
				if (param.getTypeDefine()!.keyToken.kind != Token.Kind.EntityKeyword)
				{
					var slot = entityDefs[i].node?.find(param.getTypeDefine());
					if (param.isUp) slot = findAbove(entityDef, entityDefs[i].node!, param.getTypeDefine());
					if (isOptionalUp(param))
					{
						// Ez: `row._no_parent = 0|1`
						setupFuncCode.addNode(
							new BinaryOperator(
								Token.EqualOperator,
								new DotOperator(Token.DotOperator, new Name(rowVarDef.nameToken), new Name(missingToken(param))),
								new IntegerLiteral(slot == null ? Token.OneLiteral : Token.ZeroLiteral)
							)
						);
					}
					if (slot == null && isOptionalUp(param))
					{
						// Ez: `row.parentArray = row._empty_parent`, an array that is never read.
						setupFuncCode.addNode(
							new BinaryOperator(
								Token.EqualOperator,
								new DotOperator(Token.DotOperator, new Name(rowVarDef.nameToken), new Name(aspectsNameToken)),
								new DotOperator(Token.DotOperator, new Name(rowVarDef.nameToken), new Name(emptyToken(param)))
							)
						);
						continue;
					}
					if (slot == null) throw new Compiler.Error("Failed to find aspect var define in entity definition.");
					entityVarToken = Token.Name(slot.arrayName);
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
							this.entityPath(entityDef),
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
		if (ownerTrait != null) ownerTraits[allStruct] = ownerTrait;
		excludedAspects[allStruct] = this.excludedDefines();
		modeKeys[allStruct] = this.modeKey();
		excludedAboveAspects[allStruct] = definesOf(this.excludedAbove);
		if (this.hasUp()) upStructs.Add(allStruct);

		return allStruct;
	}

	// The loop a binding is the entity of, when it is one: its owner, or its entity parameter.
	private static readonly System.Collections.Concurrent.ConcurrentDictionary<VarDefine, AllAction> ownerLoops = new();
	internal static AllAction? loopOfOwner(VarDefine binding)
	{
		if (ownerLoops.TryGetValue(binding, out var loop)) return loop;
		return null;
	}

	// True when the loop can reach an instance of this entity type.
	internal bool mayVisit(TypeDefine entity)
	{
		if (!this.ownerFits(entity)) return false;
		var visited = this.modeRuns(entity);
		if (visited != null && visited.Count == 0) return false;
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

		return this.matchingNodes(entity).Count != 0;
	}

	// The nodes of `entity` the loop visits: each one that has every aspect the loop names and none it leaves out.
	// A loop that names no aspect visits each instance once, at its root.
	private System.Collections.Generic.List<TypeDefine.HostNode> matchingNodes(TypeDefine entity)
	{
		var matches = new System.Collections.Generic.List<TypeDefine.HostNode>();
		if (!this.ownerFits(entity)) return matches;
		var visited = this.modeRuns(entity);
		if (visited != null && visited.Count == 0) return matches; // The loop asks for a mode the type does not have.

		var excluded = this.excludedDefines();
		foreach (var node in entity.hostNodes())
		{
			var fits = true;
			foreach (var left in excluded)
			{
				if (node.find(left) != null) { fits = false; break; }
			}
			foreach (var left in definesOf(this.excludedAbove))
			{
				if (findAbove(entity, node, left) != null) { fits = false; break; }
			}
			foreach (var param in this.parameters)
			{
				if (!fits) break;
				if (param.isUp)
				{
					// A node with nothing above it that has the aspect is left out, unless the parameter is optional.
					if (!isOptionalUp(param) && findAbove(entity, node, param.getTypeDefine()) == null) fits = false;
				}
				else if (node.find(param.getTypeDefine()) == null) fits = false;
			}
			foreach (var param in this.upTraits)
			{
				if (!fits) break;
				if (!isOptionalUp(param) && !findAboveImpl(entity, node, traitOf(param), param.isOwnNode, out _, out _)) fits = false;
			}
			if (fits) matches.Add(node);
			if (this.parameters.Length == 0) break;
		}
		return matches;
	}

	// `up parent Place?`: nil where no node above has the aspect.
	private static bool isOptionalUp(ParamDefine param) => param.isOptionalUp;

	private static Token missingToken(ParamDefine param) => Token.Name("_no_" + param.nameToken.toText());
	private static Token emptyToken(ParamDefine param) => Token.Name("_empty_" + param.nameToken.toText());

	internal ParamDefine[] upTraits = new ParamDefine[] { }; // `up parent Jointed`: bound to a node above, as a trait.

	// The type a parameter is written with, under other marks. The parameter may name it by a path
	// (`slot Smalls.Slot`), so the new name stands for the same type and is not looked up again.
	private static TypeName sameType(TypeName written, Token[]? pointers, Token? mark)
	{
		var name = new TypeName(written.token, null, pointers, mark);
		if (written.define != null)
		{
			name.define = written.define;
			name.isPrebound = true;
		}
		return name;
	}

	private static Token upTableToken(ParamDefine param) => Token.Name("_table_" + param.nameToken.toText());
	private static Token upOffsetToken(ParamDefine param) => Token.Name("_offset_" + param.nameToken.toText());

	// The nearest node above `node` whose type implements the trait: its path (empty for the root) and its type.
	// With `own`, the node itself and no other.
	private static bool findAboveImpl(TypeDefine entity, TypeDefine.HostNode node, TypeDefine trait, bool own, out VarDefine[] path, out TypeDefine? type)
	{
		var first = own ? node.path.Length : node.path.Length - 1;
		var last = own ? node.path.Length : 0;
		for (int depth = first; depth >= last; --depth)
		{
			type = entity;
			if (depth != 0)
			{
				type = node.path[depth - 1].getTypeDefine();
				type = type?.getTypeDefine() ?? type;
			}
			if (type == null || type.findTraitImpl(trait) == null) continue;
			path = new VarDefine[depth];
			for (int i = 0; i < depth; ++i) path[i] = node.path[i];
			return true;
		}
		path = new VarDefine[] { };
		type = null;
		return false;
	}

	private static TypeDefine traitOf(ParamDefine param)
	{
		var trait = param.getTypeDefine()!;
		return trait.getTypeDefine() ?? trait;
	}

	internal bool hasUp()
	{
		if (this.upTraits.Length != 0) return true;
		foreach (var param in this.parameters)
		{
			if (param.isUp) return true;
		}
		return false;
	}

	private static VarDefine? findColumn(ParamDefine param, TypeDefine allStruct)
	{
		if (allStruct.definition is not CodeScope { varDefines: not null } code) return null;
		foreach (var column in code.varDefines)
		{
			if (column.nameToken.isText(param.getItemsName())) return column;
		}
		return null;
	}

	// The nearest node above `node` in `entity` that has the aspect, or null.
	private static TypeDefine.AspectSlot? findAbove(TypeDefine entity, TypeDefine.HostNode node, TypeDefine? aspect)
	{
		TypeDefine.AspectSlot? best = null;
		var bestDepth = -1;
		foreach (var other in entity.hostNodes())
		{
			if (other.path.Length >= node.path.Length || other.path.Length <= bestDepth) continue;
			var isAbove = true;
			for (int i = 0; i < other.path.Length; ++i)
			{
				if (other.path[i] != node.path[i]) { isAbove = false; break; }
			}
			if (!isAbove) continue;
			var slot = other.find(aspect);
			if (slot == null) continue;
			best = slot;
			bestDepth = other.path.Length;
		}
		return best;
	}

	// One row of the loop's table.
	private sealed class Row
	{
		internal TypeDefine entity = null!;
		internal TypeDefine.HostNode? node;
		internal bool sameHost; // The row before this one is of the same entity type.
		internal int startRange; // With a mode: the range the row starts with. Zero is the first row of the type.
		internal int endRange = -1; // And the range after its last one, or -1 when it ends with the last row of the type.
	}

	private void setRange(Row row, int[]? run)
	{
		if (run == null) return;
		row.startRange = run[0];
		if (run[1] + 1 < row.entity.modeCount()) row.endRange = run[1] + 1;
	}

	// The entity type as the loop's module names it: with its modules in front when it is declared in another one.
	private Node entityPath(TypeDefine entity)
	{
		Node path = entity.getTypeName()!;
		if (entity.ownModule == this.ownModule) return path;

		var modules = new System.Collections.Generic.List<Module>();
		var module = entity.ownDefine as Module ?? entity.ownModule;
		while (module != null && module is not Package)
		{
			modules.Insert(0, module);
			module = module.ownDefine as Module;
		}
		if (modules.Count == 0) return path;

		Node front = new TypeName(modules[0].nameToken, null, null) { define = modules[0], isPrebound = true };
		for (var i = 1; i < modules.Count; ++i)
			front = new DotOperator(Token.DotOperator, front, new TypeName(modules[i].nameToken, null, null) { define = modules[i], isPrebound = true });
		return new DotOperator(Token.DotOperator, front, path);
	}

	private TypeDefine[] excludedDefines() { return definesOf(this.excluded); }

	private static TypeDefine[] definesOf(Node[] nodes)
	{
		var defines = new TypeDefine[] { };
		foreach (var node in nodes)
		{
			var define = node.getTypeDefine();
			define = define?.getTypeDefine() ?? define;
			if (define != null) defines = defines.Add(define);
		}
		return defines;
	}

	// True when the loop binds no owner, or `entity` implements the trait of the owner.
	private bool ownerFits(TypeDefine entity)
	{
		var trait = this.owner?.getTypeDefine();
		trait = trait?.getTypeDefine() ?? trait;
		if (trait == null) return true;
		return entity.freeFuncDefine != null && !entity.isGeneric() && !InitDefault.isHeaderType(entity) && entity.findTraitImpl(trait) != null;
	}

	private System.Collections.Generic.List<Row> findMatchingRows()
	{
		var rows = new System.Collections.Generic.List<Row>();
		if (this.parameters.Length == 1 && this.parameters[0].getTypeDefine() is TypeDefine entity && entity.keyToken.kind == Token.Kind.EntityKeyword)
		{
			var runs = this.modeRuns(entity);
			if (runs == null) runs = new System.Collections.Generic.List<int[]> { null! };
			foreach (var run in runs)
			{
				var row = new Row();
				row.entity = entity;
				this.setRange(row, run);
				rows.Add(row);
			}
			return rows;
		}

		foreach (var entityDef in Compiler.entityDefines)
		{
			if (entityDef.definition is not CodeScope) continue;

			// With a mode, the nodes of the type are visited once for each run of ranges.
			var runs = this.modeRuns(entityDef);
			if (runs == null) runs = new System.Collections.Generic.List<int[]> { null! };
			foreach (var run in runs)
			{
				var first = true;
				foreach (var node in this.matchingNodes(entityDef))
				{
					var row = new Row();
					row.entity = entityDef;
					row.node = node;
					row.sameHost = !first;
					this.setRange(row, run);
					rows.Add(row);
					first = false;
				}
			}
		}

		return rows;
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
			var varTypeDef = varDef.getTypeDefine();
			if (varTypeDef != null && varTypeDef.keyToken.kind is Token.Kind.AspectKeyword or Token.Kind.EntityKeyword)
			{
				memberCount++;
			}
		}

		return this.parameters.Length == memberCount;
	}

	private bool hasMatchingAspects(TypeDefine allStruct)
	{
		// A table with an `up` column is not shared: its columns are named after its loop's parameters.
		if (this.hasUp() || upStructs.Contains(allStruct)) return false;

		// NOTE: It's important to check matching counts first.
		// Otherwise we will match with existing all-structs which contain MORE aspects then we're looking for and
		// they will not match every entity type with ONLY the aspects we're currently trying to match.
		if (!this.hasMatchingAspectCount(allStruct))
		{
			return false;
		}

		// A table that binds an owner holds the rows of the types that implement its trait, and their tables.
		ownerTraits.TryGetValue(allStruct, out var structTrait);
		var ownTrait = this.owner?.getTypeDefine();
		ownTrait = ownTrait?.getTypeDefine() ?? ownTrait;
		if (structTrait != ownTrait) return false;

		// It asks for the same modes.
		modeKeys.TryGetValue(allStruct, out var structModes);
		if ((structModes ?? "") != this.modeKey()) return false;

		// And it leaves out the same aspects.
		var ownExcluded = this.excludedDefines();
		excludedAspects.TryGetValue(allStruct, out var structExcluded);
		if ((structExcluded?.Length ?? 0) != ownExcluded.Length) return false;
		foreach (var left in ownExcluded)
		{
			if (System.Array.IndexOf(structExcluded!, left) < 0) return false;
		}
		var ownAbove = definesOf(this.excludedAbove);
		excludedAboveAspects.TryGetValue(allStruct, out var structAbove);
		if ((structAbove?.Length ?? 0) != ownAbove.Length) return false;
		foreach (var left in ownAbove)
		{
			if (System.Array.IndexOf(structAbove!, left) < 0) return false;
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
		this.by?.resolveStructure(ownModule, ownScope, null);

		// A parameter of trait type binds the entity that owns the row.
		if (this.owner == null)
		{
			var kept = new ParamDefine[] { };
			foreach (var param in this.parameters)
			{
				param.resolveStructure(ownModule, ownScope, null);
				var paramType = param.getTypeDefine();
				paramType = paramType?.getTypeDefine() ?? paramType;
				if (paramType == null || !paramType.isTrait())
				{
					kept = kept.Add(param);
					continue;
				}
				if (param.isUp)
				{
					// `up parent Jointed`: the nearest node above that implements the trait.
					if (paramType.usesMe || paramType.isBuiltInTrait() || param.getTypeName()!.hasDecorations())
						throw new Compiler.Error($"`up` with a trait binds the nearest node above that implements it, so it names a trait a node can implement (`trait Jointed {{ ... }}`), written alone or with `?`: {param.nameToken.toError()}" + Compiler.guide("all"));
					this.upTraits = this.upTraits.Add(param);
					continue;
				}
				if (paramType.traitCategory == null && !paramType.isBuiltInTrait())
				{
					// `craft Craft`: the node of the row itself, as a trait it implements. Only such nodes are visited.
					if (paramType.usesMe || param.getTypeName()!.hasDecorations())
						throw new Compiler.Error($"A trait in an `all` loop binds the node that implements it, so it is a trait a node can implement, written alone: {param.nameToken.toError()}" + Compiler.guide("all"));
					param.isOwnNode = true;
					this.upTraits = this.upTraits.Add(param);
					continue;
				}
				if (this.owner != null)
					throw new Compiler.Error($"An `all` loop binds one owner, and `{this.owner.nameToken.toText()}` is it already: {param.nameToken.toError()}" + Compiler.guide("all"));
				if (paramType != Compiler.ezTrait_Entity && (paramType.traitCategory == null || !paramType.traitCategory.isEntity()))
					throw new Compiler.Error($"The owner in an `all` loop is an entity, so its type is `Entity` or a trait of `Entity` (`trait {paramType.nameToken.toText()} Entity`): {param.nameToken.toError()}" + Compiler.guide("all"));
				if (param.getTypeName()!.hasDecorations())
					throw new Compiler.Error($"The owner in an `all` loop is written as the trait alone: {param.nameToken.toError()}" + Compiler.guide("all"));
				this.owner = param;
			}
			this.parameters = kept;
		}

		foreach (var node in this.excluded)
		{
			node.resolveStructure(ownModule, ownScope, null);
			var left = node.getTypeDefine();
			left = left?.getTypeDefine() ?? left;
			var where = node.findSourceToken() ?? this.keyToken;
			if (left == null || !left.isAspect() || node.getTypeName()?.hasDecorations() == true)
				throw new Compiler.Error($"`!` in an `all` loop leaves out the entities that have an aspect, so it is followed by an aspect type: {where.toError()}" + Compiler.guide("all"));
			foreach (var param in this.parameters)
			{
				if (param.getTypeDefine() == left)
					throw new Compiler.Error($"`{param.nameToken.toText()}` asks for `{left.nameToken.toText()}` and `!{left.nameToken.toText()}` leaves it out, so the loop visits nothing: {where.toError()}" + Compiler.guide("all"));
				if (param.getTypeDefine()?.keyToken.kind == Token.Kind.EntityKeyword)
					throw new Compiler.Error($"A loop over one entity type cannot leave out an aspect: `{param.getTypeDefine()!.nameToken.toText()}` has it or does not: {where.toError()}" + Compiler.guide("all"));
			}
		}
		foreach (var node in this.excludedAbove)
		{
			node.resolveStructure(ownModule, ownScope, null);
			var left = node.getTypeDefine();
			left = left?.getTypeDefine() ?? left;
			var where = node.findSourceToken() ?? this.keyToken;
			if (left == null || !left.isAspect() || node.getTypeName()?.hasDecorations() == true)
				throw new Compiler.Error($"`!up` in an `all` loop leaves out the nodes that have a node above with an aspect, so it is followed by an aspect type: {where.toError()}" + Compiler.guide("all"));
			foreach (var param in this.parameters)
			{
				if (param.isUp && param.getTypeDefine() == left && !isOptionalUp(param))
					throw new Compiler.Error($"`up {param.nameToken.toText()}` asks for a `{left.nameToken.toText()}` above and `!up {left.nameToken.toText()}` leaves those out, so the loop visits nothing: {where.toError()}" + Compiler.guide("all"));
				if (param.getTypeDefine()?.keyToken.kind == Token.Kind.EntityKeyword)
					throw new Compiler.Error($"A loop over one entity type visits each entity once, at its root, which has nothing above it: {where.toError()}" + Compiler.guide("all"));
			}
		}
		if (this.excluded.Length + this.excludedAbove.Length != 0 && this.parameters.Length == 0 && this.owner == null)
			throw new Compiler.Error($"An `all` loop that only leaves out aspects binds nothing. Bind the entity, as in `all owner Entity, !Life`: {this.keyToken.toError()}" + Compiler.guide("all"));

		var own = 0;
		foreach (var param in this.parameters)
		{
			param.resolveStructure(ownModule, ownScope, null);

			if (!isParamEntityOrAspect(param))
			{
				throw new Compiler.Error($"`all` parameters must be aspect or entity types: {param.nameToken.toError()}" + Compiler.guide("all"));
			}
			if (!param.isUp) ++own;
			if (param.isUp && !param.getTypeDefine()!.isAspect())
				throw new Compiler.Error($"`up` binds an aspect of the nearest node above, so `{param.nameToken.toText()}` is an aspect: {param.nameToken.toError()}" + Compiler.guide("all"));
			if (param.isUp && param.getTypeName()!.hasDecorations())
				throw new Compiler.Error($"An `up` parameter is written as the aspect alone, or with `?` to also visit the nodes that have nothing above them: {param.nameToken.toError()}" + Compiler.guide("all"));
			if (!param.isUp && param.getTypeDefine()!.isAspect() && param.getTypeName()!.hasDecorations())
				throw new Compiler.Error($"An aspect parameter of an `all` loop is written as the aspect alone: {param.nameToken.toError()}" + Compiler.guide("all"));
			if (param.getTypeDefine()!.keyToken.kind == Token.Kind.EntityKeyword && this.owner != null)
			{
				throw new Compiler.Error($"`{param.nameToken.toText()}` is the entity already, so the loop needs no owner `{this.owner.nameToken.toText()}`: {param.nameToken.toError()}" + Compiler.guide("all"));
			}
			if (param.getTypeDefine()!.keyToken.kind == Token.Kind.EntityKeyword && this.parameters.Length != 1)
			{
				throw new Compiler.Error($"An entity must be the only parameter of an `all` loop: {param.nameToken.toError()}" + Compiler.guide("all"));
			}
		}

		foreach (var param in this.upTraits) param.resolveStructure(ownModule, ownScope, null);
		this.resolveModes(ownModule, ownScope);
		if (this.hasUp() && own == 0)
			throw new Compiler.Error($"An `up` parameter is found from the node the loop visits, so the loop also names an aspect of that node, as in `all place Place, up parent Place`: {this.keyToken.toError()}" + Compiler.guide("all"));

		// NOTE: Do NOT resolve definition here as it gets resolved AFTER the injection process!
		//this.definition.resolveStructure(ownModule, ownScope);
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		foreach (var param in this.parameters)
		{
			param.resolveStatements(ownModule, ownScope, null, caller);
		}
		this.owner?.resolveStatements(ownModule, ownScope, null, caller);
		foreach (var param in this.upTraits) param.resolveStatements(ownModule, ownScope, null, caller);
		this.by?.resolveStatements(ownModule, ownScope, null, caller);
		if (this.isBy) ThreadAnalysis.validateBy(this);

		this.definition.resolveStatements(ownModule, ownScope);
	}
}

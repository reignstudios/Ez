namespace Ez;

using System.Collections.Generic;

// What an `all` loop may do to the storage it is walking.
//
// Removing an entity moves the last row of its type into the freed slot. A loop that frees the entity it binds
// (`free owner`) copes with that by itself: it looks at the slot again. Any other free of an entity the loop may
// visit can move the row the body is working on, so it must not land while the loop runs: the loop has to be
// inside a `free { }` scope, which holds every free back until it ends.
//
// An `object` or a `piece` that holds aspects has rows too, and loses them when it is dropped: with the local
// or the field that owns it, or with the entity or object it is a part of. A drop is held back by a `free { }`
// scope like a `free`, so it is recorded as one. Where a value is dropped is decided by type, not by flow:
// an owning local counts as dropped where it is declared, and an owning target of `=` as dropped there.
//
// Two facts per function, solved over the calls:
//   kills:  entity types it may remove before it returns, whatever the caller does (a free inside its own scope).
//   defers: entity types it frees outside a scope of its own. They land in the caller's scope, or at once.
internal static partial class AllLoopAnalysis
{
	private sealed class Use
	{
		public FuncDefine callee = null!;
		public Token token;
		public bool scoped; // Inside a `free { }` of the function.
		public bool innerScoped; // Per loop: inside a `free { }` that is itself inside the loop.
		public HashSet<TypeDefine> itemHosts = none; // What the type arguments of the receiver own: `shelf.list.clear()`.
	}

	private sealed class Freed
	{
		public HashSet<TypeDefine> types = null!;
		public Token token;
		public bool innerScoped;
		public bool isOwn; // `free` of the entity the loop binds, written in the loop itself.
		public bool isDrop; // Not a `free`: an owner of an `object` or `piece` with rows goes or is assigned.
		public bool isMode; // Not a `free`: the mode of a host is changed, which moves its row to another range.
	}

	private sealed class Loop
	{
		public AllAction all = null!;
		public FuncDefine function = null!;
		public bool scoped; // The function has a `free { }` around the loop.
		public int depth; // The number of scopes around the loop.
		public readonly List<Freed> frees = new();
		public readonly List<Use> calls = new();
	}

	private sealed class Facts
	{
		public readonly HashSet<TypeDefine> kills = new();
		public readonly HashSet<TypeDefine> defers = new();
		public readonly HashSet<TypeDefine> creates = new(); // Entity types it may construct.

		// Host types it may change the mode of. The row moves at once with no `free { }` open, and when the outermost
		// one ends otherwise, so a scope inside a function never makes this a removal "before it returns".
		public readonly HashSet<TypeDefine> moves = new();
		public readonly List<Use> calls = new();
		public readonly List<Loop> loops = new();

		// A function of a generic type that may destroy a value of a type parameter, as `List<Item>.clear()` does.
		// The syntax of a generic type is analyzed once, so what that removes is known at each call only.
		public bool dropsItems;

		// Set when the function must be called inside a `free { }`: it holds a loop that needs one, or calls
		// such a function outside one.
		public bool needsScope;
		public Token needToken; // The loop, or the call.
		public FuncDefine? needCallee;
		public Loop? needLoop;
		public Token needFree; // The free that the loop must hold back.
		public bool needIsMode; // It is a change of mode, not a free.

		// The need comes from a module that is always entered inside a `free { }` (`Free = true`): this function of
		// it was called from outside the module with no scope open.
		public FuncDefine? needEntry;
		public Token needEntryCall;
	}

	// `Free = true` in `[Ez]` of the `.ini` of a module: the module, and the modules in it that do not say `false`,
	// are always entered inside a `free { }`. So inside it a `free`, a drop and a change of mode move no row until
	// the caller's scope ends, and a function of it that counts on that must be called inside a scope.
	private static readonly Dictionary<Module, bool> impliedFree = new();

	internal static bool isAlwaysInFree(Module? module)
	{
		if (module == null) return false;
		if (impliedFree.TryGetValue(module, out var known)) return known;
		var answer = false;
		var isSet = false;
		for (var current = module; current != null && !isSet; current = current.ownModule)
		{
			if (current.configFiles == null) continue;
			foreach (var config in current.configFiles)
			{
				var value = config.getValue("Ez", "Free");
				if (value == null) continue;
				value = value.Trim();
				if (value == "true") answer = true;
				else if (value == "false") answer = false;
				else throw new Compiler.Error($"`Free = {value}` in `[Ez]` of '{config.where}': the value is `true` or `false`." + Compiler.guide("freeScope"));
				isSet = true;
				break;
			}
		}
		impliedFree.Add(module, answer);
		return answer;
	}

	// A function that runs with the scope of its module's callers around it. Nothing calls a `fini` or the entry
	// point, so nothing can give them one.
	private static bool runsInImpliedFree(FuncDefine function)
	{
		return !isRoot(function) && isAlwaysInFree(function.ownModule);
	}

	// Whether a function of such a module counts on the scope: it removes a row or changes a mode outside a scope of
	// its own, itself or through what it calls.
	private static bool countsOnImpliedFree(FuncDefine function, Facts facts)
	{
		return runsInImpliedFree(function) && (facts.defers.Count != 0 || facts.moves.Count != 0);
	}

	private static readonly Dictionary<FuncDefine, Facts> functions = new();
	private static readonly Dictionary<FuncDefine, List<FuncDefine>> implementations = new(); // Trait function to what implements it.
	private static readonly List<AllAction> pendingBodies = new();
	private static readonly HashSet<TypeDefine> none = new();

	private static bool isTypeParameter(TypeName? typeName)
	{
		return typeName != null && !typeName.hasPointerMarks() && typeName.getTypeDefine() is GenericDefine { valueType: null };
	}

	// What a function does to the storage of entities, in words, or null. Code on another thread may do none of it.
	internal static string? entityUse(FuncDefine function)
	{
		if (!functions.TryGetValue(function, out var facts)) return null;
		if (facts.loops.Count != 0) return "has an `all` loop";
		if (facts.creates.Count != 0) return "creates an entity";
		if (facts.kills.Count != 0 || facts.defers.Count != 0) return "frees an entity, or an owner of aspects";
		if (facts.moves.Count != 0) return "changes the mode of a host";
		return null;
	}

	private static HashSet<TypeDefine> createdBy(FuncDefine function)
	{
		if (functions.TryGetValue(function, out var facts)) return facts.creates;
		return none;
	}

	internal static void resolve(IEnumerable<FuncDefine> all)
	{
		functions.Clear();
		implementations.Clear();
		pendingBodies.Clear();
		impliedFree.Clear();
		foreach (var impl in TraitImpl.all)
		{
			foreach (var pair in impl.functions)
			{
				if (!implementations.TryGetValue(pair.Key, out var targets))
				{
					targets = new List<FuncDefine>();
					implementations.Add(pair.Key, targets);
				}
				targets.Add(pair.Value);
			}
		}

		foreach (var function in all)
		{
			if (function.definition is not CodeScope scope) continue;
			var facts = new Facts();
			functions.Add(function, facts);
			walkScope(scope, function, facts, 0, new List<Loop>());
		}

		// A constructor of an entity type creates one.
		foreach (var entry in functions)
		{
			var function = entry.Key;
			if (function.keyToken.kind != Token.Kind.InitKeyword || function.ownDefine is not TypeDefine owner) continue;
			var built = owner.getTypeDefine() ?? owner;
			if (built.isStorageHost() && !built.isTrait()) entry.Value.creates.Add(built);
		}

		solveItems();
		solve();

		foreach (var entry in functions)
		{
			foreach (var loop in entry.Value.loops)
			{
				checkLoop(loop, entry.Value);

				// The loop looks up its storage again after each pass when the body may have moved it.
				foreach (var use in loop.calls)
				{
					foreach (var target in targetsOf(use.callee))
					{
						if (firstVisited(loop.all, createdBy(target)) != null) loop.all.mayGrow = true;
					}
				}
			}
		}

		foreach (var pending in pendingBodies)
		{
			if (pending.body != null) checkBody(pending);
		}

		propagateNeeds();
		checkBorrows();
	}

	// --- Collecting

	private static void walkScope(CodeScope scope, FuncDefine function, Facts facts, int depth, List<Loop> loops)
	{
		foreach (var node in scope.nodes) walk(node, function, facts, depth, loops);
	}

	private static void walk(Node? node, FuncDefine function, Facts facts, int depth, List<Loop> loops)
	{
		switch (node)
		{
			case null:
				return;

			case AllAction all:
				var loop = new Loop();
				loop.all = all;
				loop.function = function;
				loop.scoped = depth > 0;
				loop.depth = depth;
				facts.loops.Add(loop);
				loops.Add(loop);
				walkScope(all.definition, function, facts, depth, loops);
				loops.RemoveAt(loops.Count - 1);
				pendingBodies.Add(all);
				return;

			case FreeScope freeScope:
				walkScope(freeScope.definition, function, facts, depth + 1, loops);
				return;

			case FreeAction free:
				walk(free.node, function, facts, depth, loops);
				recordFree(free, function, facts, depth, loops);
				return;

			case VarDefine { } local when !local.isMember() && !local.isRef() && !local.isAllBinding && !local.isCompilerGenerated:
				foreach (var child in childrenOf(node)) walk(child, function, facts, depth, loops);
				recordDrop(ownedHosts(local.getTypeName()), local.nameToken, facts, depth, loops);
				if (isTypeParameter(local.getTypeName())) facts.dropsItems = true;
				return;

			case BinaryOperator { token.kind: Token.Kind.EqualOperator, modeHost: not null } change:
				foreach (var child in childrenOf(node)) walk(child, function, facts, depth, loops);
				facts.moves.Add(change.modeHost);
				foreach (var around in loops)
				{
					var moved = new Freed();
					moved.types = new HashSet<TypeDefine> { change.modeHost };
					moved.token = change.token;
					moved.isMode = true;
					around.frees.Add(moved);
				}
				return;

			case BinaryOperator { token.kind: Token.Kind.EqualOperator } assign when assign.token.line >= 0 && dropsTarget(assign.nodeA, function):
				foreach (var child in childrenOf(node)) walk(child, function, facts, depth, loops);
				recordDrop(ownedHosts(assign.nodeA.getTypeName()), assign.token, facts, depth, loops);
				if (isTypeParameter(assign.nodeA.getTypeName())) facts.dropsItems = true;
				return;

			case BranchAction branch:
				walk(branch.condition, function, facts, depth, loops);
				walkScope(branch.definition, function, facts, depth, loops);
				return;
			case MatchAction match:
				walk(match.value, function, facts, depth, loops);
				foreach (var matchCase in match.cases) walkScope(matchCase.definition, function, facts, depth, loops);
				return;
			case ForAction forLoop:
				walk(forLoop.condition, function, facts, depth, loops);
				walkScope(forLoop.definition, function, facts, depth, loops);
				return;

			case FailHandler failHandler:
				walk(failHandler.node, function, facts, depth, loops);
				walk(failHandler.handler, function, facts, depth, loops);
				if (failHandler.block != null) walkScope(failHandler.block, function, facts, depth, loops);
				return;
			case FaultHandler faultHandler:
				walk(faultHandler.node, function, facts, depth, loops);
				walk(faultHandler.handler, function, facts, depth, loops);
				if (faultHandler.block != null) walkScope(faultHandler.block, function, facts, depth, loops);
				return;
		}

		foreach (var child in childrenOf(node)) walk(child, function, facts, depth, loops);

		if (node is Call call) recordCall(call.funcDefine, call.openToken, facts, depth, loops, itemHostsOf(call));
		else if (node is DotOperator { implicitInitializer: not null } dot) recordCall(dot.implicitInitializer.funcDefine, dot.implicitInitializer.openToken, facts, depth, loops);
		else if (node is Name { implicitInitializer: not null } name) recordCall(name.implicitInitializer.funcDefine, name.implicitInitializer.openToken, facts, depth, loops);
	}

	// The parts of an expression or a simple statement.
	private static List<Node> childrenOf(Node node)
	{
		var children = new List<Node>();
		switch (node)
		{
			case VarDefine variable:
				if (variable.assignment != null) children.Add(variable.assignment.node);
				break;
			case ReturnAction ret:
				if (ret.result != null) children.Add(ret.result);
				break;
			case FaultAction fault:
				if (fault.value != null) children.Add(fault.value);
				break;
			case FreeAction free:
				children.Add(free.node);
				break;
			case TakeAction take:
				children.Add(take.node);
				break;
			case CopyAction copy:
				children.Add(copy.node);
				break;
			case Parentheses paren:
				children.Add(paren.node);
				break;
			case Bracket { indexCall: not null } indexed:
				children.Add(indexed.indexCall);
				break;
			case Bracket bracket:
				children.Add(bracket.node);
				if (bracket.arguments != null)
				{
					foreach (var argument in bracket.arguments) children.Add(argument);
				}
				break;
			case UnaryOperator unary:
				children.Add(unary.node);
				break;
			case BinaryOperator binary:
				children.Add(binary.nodeA);
				children.Add(binary.nodeB);
				break;
			case DotOperator dot:
				children.Add(dot.nodeA);
				children.Add(dot.nodeB);
				break;
			case FailHandler failHandler:
				children.Add(failHandler.node);
				if (failHandler.handler != null) children.Add(failHandler.handler);
				break;
			case FaultHandler faultHandler:
				children.Add(faultHandler.node);
				if (faultHandler.handler != null) children.Add(faultHandler.handler);
				break;
		}
		return children;
	}

	// What the items of the collection a function is called on own.
	private static HashSet<TypeDefine> itemHostsOf(Call call)
	{
		if (call.node is not DotOperator dot) return none;
		var receiver = dot.nodeA.getTypeName();
		if (receiver == null || receiver.genericArgs == null) return none;
		var into = new HashSet<TypeDefine>();
		foreach (var generic in receiver.genericArgs) addOwned(generic.typeName, into, new HashSet<TypeDefine>(), 0);
		if (into.Count == 0) return none;
		return into;
	}

	private static void recordCall(FuncDefine? callee, Token token, Facts facts, int depth, List<Loop> loops, HashSet<TypeDefine>? itemHosts = null)
	{
		if (callee == null) return;
		var use = new Use();
		use.callee = callee;
		use.token = token;
		use.scoped = depth > 0;
		if (itemHosts != null) use.itemHosts = itemHosts;
		facts.calls.Add(use);

		foreach (var loop in loops)
		{
			var inLoop = new Use();
			inLoop.callee = callee;
			inLoop.token = token;
			inLoop.innerScoped = depth > loop.depth;
			if (itemHosts != null) inLoop.itemHosts = itemHosts;
			loop.calls.Add(inLoop);
		}
	}

	private static bool mayDropItems(Use use)
	{
		foreach (var target in targetsOf(use.callee))
		{
			if (functions.TryGetValue(target, out var called) && called.dropsItems) return true;
		}
		return false;
	}

	// Which functions of generic types may destroy an item, over their calls, and then what each call of one removes.
	private static void solveItems()
	{
		bool changed;
		do
		{
			changed = false;
			foreach (var entry in functions)
			{
				var facts = entry.Value;
				if (facts.dropsItems || entry.Key.ownDefine is not TypeDefine owner || !owner.isGeneric()) continue;
				foreach (var use in facts.calls)
				{
					if (use.callee.ownDefine != entry.Key.ownDefine || !mayDropItems(use)) continue;
					facts.dropsItems = true;
					changed = true;
					break;
				}
			}
		} while (changed);

		foreach (var entry in functions)
		{
			var facts = entry.Value;
			foreach (var use in facts.calls)
			{
				if (use.itemHosts.Count == 0 || !mayDropItems(use)) continue;
				if (use.scoped) facts.kills.UnionWith(use.itemHosts);
				else facts.defers.UnionWith(use.itemHosts);
			}
			foreach (var loop in facts.loops)
			{
				foreach (var use in loop.calls)
				{
					if (use.itemHosts.Count == 0 || !mayDropItems(use)) continue;
					var freed = new Freed();
					freed.types = use.itemHosts;
					freed.token = use.token;
					freed.innerScoped = use.innerScoped;
					freed.isDrop = true;
					loop.frees.Add(freed);
				}
			}
		}
	}

	// True when `target = value` drops what the target owned before.
	private static bool dropsTarget(Node target, FuncDefine function)
	{
		target = TakeAction.unwrapParentheses(target);
		if (target is Name { define: DataDefine named }) return !named.isRef();
		if (target is DotOperator dot)
		{
			if (dot.nodeB is Name { define: DataDefine field } && field.isRef()) return false;

			// In an `init`, a field of the instance being built holds nothing yet.
			Node root = dot;
			while (root is DotOperator inner) root = inner.nodeA;
			if (function.keyToken.kind == Token.Kind.InitKeyword && (root is NodeHost || root is Name { token.kind: Token.Kind.MeKeyword })) return false;
			return true;
		}
		return false; // An item of a raw array is not destroyed by `=`; a collection frees it first.
	}

	private static void recordDrop(HashSet<TypeDefine> types, Token token, Facts facts, int depth, List<Loop> loops)
	{
		if (types.Count == 0) return;
		if (depth > 0) facts.kills.UnionWith(types);
		else facts.defers.UnionWith(types);

		foreach (var loop in loops)
		{
			var freed = new Freed();
			freed.types = types;
			freed.token = token;
			freed.innerScoped = depth > loop.depth;
			freed.isDrop = true;
			loop.frees.Add(freed);
		}
	}

	// The types with rows that go when a value of this type goes: an `object` or `piece` that holds aspects,
	// and those it owns in turn, through its fields and its type arguments (`List<Crate>`).
	private static HashSet<TypeDefine> ownedHosts(TypeName? typeName)
	{
		var into = new HashSet<TypeDefine>();
		addOwned(typeName, into, new HashSet<TypeDefine>(), 0);
		return into;
	}

	private static void addOwned(TypeName? typeName, HashSet<TypeDefine> into, HashSet<TypeDefine> seen, int depth)
	{
		if (typeName == null || depth > 16 || typeName.isWeak()) return;
		if (typeName.genericArgs != null)
		{
			foreach (var generic in typeName.genericArgs) addOwned(generic.typeName, into, seen, depth + 1);
		}
		if (typeName.hasPointerMarks()) return;
		var define = typeName.getTypeDefine();
		define = define?.getTypeDefine() ?? define;
		if (define != null) addOwnedType(define, into, seen, depth);
	}

	private static void addOwnedType(TypeDefine type, HashSet<TypeDefine> into, HashSet<TypeDefine> seen, int depth)
	{
		if (type is GenericDefine || type.isEntity() || type.isAspect()) return; // An entity is never owned.
		if (type.isTrait())
		{
			// An owned trait binding may hold any object that implements it.
			foreach (var host in Compiler.entityDefines)
			{
				if (!host.isEntity() && host.findTraitImpl(type) != null) addOwnedType(host, into, seen, depth + 1);
			}
			return;
		}
		if (!seen.Add(type)) return;
		if (type.isAspectHost()) into.Add(type);
		addOwnedFields(type, into, seen, depth);
	}

	private static void addOwnedFields(TypeDefine type, HashSet<TypeDefine> into, HashSet<TypeDefine> seen, int depth)
	{
		TypeDefine? current = type;
		while (current != null)
		{
			if (current.definition is CodeScope { varDefines: not null } code)
			{
				foreach (var field in code.varDefines)
				{
					if (!field.isMember() || field.isRef()) continue;
					addOwned(field.getTypeName(), into, seen, depth + 1);
				}
			}
			current = current.getBaseDefine();
		}
	}

	private static void recordFree(FreeAction free, FuncDefine function, Facts facts, int depth, List<Loop> loops)
	{
		var types = freedTypes(free.node);
		if (types.Count == 0)
		{
			// A `free` of a value that is not an entity, as a collection does to its items.
			// An `init` that fails gives back the instance it was building, which no loop has seen.
			if (function.keyToken.kind == Token.Kind.InitKeyword && TakeAction.unwrapParentheses(free.node) is Name { token.kind: Token.Kind.MeKeyword }) return;
			if (isTypeParameter(free.node.getTypeName())) facts.dropsItems = true;
			recordDrop(ownedHosts(free.node.getTypeName()), free.keyToken, facts, depth, loops);
			return;
		}

		// What the entity owns goes with it.
		var withOwned = new HashSet<TypeDefine>(types);
		foreach (var type in types) addOwnedFields(type, withOwned, new HashSet<TypeDefine>(), 0);
		types = withOwned;

		if (depth > 0) facts.kills.UnionWith(types);
		else facts.defers.UnionWith(types);

		// Destroying an entity runs its `fini`, which may free others.
		foreach (var type in types)
		{
			var fini = findFini(type);
			if (fini != null) recordCall(fini, free.keyToken, facts, depth, loops);
		}

		var target = TakeAction.unwrapParentheses(free.node) as Name;
		foreach (var loop in loops)
		{
			var freed = new Freed();
			freed.types = types;
			freed.token = free.keyToken;
			freed.innerScoped = depth > loop.depth;
			freed.isOwn = !freed.innerScoped && target != null && loop.all.entityBinding != null && target.define == loop.all.entityBinding;
			loop.frees.Add(freed);
		}
	}

	private static FuncDefine? findFini(TypeDefine type)
	{
		if (type.definition is not CodeScope { funcDefines: not null } scope) return null;
		foreach (var function in scope.funcDefines)
		{
			if (function.keyToken.kind == Token.Kind.FiniKeyword) return function;
		}
		return null;
	}

	// The entity types a `free` of this expression may remove.
	internal static HashSet<TypeDefine> freedTypes(Node node)
	{
		var types = new HashSet<TypeDefine>();
		var define = node.getTypeName()?.getTypeDefine();
		define = define?.getTypeDefine() ?? define;
		if (define == null || define is GenericDefine) return types;

		if (define.isTrait())
		{
			if (define != Compiler.ezTrait_Entity && (define.traitCategory == null || !define.traitCategory.isEntity())) return types;
			foreach (var entity in Compiler.entityDefines)
			{
				if (entity.findTraitImpl(define) != null) types.Add(entity);
			}
			return types;
		}

		if (define.isEntity()) types.Add(define);
		return types;
	}

	// --- Solving

	// The functions a call of this trait function may run, or null when it is not a trait function with implementations.
	internal static List<FuncDefine>? implementationsOf(FuncDefine callee)
	{
		if (implementations.TryGetValue(callee, out var targets) && targets.Count != 0) return targets;
		return null;
	}

	private static IEnumerable<FuncDefine> targetsOf(FuncDefine callee)
	{
		if (implementations.TryGetValue(callee, out var targets)) return targets;
		return new[] { callee };
	}

	private static void solve()
	{
		bool changed;
		do
		{
			changed = false;
			foreach (var entry in functions)
			{
				var facts = entry.Value;
				foreach (var use in facts.calls)
				{
					foreach (var target in targetsOf(use.callee))
					{
						if (!functions.TryGetValue(target, out var called)) continue;
						if (addAll(facts.kills, called.kills)) changed = true;
						if (addAll(facts.creates, called.creates)) changed = true;
						if (addAll(facts.moves, called.moves)) changed = true;
						if (use.scoped)
						{
							if (addAll(facts.kills, called.defers)) changed = true;
						}
						else if (addAll(facts.defers, called.defers)) changed = true;
					}
				}
			}
		} while (changed);
	}

	private static bool addAll(HashSet<TypeDefine> into, HashSet<TypeDefine> from)
	{
		var before = into.Count;
		into.UnionWith(from);
		return into.Count != before;
	}

	private static TypeDefine? firstVisited(AllAction all, HashSet<TypeDefine> types)
	{
		foreach (var type in types)
		{
			if (all.mayVisit(type)) return type;
		}
		return null;
	}

	// --- Checking a loop

	private static void checkLoop(Loop loop, Facts facts)
	{
		var all = loop.all;

		// A free that lands while the loop runs, whatever is around the loop.
		foreach (var freed in loop.frees)
		{
			if (!freed.innerScoped) continue;
			var type = firstVisited(all, freed.types);
			if (type != null && freed.isDrop) throw landsInside(all, type, freed.token, "this owner of one is dropped or assigned in a `free { }` scope inside the loop, so its rows are removed when that scope ends, while the loop is still running");
			if (type != null) throw landsInside(all, type, freed.token, "this `free` is in a `free { }` scope inside the loop, so the entity is removed when that scope ends, while the loop is still running");
		}
		foreach (var use in loop.calls)
		{
			foreach (var target in targetsOf(use.callee))
			{
				if (!functions.TryGetValue(target, out var called)) continue;
				var type = firstVisited(all, called.kills);
				if (type == null && use.innerScoped) type = firstVisited(all, called.defers);
				if (type != null) throw landsInside(all, type, use.token, $"this call to `{functionName(target)}` removes one before it returns, at the end of a `free {{ }}` scope inside it");
			}
		}

		if (loop.scoped) return;

		// A free that a scope around the loop would hold back.
		foreach (var freed in loop.frees)
		{
			if (freed.innerScoped || freed.isOwn) continue;
			var type = firstVisited(all, freed.types);
			if (type == null) continue;
			need(facts, loop, all.keyToken, null, freed.token);
			facts.needIsMode = freed.isMode;
			return;
		}
		foreach (var use in loop.calls)
		{
			if (use.innerScoped) continue;
			foreach (var target in targetsOf(use.callee))
			{
				if (!functions.TryGetValue(target, out var called)) continue;
				var defers = firstVisited(all, called.defers) != null;
				if (!defers && firstVisited(all, called.moves) == null) continue;
				need(facts, loop, all.keyToken, null, use.token);
				facts.needIsMode = !defers;
				return;
			}
		}
	}

	private static string functionName(FuncDefine function)
	{
		if (function.keyToken.kind == Token.Kind.FiniKeyword) return "fini";
		if (function.nameToken.kind != Token.Kind.LowerCaseWord) return function.keyToken.toText();
		return function.nameToken.toText();
	}

	private static Compiler.Error landsInside(AllAction all, TypeDefine type, Token where, string why)
	{
		return new Compiler.Error(
			$"This `all` loop may visit a `{type.nameToken.toText()}`, and {why}. Removing an entity moves another one into its slot, " +
			$"under the loop. Put the `free {{ }}` scope around the loop instead, so that nothing is removed until the loop has ended: {where.toError()}");
	}

	private static void need(Facts facts, Loop? loop, Token token, FuncDefine? callee, Token free)
	{
		if (facts.needsScope) return;
		facts.needsScope = true;
		facts.needLoop = loop;
		facts.needToken = token;
		facts.needCallee = callee;
		facts.needFree = free;
	}

	// A function that needs a scope passes the need to each caller that calls it outside one. A need that reaches
	// a function nothing calls (the entry point, a `fini`) is an error.
	private static void propagateNeeds()
	{
		bool changed;
		do
		{
			changed = false;
			foreach (var entry in functions)
			{
				var facts = entry.Value;
				if (facts.needsScope) continue;
				var isInside = runsInImpliedFree(entry.Key);
				foreach (var use in facts.calls)
				{
					if (use.scoped) continue;
					foreach (var target in targetsOf(use.callee))
					{
						if (!functions.TryGetValue(target, out var called)) continue;
						if (called.needsScope)
						{
							need(facts, null, use.token, target, called.needFree);
							facts.needIsMode = called.needIsMode;
							facts.needEntry = called.needEntry;
							facts.needEntryCall = called.needEntryCall;
						}
						else if (!isInside && countsOnImpliedFree(target, called))
						{
							// Entering a module that is always inside a `free { }`, with none open here.
							need(facts, null, use.token, target, use.token);
							facts.needEntry = target;
							facts.needEntryCall = use.token;
						}
						else continue;
						changed = true;
						break;
					}
					if (facts.needsScope) break;
				}
			}
		} while (changed);

		foreach (var entry in functions)
		{
			var function = entry.Key;
			var facts = entry.Value;
			if (!facts.needsScope || !isRoot(function)) continue;

			if (facts.needEntry != null)
			{
				var entered = facts.needEntry;
				var moduleName = entered.ownModule == null ? "" : entered.ownModule.textPath();
				throw new Compiler.Error(
					$"`{functionName(entered)}` is called with no `free {{ }}` scope open, and its module `{moduleName}` is always entered inside one (`Free = true` in `[Ez]` of its configuration). " +
					$"The function frees an entity, drops a host of rows or changes a mode, and counts on the scope to hold that back. " +
					$"Write `free {{ }}` around the call, or around a call that leads to it from {rootName(function)}: {facts.needEntryCall.toError()}" + Compiler.guide("freeScope"));
			}

			// Follow the calls down to the loop.
			var path = "";
			var current = facts;
			var steps = 0;
			while (current.needLoop == null && current.needCallee != null && steps < 32)
			{
				path += $" calls `{functionName(current.needCallee)}` ({current.needToken.toError()}), which";
				current = functions[current.needCallee];
				steps++;
			}

			var loopToken = current.needToken;
			if (facts.needIsMode)
			{
				var who = facts.needLoop != null ? "This `all` loop" : $"`{functionName(function)}`{path} holds an `all` loop that";
				throw new Compiler.Error(
					$"{who} changes the mode of a host it may be visiting ({facts.needFree.toError()}). The row of the host moves to the range of its new mode, " +
					$"which would move rows under the loop. Write the loop inside a `free {{ }}` scope: the rows then move when the outermost scope ends: {loopToken.toError()}" + Compiler.guide("mode"));
			}
			if (facts.needLoop != null)
			{
				throw new Compiler.Error(
					$"This `all` loop frees an entity it may be visiting, or drops an `object` or `piece` whose aspects it may be visiting ({facts.needFree.toError()}), other than by `free` of the entity it binds. " +
					$"Removing one moves another into its slot, under the loop. Write the loop inside a `free {{ }}` scope, " +
					$"so that nothing is removed until the scope ends: {loopToken.toError()}");
			}
			throw new Compiler.Error(
				$"`{functionName(function)}`{path} holds an `all` loop that frees an entity it may be visiting, or drops an `object` or `piece` whose aspects it may be visiting ({facts.needFree.toError()}). " +
				$"Removing an entity moves another one into its slot, under the loop, so the loop must run inside a `free {{ }}` scope " +
				$"and nothing on this path is in one. Write `free {{ }}` around the loop or around one of these calls: {loopToken.toError()}");
		}
	}

	private static string rootName(FuncDefine function)
	{
		if (function.keyToken.kind == Token.Kind.FiniKeyword) return "a `fini`";
		return "the entry point";
	}

	// A function the program runs by itself: nothing in the source calls it, so no caller can supply the scope.
	private static bool isRoot(FuncDefine function)
	{
		if (function.keyToken.kind == Token.Kind.FiniKeyword) return true;
		return function.keyToken.kind == Token.Kind.InitKeyword && function.ownDefine is Module;
	}

	// --- A loop variable after `free` of the loop's entity, or after an entity was created

	// What may have happened on the way to a statement.
	private struct Path
	{
		public Token? freed; // The `free` of the entity the loop binds.
		public Token? grown; // A call that may create an entity the loop may visit, which can move its storage.
		public string? grownType;

		public bool isClean() { return this.freed == null && this.grown == null; }

		// Adds what `other` has and this has not. True when something was added.
		public bool add(Path other)
		{
			var changed = false;
			if (this.freed == null && other.freed != null) { this.freed = other.freed; changed = true; }
			if (this.grown == null && other.grown != null) { this.grown = other.grown; this.grownType = other.grownType; changed = true; }
			return changed;
		}
	}

	// After `free owner` the row may hold another entity, so nothing the loop binds may be used on that path.
	// After an entity the loop may visit is created, its storage may have moved, so an aspect the loop binds may
	// not be used on that path. The entity itself stays where it is.
	private static void checkBody(AllAction all)
	{
		var nodes = new List<Node>();
		foreach (var node in all.body!.nodes)
		{
			if (node is AllAdvance) continue;
			if (node is VarDefine { isAllBinding: true } binding && all.bindings.Contains(binding)) continue;
			nodes.Add(node);
		}
		var path = new Path();
		var broke = new Path();
		flow(all, nodes, ref path, ref broke, out _);
	}

	private static bool freesOwn(AllAction all, Node node)
	{
		if (node is not FreeAction free || all.entityBinding == null) return false;
		return TakeAction.unwrapParentheses(free.node) is Name name && name.define == all.entityBinding;
	}

	// `path` is what may have happened on the way here. `ends` is set when no path leaves the list.
	// `broke` collects the state at each `break`, which is what the code after the innermost loop sees.
	private static void flow(AllAction all, IEnumerable<Node> nodes, ref Path path, ref Path broke, out bool ends)
	{
		ends = false;
		var chainEntry = path; // The state before the `if` of an `if` / `else` chain.
		foreach (var node in nodes)
		{
			if (freesOwn(all, node))
			{
				var free = (FreeAction)node;
				if (path.freed != null)
				{
					var entity = all.entityBinding!.nameToken.toText();
					if (path.freed.Value.Equals(free.keyToken))
						throw new Compiler.Error($"This `free {entity}` is inside a loop, so it may run again for the same entity. Leave that loop after it, with `break`: {free.keyToken.toError()}" + Compiler.guide("freeScope"));
					throw new Compiler.Error($"`{entity}` may be freed already ({path.freed.Value.toError()}): {free.keyToken.toError()}" + Compiler.guide("all"));
				}
				path.freed = free.keyToken;
				continue;
			}

			switch (node)
			{
				case ElseAction elseBranch:
				{
					var inner = chainEntry;
					visit(all, elseBranch.condition, ref inner);
					flow(all, elseBranch.definition.nodes, ref inner, ref broke, out var innerEnds);
					if (!innerEnds) path.add(inner);
					continue;
				}
				case FreeScope scope:
				{
					flow(all, scope.definition.nodes, ref path, ref broke, out var innerEnds);
					if (innerEnds) { ends = true; return; }
					chainEntry = path;
					continue;
				}
				case BranchAction branch:
				{
					chainEntry = path;
					var inner = path;
					visit(all, branch.condition, ref inner);
					chainEntry = inner; // The condition of the `if` runs before every branch of the chain.
					path.add(inner);
					flow(all, branch.definition.nodes, ref inner, ref broke, out var innerEnds);
					if (!innerEnds) path.add(inner);
					continue;
				}
				case MatchAction match:
				{
					visit(all, match.value, ref path);
					var entry = path;
					var allEnd = match.elseCase() != null;
					foreach (var matchCase in match.cases)
					{
						var inner = entry;
						flow(all, matchCase.definition.nodes, ref inner, ref broke, out var innerEnds);
						if (!innerEnds) { path.add(inner); allEnd = false; }
					}
					if (allEnd) { ends = true; return; }
					chainEntry = path;
					continue;
				}
				case ForAction loop:
				{
					flowLoop(all, loop.condition, loop.definition.nodes, ref path);
					chainEntry = path;
					continue;
				}
				case AllAction nested:
				{
					// The written statements are in the innermost of the loops the nested `all` was rewritten into.
					flowLoop(all, null, nested.body != null ? nested.body.nodes : nested.definition.nodes, ref path);
					chainEntry = path;
					continue;
				}
			}

			visit(all, node, ref path);
			chainEntry = path;
			if (node is BreakAction { isContinue: true })
			{
				// The next pass of the innermost loop starts with what happened on the way here.
				if (continued.Count != 0) continued[continued.Count - 1] = joined(continued[continued.Count - 1], path);
			}
			else if (node is BreakAction) broke.add(path);
			if (node is ReturnAction or BreakAction or FailAction or FaultAction or FatalAction)
			{
				ends = true;
				return;
			}
		}
	}

	// A loop inside the body: what happens in one pass reaches the top of the next.
	// What each enclosing loop inside the `all` body has seen at its `continue` statements, innermost last.
	private static readonly List<Path> continued = new();

	private static Path joined(Path a, Path b)
	{
		a.add(b);
		return a;
	}

	private static void flowLoop(AllAction all, Node? condition, IEnumerable<Node> nodes, ref Path path)
	{
		var entry = path;
		for (var round = 0; round < 3; ++round)
		{
			var inner = entry;
			var innerBroke = new Path();
			visit(all, condition, ref inner);
			continued.Add(new Path());
			flow(all, nodes, ref inner, ref innerBroke, out var innerEnds);
			var again = continued[continued.Count - 1];
			continued.RemoveAt(continued.Count - 1);
			path.add(innerBroke);
			var back = entry;
			var changed = !innerEnds && back.add(inner);
			if (!innerEnds) path.add(inner);
			// A `continue` goes around as the end of the body does.
			if (back.add(again)) changed = true;
			path.add(again);
			if (!changed) break;
			entry = back;
		}
	}

	// A statement or expression: what it uses must still be usable, and then what it does is added to the path.
	private static void visit(AllAction all, Node? node, ref Path path)
	{
		if (node == null) return;
		if (!path.isClean()) requireUsable(all, node, path);
		if (path.grown == null) findGrowth(all, node, ref path);
	}

	private static void findGrowth(AllAction all, Node node, ref Path path)
	{
		FuncDefine? callee = null;
		Token token = default;
		if (node is Call call) { callee = call.funcDefine; token = call.openToken; }
		else if (node is DotOperator { implicitInitializer: not null } dot) { callee = dot.implicitInitializer.funcDefine; token = dot.implicitInitializer.openToken; }
		else if (node is Name { implicitInitializer: not null } name) { callee = name.implicitInitializer.funcDefine; token = name.implicitInitializer.openToken; }

		if (callee != null)
		{
			foreach (var target in targetsOf(callee))
			{
				var type = firstVisited(all, createdBy(target));
				if (type == null) continue;
				path.grown = token;
				path.grownType = type.nameToken.toText();
				return;
			}
		}

		if (node is FailHandler { block: not null } failHandler)
		{
			foreach (var inner in failHandler.block.nodes) { findGrowth(all, inner, ref path); if (path.grown != null) return; }
		}
		if (node is FaultHandler { block: not null } faultHandler)
		{
			foreach (var inner in faultHandler.block.nodes) { findGrowth(all, inner, ref path); if (path.grown != null) return; }
		}
		foreach (var child in childrenOf(node))
		{
			findGrowth(all, child, ref path);
			if (path.grown != null) return;
		}
	}

	private static void requireUsable(AllAction all, Node node, Path path)
	{
		var used = findUse(all, node, path.freed != null);
		if (used == null) return;
		var name = used.token.toText();

		if (path.freed != null)
		{
			var entity = all.entityBinding!.nameToken.toText();
			var what = name == entity ? "it is gone" : $"`{entity}` is gone, and the row of `{name}` may hold another entity";
			throw new Compiler.Error(
				$"`{name}` is used after `free {entity}` ({path.freed.Value.toError()}): {what}. " +
				$"Use it before the `free`, or in the `else` of the `if` that frees: {used.token.toError()}");
		}

		var through = all.entityBinding != null && all.owner == null ? $" Read it through the entity (`{all.entityBinding.nameToken.toText()}`), which stays where it is, or use" : " Use";
		throw new Compiler.Error(
			$"`{name}` is used after a `{path.grownType}` may have been created ({path.grown!.Value.toError()}). The loop may visit that type, and creating an entity " +
			$"can move the storage of its aspects, which `{name}` refers to.{through} `{name}` before that: {used.token.toError()}");
	}

	// A use of a variable of the loop. With `withEntity` false, only the aspects count: the entity does not move.
	private static Name? findUse(AllAction all, Node node, bool withEntity)
	{
		if (node is Name name && name is not TypeName && name.define is VarDefine variable && all.bindings.Contains(variable))
		{
			if (withEntity || variable != all.entityBinding) return name;
		}
		if (node is FailHandler { block: not null } failHandler)
		{
			foreach (var inner in failHandler.block.nodes)
			{
				var found = findUse(all, inner, withEntity);
				if (found != null) return found;
			}
		}
		if (node is FaultHandler { block: not null } faultHandler)
		{
			foreach (var inner in faultHandler.block.nodes)
			{
				var found = findUse(all, inner, withEntity);
				if (found != null) return found;
			}
		}
		foreach (var child in childrenOf(node))
		{
			var found = findUse(all, child, withEntity);
			if (found != null) return found;
		}
		return null;
	}
}

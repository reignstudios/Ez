namespace Ez;

using System.Collections.Generic;

// A reference to an aspect after its row may have moved.
//
// The aspects of a host type are stored in rows. Removing a row moves the last one into the gap, and creating a
// host can move every row of its type. A `ref` local or a parameter that refers to an aspect then refers to the old
// place. So after a statement that may move rows of a type, such a reference to an aspect that type holds is not
// used again on that path, until it is given another target.
//
// The variables of an `all` loop are not handled here: `checkBody` does, with the rules of a loop.
internal static partial class AllLoopAnalysis
{
	private enum MoveKind { Created, Freed, Drained, Mode }

	private struct Stale
	{
		public Token token;
		public string type;
		public MoveKind kind;
	}

	private sealed class Borrows
	{
		public FuncDefine function = null!;
		public readonly Dictionary<DataDefine, HashSet<TypeDefine>> hosts = new(); // What may hold the row each refers to.
		public readonly List<HashSet<TypeDefine>> held = new(); // Per open `free { }`: what it removes when it ends.
		public readonly List<int> loopHeld = new(); // Per open loop: how many scopes were open around it.
		public readonly List<Dictionary<DataDefine, Stale>> continued = new();
	}

	private static readonly Dictionary<TypeDefine, HashSet<TypeDefine>> hostsOfAspect = new();

	// The host types with a row that holds this aspect.
	private static HashSet<TypeDefine> hostsWith(TypeDefine aspect)
	{
		if (hostsOfAspect.TryGetValue(aspect, out var known)) return known;
		var hosts = new HashSet<TypeDefine>();
		foreach (var host in Compiler.entityDefines)
		{
			foreach (var slot in host.aspectSlots())
			{
				var held = slot.field.getTypeDefine();
				held = held?.getTypeDefine() ?? held;
				for (var type = held; type != null; type = type.getBaseDefine())
				{
					if (type == aspect) { hosts.Add(host); break; }
				}
				// A reference typed as the derived aspect may be one to a row declared with the base.
				for (var type = aspect; type != null; type = type.getBaseDefine())
				{
					if (type == held) { hosts.Add(host); break; }
				}
			}
		}
		hostsOfAspect.Add(aspect, hosts);
		return hosts;
	}

	// The aspect a place is, or is inside of: `ship.place`, `ship.place.position`.
	private static TypeDefine? aspectOf(Node? node)
	{
		while (node != null)
		{
			node = TakeAction.unwrapParentheses(node);
			var typeName = node.getTypeName();
			if (typeName != null && !typeName.isWeak() && !typeName.hasPointerMarks() && !node.isTypeName())
			{
				var define = typeName.getTypeDefine();
				define = define?.getTypeDefine() ?? define;
				if (define != null && define.isAspect()) return define;
			}
			if (node is DotOperator dot) node = dot.nodeA;
			else return null;
		}
		return null;
	}

	private static void checkBorrows()
	{
		hostsOfAspect.Clear();
		foreach (var entry in functions)
		{
			var function = entry.Key;
			if (function.definition is not CodeScope scope) continue;
			if (function.nameToken.isGenerated() || function.nameToken.line < 0) continue;

			var borrows = new Borrows();
			borrows.function = function;
			if (function.parameters != null)
			{
				foreach (var parameter in function.parameters)
				{
					var aspect = aspectOfType(parameter.getTypeName());
					if (aspect != null) borrows.hosts[parameter] = hostsWith(aspect);
				}
			}

			// A module that is always entered inside a `free { }`: the scope of the caller is open around the whole
			// function, and it ends after the function has returned.
			if (runsInImpliedFree(function)) borrows.held.Add(new HashSet<TypeDefine>());

			var path = new Dictionary<DataDefine, Stale>();
			var broke = new Dictionary<DataDefine, Stale>();
			borrowFlow(borrows, scope.nodes, ref path, ref broke, out _);
		}
	}

	private static TypeDefine? aspectOfType(TypeName? typeName)
	{
		if (typeName == null || typeName.isWeak() || typeName.hasPointerMarks()) return null;
		var define = typeName.getTypeDefine();
		define = define?.getTypeDefine() ?? define;
		if (define == null || !define.isAspect()) return null;
		return define;
	}

	private static bool addStale(Dictionary<DataDefine, Stale> into, Dictionary<DataDefine, Stale> from)
	{
		var changed = false;
		foreach (var pair in from)
		{
			if (into.ContainsKey(pair.Key)) continue;
			into.Add(pair.Key, pair.Value);
			changed = true;
		}
		return changed;
	}

	private static Dictionary<DataDefine, Stale> copyOf(Dictionary<DataDefine, Stale> path)
	{
		return new Dictionary<DataDefine, Stale>(path);
	}

	// Rows of these types may have moved: every reference to an aspect one of them holds is stale from here.
	private static void moved(Borrows borrows, Dictionary<DataDefine, Stale> path, HashSet<TypeDefine> types, Token token, MoveKind kind)
	{
		if (types.Count == 0) return;
		foreach (var pair in borrows.hosts)
		{
			if (path.ContainsKey(pair.Key)) continue;
			foreach (var host in pair.Value)
			{
				if (!types.Contains(host)) continue;
				var stale = new Stale();
				stale.token = token;
				stale.type = host.nameToken.toText();
				stale.kind = kind;
				path.Add(pair.Key, stale);
				break;
			}
		}
	}

	// What is removed here is removed now with no `free { }` around it, and when the innermost one ends otherwise.
	// A function cannot know that it is called inside a scope, so with none of its own it counts as now, unless
	// its module is always entered inside one (`Free = true`).
	private static void removed(Borrows borrows, Dictionary<DataDefine, Stale> path, HashSet<TypeDefine> types, Token token)
	{
		if (types.Count == 0) return;
		if (borrows.held.Count == 0) moved(borrows, path, types, token, MoveKind.Freed);
		else borrows.held[borrows.held.Count - 1].UnionWith(types);
	}

	// A change of mode moves the row at once with no `free { }` open, and when the outermost one ends otherwise:
	// no later than when the innermost one of this function ends.
	private static void modeChanged(Borrows borrows, Dictionary<DataDefine, Stale> path, HashSet<TypeDefine> types, Token token)
	{
		if (types.Count == 0) return;
		if (borrows.held.Count == 0) moved(borrows, path, types, token, MoveKind.Mode);
		else borrows.held[borrows.held.Count - 1].UnionWith(types);
	}

	private static void borrowFlow(Borrows borrows, IEnumerable<Node> nodes, ref Dictionary<DataDefine, Stale> path, ref Dictionary<DataDefine, Stale> broke, out bool ends)
	{
		ends = false;
		var chainEntry = copyOf(path);
		var dropped = new HashSet<TypeDefine>(); // What the locals of this block own, which goes at its end.
		Token droppedAt = default;
		foreach (var node in nodes)
		{
			if (node is AllAdvance) continue;
			if (node is VarDefine { isAllBinding: true }) continue;

			switch (node)
			{
				case ElseAction elseBranch:
				{
					var inner = copyOf(chainEntry);
					borrowVisit(borrows, elseBranch.condition, ref inner);
					borrowFlow(borrows, elseBranch.definition.nodes, ref inner, ref broke, out var innerEnds);
					if (!innerEnds) addStale(path, inner);
					continue;
				}
				case FreeScope scope:
				{
					borrows.held.Add(new HashSet<TypeDefine>());
					borrowFlow(borrows, scope.definition.nodes, ref path, ref broke, out var innerEnds);
					var drained = borrows.held[borrows.held.Count - 1];
					borrows.held.RemoveAt(borrows.held.Count - 1);
					if (innerEnds) { ends = true; return; }
					moved(borrows, path, drained, scope.keyToken, MoveKind.Drained);
					chainEntry = copyOf(path);
					continue;
				}
				case BranchAction branch:
				{
					var inner = copyOf(path);
					borrowVisit(borrows, branch.condition, ref inner);
					chainEntry = copyOf(inner);
					addStale(path, inner);
					borrowFlow(borrows, branch.definition.nodes, ref inner, ref broke, out var innerEnds);
					if (!innerEnds) addStale(path, inner);
					continue;
				}
				case MatchAction match:
				{
					borrowVisit(borrows, match.value, ref path);
					var entry = copyOf(path);
					var allEnd = match.elseCase() != null;
					foreach (var matchCase in match.cases)
					{
						var inner = copyOf(entry);
						borrowFlow(borrows, matchCase.definition.nodes, ref inner, ref broke, out var innerEnds);
						if (!innerEnds) { addStale(path, inner); allEnd = false; }
					}
					if (allEnd) { ends = true; return; }
					chainEntry = copyOf(path);
					continue;
				}
				case ForAction loop:
				{
					borrowLoop(borrows, loop.condition, loop.definition.nodes, ref path);
					chainEntry = copyOf(path);
					continue;
				}
				case AllAction nested:
				{
					borrowLoop(borrows, null, nested.body != null ? nested.body.nodes : nested.definition.nodes, ref path);
					chainEntry = copyOf(path);
					continue;
				}
			}

			borrowVisit(borrows, node, ref path);
			chainEntry = copyOf(path);

			if (node is VarDefine { } local && !local.isMember() && !local.isRef() && !local.isCompilerGenerated)
			{
				var owned = ownedHosts(local.getTypeName());
				if (owned.Count != 0) { dropped.UnionWith(owned); droppedAt = local.nameToken; }
			}

			if (node is BreakAction leave)
			{
				// Leaving the loop ends the scopes opened inside it.
				var state = copyOf(path);
				var from = borrows.loopHeld.Count == 0 ? borrows.held.Count : borrows.loopHeld[borrows.loopHeld.Count - 1];
				for (var i = from; i < borrows.held.Count; ++i) moved(borrows, state, borrows.held[i], leave.keyToken, MoveKind.Drained);
				if (leave.isContinue)
				{
					if (borrows.continued.Count != 0) addStale(borrows.continued[borrows.continued.Count - 1], state);
				}
				else addStale(broke, state);
			}
			if (node is ReturnAction or BreakAction or FailAction or FaultAction or FatalAction)
			{
				ends = true;
				return;
			}
		}
		removed(borrows, path, dropped, droppedAt);
	}

	private static void borrowLoop(Borrows borrows, Node? condition, IEnumerable<Node> nodes, ref Dictionary<DataDefine, Stale> path)
	{
		var entry = copyOf(path);
		borrows.loopHeld.Add(borrows.held.Count);
		for (var round = 0; round < 3; ++round)
		{
			var inner = copyOf(entry);
			var innerBroke = new Dictionary<DataDefine, Stale>();
			borrowVisit(borrows, condition, ref inner);
			borrows.continued.Add(new Dictionary<DataDefine, Stale>());
			borrowFlow(borrows, nodes, ref inner, ref innerBroke, out var innerEnds);
			var again = borrows.continued[borrows.continued.Count - 1];
			borrows.continued.RemoveAt(borrows.continued.Count - 1);
			addStale(path, innerBroke);
			var back = copyOf(entry);
			var changed = !innerEnds && addStale(back, inner);
			if (!innerEnds) addStale(path, inner);
			if (addStale(back, again)) changed = true;
			addStale(path, again);
			if (!changed) break;
			entry = back;
		}
		borrows.loopHeld.RemoveAt(borrows.loopHeld.Count - 1);
	}

	// A statement or expression: what it uses must still be where it was, and then what it moves is added to the path.
	private static void borrowVisit(Borrows borrows, Node? node, ref Dictionary<DataDefine, Stale> path)
	{
		if (node == null) return;

		// A `ref` that is given a target, at its declaration or by `=`, refers to where the row is now.
		DataDefine? aimed = null;
		Node? value = null;
		if (node is VarDefine { } local && local.isRef() && !local.isMember())
		{
			aimed = local;
			value = local.assignment?.node;
		}
		else if (node is BinaryOperator { token.kind: Token.Kind.EqualOperator } assign)
		{
			// `=` re-aims a `ref` local. One of a value type holds an address; one of an aspect is the reference itself.
			var rebound = BinaryOperator.findRebound(assign.nodeA);
			if (rebound == null && TakeAction.unwrapParentheses(assign.nodeA) is Name { isMe: false } target && target is not TypeName &&
				target.define is VarDefine { } named && named.isLocal() && named.isRef() && aspectOfType(named.getTypeName()) != null) rebound = named;
			if (rebound != null && rebound.isRef())
			{
				aimed = rebound;
				value = assign.nodeB;
			}
		}

		if (aimed != null)
		{
			if (value != null)
			{
				requireInPlace(borrows, value, path);
				findMoves(borrows, value, path);
			}
			path.Remove(aimed);
			var aspect = aspectOf(value) ?? aspectOfType(aimed.getTypeName());
			if (aspect != null) borrows.hosts[aimed] = hostsWith(aspect);
			else borrows.hosts.Remove(aimed);
			return;
		}

		requireInPlace(borrows, node, path);
		findMoves(borrows, node, path);
	}

	private static void findMoves(Borrows borrows, Node node, Dictionary<DataDefine, Stale> path)
	{
		if (node is FailHandler { block: not null } failHandler)
		{
			foreach (var inner in failHandler.block.nodes) findMoves(borrows, inner, path);
		}
		if (node is FaultHandler { block: not null } faultHandler)
		{
			foreach (var inner in faultHandler.block.nodes) findMoves(borrows, inner, path);
		}
		foreach (var child in childrenOf(node)) findMoves(borrows, child, path);

		FuncDefine? callee = null;
		Token token = default;
		if (node is Call call) { callee = call.funcDefine; token = call.openToken; }
		else if (node is DotOperator { implicitInitializer: not null } dot) { callee = dot.implicitInitializer.funcDefine; token = dot.implicitInitializer.openToken; }
		else if (node is Name { implicitInitializer: not null } name) { callee = name.implicitInitializer.funcDefine; token = name.implicitInitializer.openToken; }
		if (callee != null) movedByCall(borrows, callee, token, path);

		if (node is FreeAction free)
		{
			var types = freedTypes(free.node);
			if (types.Count == 0) types = ownedHosts(free.node.getTypeName());
			else
			{
				var withOwned = new HashSet<TypeDefine>(types);
				foreach (var type in types) addOwnedFields(type, withOwned, new HashSet<TypeDefine>(), 0);
				types = withOwned;
			}
			removed(borrows, path, types, free.keyToken);
			foreach (var type in types)
			{
				var fini = findFini(type);
				if (fini != null) movedByCall(borrows, fini, free.keyToken, path);
			}
		}
		else if (node is BinaryOperator { token.kind: Token.Kind.EqualOperator, modeHost: not null } change)
		{
			modeChanged(borrows, path, new HashSet<TypeDefine> { change.modeHost }, change.token);
		}
		else if (node is BinaryOperator { token.kind: Token.Kind.EqualOperator } assign && assign.token.line >= 0 && dropsTarget(assign.nodeA, borrows.function))
		{
			removed(borrows, path, ownedHosts(assign.nodeA.getTypeName()), assign.token);
		}
	}

	private static void movedByCall(Borrows borrows, FuncDefine callee, Token token, Dictionary<DataDefine, Stale> path)
	{
		foreach (var target in targetsOf(callee))
		{
			if (!functions.TryGetValue(target, out var called)) continue;
			moved(borrows, path, called.creates, token, MoveKind.Created);
			moved(borrows, path, called.kills, token, MoveKind.Freed); // Removed by a scope of its own, before it returns.
			removed(borrows, path, called.defers, token);
			modeChanged(borrows, path, called.moves, token);
		}
	}

	private static void requireInPlace(Borrows borrows, Node node, Dictionary<DataDefine, Stale> path)
	{
		if (path.Count == 0) return;
		var used = findStaleUse(node, path);
		if (used == null || used.token.line < 0 || used.token.isGenerated()) return;
		var stale = path[(DataDefine)used.define!];
		var name = used.token.toText();
		string why;
		switch (stale.kind)
		{
			case MoveKind.Created:
				why = $"a `{stale.type}` may have been created ({stale.token.toError()}), which can move the rows of its type";
				break;
			case MoveKind.Drained:
				why = $"a `free {{ }}` scope ended that may remove a `{stale.type}` or move it to another mode ({stale.token.toError()}), which moves rows of its type";
				break;
			case MoveKind.Mode:
				why = $"the mode of a `{stale.type}` may have changed ({stale.token.toError()}), which moves rows of its type";
				break;
			default:
				why = $"a `{stale.type}` may have been removed ({stale.token.toError()}), which moves another row into its place";
				break;
		}
		throw new Compiler.Error(
			$"`{name}` refers to an aspect, and is used after {why}. `{name}` may refer to where the aspect was. " +
			$"Use it before that, or take the reference again from what holds the aspect: {used.token.toError()}" + Compiler.guide("rowMove"));
	}

	private static Name? findStaleUse(Node node, Dictionary<DataDefine, Stale> path)
	{
		if (node is Name name && name is not TypeName && name.define is DataDefine data && path.ContainsKey(data)) return name;
		if (node is FailHandler { block: not null } failHandler)
		{
			foreach (var inner in failHandler.block.nodes)
			{
				var found = findStaleUse(inner, path);
				if (found != null) return found;
			}
		}
		if (node is FaultHandler { block: not null } faultHandler)
		{
			foreach (var inner in faultHandler.block.nodes)
			{
				var found = findStaleUse(inner, path);
				if (found != null) return found;
			}
		}
		foreach (var child in childrenOf(node))
		{
			var found = findStaleUse(child, path);
			if (found != null) return found;
		}
		return null;
	}
}

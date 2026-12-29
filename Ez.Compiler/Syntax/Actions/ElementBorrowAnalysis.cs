namespace Ez;

using System.Collections.Generic;

// A `ref` to an item of a collection (`ref t = names[i]`) points into the collection's item array.
// A function that re-aims that array (`names.add(x)` when the list is full) leaves the `ref` pointing at freed memory.
// Inside one function, this rejects a use of such a `ref` after a call that may move the items.
// What a call may move is a fact per function: "may move the items of the collection at this path", where a path starts
// at `me` or at a parameter. The facts are solved over the calls, so growth inside a callee is seen by its callers.
internal static class ElementBorrowAnalysis
{
	private const int meRoot = -1;
	private const int maxFields = 4;

	// A collection a function may move the items of: `me`, a parameter, or a field path below one of them.
	private sealed class MovePath
	{
		public int root;
		public List<object> fields = new();
		public Token by; // The assignment or call that moves, for the message.
	}

	private sealed class Facts
	{
		public readonly List<MovePath> moves = new();
		public readonly List<Call> calls = new();
	}

	internal static readonly List<FuncDefine> functions = new();
	private static readonly Dictionary<FuncDefine, Facts> facts = new();

	internal static void begin()
	{
		functions.Clear();
		facts.Clear();
	}

	internal static void registerFunction(FuncDefine function)
	{
		if (function.definition is CodeScope) functions.Add(function);
	}

	internal static void resolve()
	{
		// 1. A function moves items when it assigns a pointer field of `me`, or calls a function that moves
		//    the items of something reached from its own `me` or parameters.
		foreach (var function in functions)
		{
			var found = new Facts();
			facts[function] = found;
			collect((CodeScope)function.definition!, function, found);
		}

		var declared = TraitImpl.declaredFunctions();
		foreach (var function in declared) facts[function] = new Facts();

		bool changed;
		do
		{
			changed = false;
			// A function of a trait moves what any of its implementations moves.
			foreach (var function in declared)
			{
				var own = facts[function];
				foreach (var target in TraitImpl.implementationsOf(function))
				{
					if (!facts.TryGetValue(target, out var targetFacts)) continue;
					foreach (var move in targetFacts.moves)
					{
						if (has(own, move)) continue;
						own.moves.Add(move);
						changed = true;
					}
				}
			}
			foreach (var function in functions)
			{
				var own = facts[function];
				foreach (var call in own.calls)
				{
					if (!facts.TryGetValue(call.funcDefine!, out var calleeFacts)) continue;
					// By index: a function that calls itself adds to the list it reads.
					var known = calleeFacts.moves.Count;
					for (var m = 0; m < known; ++m)
					{
						var move = calleeFacts.moves[m];
						var path = argumentPath(call, move, out _);
						if (path == null) continue;
						var root = rootOf(function, path[0]);
						if (root == null) continue;
						var lifted = new MovePath();
						lifted.root = root.Value;
						for (var k = 1; k < path.Count; ++k) lifted.fields.Add(path[k]);
						lifted.by = call.node.findTail<Name>()?.token ?? call.openToken;
						if (lifted.fields.Count > maxFields || has(own, lifted)) continue;
						own.moves.Add(lifted);
						changed = true;
					}
				}
			}
		} while (changed);

		// 2. Check each function body in order.
		foreach (var function in functions)
		{
			var state = new State();
			checkScope((CodeScope)function.definition!, state);
		}

		BorrowStoreAnalysis.resolve(functions);
		BorrowReturnAnalysis.resolve(functions);
	}

	private static bool has(Facts own, MovePath move)
	{
		foreach (var other in own.moves)
		{
			if (other.root != move.root || other.fields.Count != move.fields.Count) continue;
			var same = true;
			for (var i = 0; i < move.fields.Count; ++i)
				if (!ReferenceEquals(other.fields[i], move.fields[i])) { same = false; break; }
			if (same) return true;
		}
		return false;
	}

	// Whether the start of a path is the function's own `me` or one of its parameters.
	private static int? rootOf(FuncDefine function, object first)
	{
		if (first is MeRoot) return function.meToken != null ? meRoot : null;
		if (first is ParamDefine parameter && function.parameters != null)
		{
			for (var i = 0; i < function.parameters.Length; ++i)
				if (function.parameters[i] == parameter) return i;
		}
		return null;
	}

	// The path in the caller of what a callee's fact names: the receiver or an argument, then the fact's fields.
	private static List<object>? argumentPath(Call call, MovePath move, out string text)
	{
		text = "";
		Node? expression = null;
		if (move.root == meRoot) expression = call.node.findMeNode();
		else if (call.arguments != null && move.root < call.arguments.Length) expression = call.arguments[move.root];
		if (expression == null) return null;
		var path = pathOf(expression, out text);
		if (path == null) return null;
		foreach (var field in move.fields) path.Add(field);
		return path;
	}

	private static bool isMeField(Node node, out DataDefine? field)
	{
		field = null;
		node = TakeAction.unwrapParentheses(node);
		if (node is not DotOperator dot || TakeAction.unwrapParentheses(dot.nodeA) is not Name { isMe: true }) return false;
		if (dot.nodeB is not Name { define: DataDefine member }) return false;
		field = member;
		return true;
	}

	private static void collect(CodeScope scope, FuncDefine function, Facts found)
	{
		foreach (var node in scope.nodes) collect(node, function, found);
	}

	private static void collect(Node? node, FuncDefine function, Facts found)
	{
		if (node == null) return;
		if (node is BinaryOperator { token.kind: Token.Kind.EqualOperator } assign && isMeField(assign.nodeA, out var field) &&
			function.meToken != null && function.keyToken.kind == Token.Kind.FuncKeyword)
		{
			var type = field!.getTypeName();
			if (type != null && type.hasPointerMarks())
			{
				var move = new MovePath();
				move.root = meRoot;
				move.by = assign.token;
				if (!has(found, move)) found.moves.Add(move);
			}
		}
		if (node is Call { funcDefine: not null } call) found.calls.Add(call);

		foreach (var child in children(node))
		{
			if (child is CodeScope scope) collect(scope, function, found);
			else collect((Node)child, function, found);
		}
	}

	// The parts of a statement or expression, in the order they run.
	internal static List<object> children(Node node)
	{
		var list = new List<object>();
		void add(object? child) { if (child != null) list.Add(child); }
		switch (node)
		{
			case BranchAction branch:
				add(branch.condition);
				add(branch.definition);
				break;
			case MatchAction match:
				add(match.value);
				foreach (var matchCase in match.cases) add(matchCase.definition);
				break;
			case ForAction loop:
				add(loop.condition);
				add(loop.definition);
				break;
			case AllAction all:
				add(all.definition);
				break;
			case VarDefine variable:
				add(variable.assignment?.node);
				break;
			case ReturnAction ret:
				add(ret.result);
				break;
			case FreeAction free:
				add(free.node);
				break;
			case TakeAction take:
				add(take.node);
				break;
			case CopyAction copy:
				add(copy.node);
				break;
			case FaultAction fault:
				add(fault.value);
				break;
			case FaultHandler faultHandler:
				add(faultHandler.node);
				add(faultHandler.handler);
				add(faultHandler.block);
				break;
			case FailHandler failHandler:
				add(failHandler.node);
				add(failHandler.handler);
				add(failHandler.block);
				break;
			case Parentheses paren:
				add(paren.node);
				break;
			case Call call:
				add(call.node);
				if (call.arguments != null)
				{
					foreach (var argument in call.arguments) add(argument);
				}
				break;
			case Bracket { indexCall: not null } indexed:
				add(indexed.indexCall);
				break;
			case Bracket bracket:
				add(bracket.node);
				if (bracket.arguments != null)
				{
					foreach (var argument in bracket.arguments) add(argument);
				}
				break;
			case UnaryOperator unary:
				add(unary.node);
				break;
			case BinaryOperator binary:
				// The right side of an assignment runs first.
				add(binary.nodeB);
				add(binary.nodeA);
				break;
			case DotOperator dot:
				add(dot.nodeA);
				add(dot.nodeB);
				break;
		}
		return list;
	}

	// What a `ref` points into, and what happened to it since.
	private sealed class Borrow
	{
		public List<object> collection = new();
		public string collectionText = "";
		public bool isMoved;
		public Token movedBy; // The call that may have moved the items.
	}

	private sealed class State
	{
		public readonly Dictionary<DataDefine, Borrow> borrows = new();
	}

	// Stands for `me` at the start of a path.
	private sealed class MeRoot { }
	private static readonly MeRoot meMarker = new();

	// `names`, `me.names`, `world.names`: the defines a plain path names, or null for any other expression.
	private static List<object>? pathOf(Node node, out string text)
	{
		text = "";
		node = TakeAction.unwrapParentheses(node);
		if (node is Name name and not TypeName)
		{
			if (name.isMe)
			{
				text = "me";
				return new List<object> { meMarker };
			}
			if (name.define == null) return null;
			text = name.token.toText();
			return new List<object> { name.define };
		}
		if (node is DotOperator dot && dot.nodeB is Name { define: DataDefine member } memberName)
		{
			var path = pathOf(dot.nodeA, out var ownerText);
			if (path == null) return null;
			path.Add(member);
			text = ownerText + "." + memberName.token.toText();
			return path;
		}
		return null;
	}

	// True when `path` is `start` or lies below it: moving `world.names` also moves what `world.names.inner` holds.
	private static bool startsWith(List<object> path, List<object> start)
	{
		if (path.Count < start.Count) return false;
		for (int i = 0; i < start.Count; ++i)
		{
			if (!ReferenceEquals(path[i], start[i])) return false;
		}
		return true;
	}

	private static void checkScope(CodeScope scope, State state)
	{
		foreach (var node in scope.nodes) check(node, state);
	}

	// Records what `target` points into after it is bound to `value`.
	private static void bind(DataDefine target, Node? value, State state)
	{
		state.borrows.Remove(target);
		if (value == null) return;
		value = TakeAction.unwrapParentheses(value);
		if (value is not Bracket { indexCall: not null } indexed) return;
		var path = pathOf(indexed.node, out var text);
		if (path == null) return;
		state.borrows[target] = new Borrow { collection = path, collectionText = text };
	}

	private static void check(Node? node, State state)
	{
		switch (node)
		{
			case null:
				return;

			case ForAction loop:
				// Twice: a `ref` bound before the loop is used again on the next pass.
				check(loop.condition, state);
				checkScope(loop.definition, state);
				check(loop.condition, state);
				checkScope(loop.definition, state);
				return;

			case VarDefine variable:
				check(variable.assignment?.node, state);
				if (variable.assignment != null && variable.isLocal() && variable.isIndirectRef(variable.getTypeName()))
					bind(variable, variable.assignment.node, state);
				return;

			case BinaryOperator { token.kind: Token.Kind.EqualOperator } assign:
				check(assign.nodeB, state);
				var rebound = BinaryOperator.findRebound(assign.nodeA);
				if (rebound != null)
				{
					bind(rebound, assign.nodeB, state);
					return;
				}
				check(assign.nodeA, state);
				// Replacing the collection as a whole drops its items.
				var replaced = pathOf(assign.nodeA, out _);
				if (replaced != null) markMoved(replaced, assign.token, state);
				return;

			case Name name:
				if (name is not TypeName && name.define is DataDefine data && state.borrows.TryGetValue(data, out var borrow) && borrow.isMoved)
					throw new Compiler.Error($"Cannot use `{name.token.toText()}`: it refers to an item of `{borrow.collectionText}`, and `{borrow.movedBy.toText()}` on line {borrow.movedBy.line} may have moved the items. Index `{borrow.collectionText}` again after that call: {name.token.toError()}" + Compiler.guide("ref"));
				return;

			case Call { funcDefine: not null } call:
				checkChildren(call, state);
				if (facts.TryGetValue(call.funcDefine, out var calleeFacts))
				{
					foreach (var move in calleeFacts.moves)
					{
						var path = argumentPath(call, move, out _);
						if (path != null) markMoved(path, call.node.findTail<Name>()?.token ?? call.openToken, state);
					}
				}
				return;
		}

		checkChildren(node, state);
	}

	private static void checkChildren(Node node, State state)
	{
		foreach (var child in children(node))
		{
			if (child is CodeScope scope) checkScope(scope, state);
			else check((Node)child, state);
		}
	}

	private static void markMoved(List<object> collection, Token by, State state)
	{
		foreach (var borrow in state.borrows.Values)
		{
			if (borrow.isMoved || !startsWith(borrow.collection, collection)) continue;
			borrow.isMoved = true;
			borrow.movedBy = by;
		}
	}
}

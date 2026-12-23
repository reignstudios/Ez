namespace Ez;

using System.Collections.Generic;

// A `ref` to an item of a collection (`ref t = names[i]`) points into the collection's item array.
// A function that re-aims that array (`names.add(x)` when the list is full) leaves the `ref` pointing at freed memory.
// Inside one function, this rejects a use of such a `ref` after a call that may move the items.
internal static class ElementBorrowAnalysis
{
	private static readonly List<FuncDefine> functions = new();
	private static readonly Dictionary<FuncDefine, List<FuncDefine>> receiverCalls = new(); // Methods called on `me`.
	private static readonly HashSet<FuncDefine> moving = new(); // Methods that may re-aim an array their receiver holds.

	internal static void begin()
	{
		functions.Clear();
		receiverCalls.Clear();
		moving.Clear();
	}

	internal static void registerFunction(FuncDefine function)
	{
		if (function.definition is CodeScope) functions.Add(function);
	}

	internal static void resolve()
	{
		// 1. A method moves items when it assigns a pointer field of `me`, or calls a method on `me` that does.
		foreach (var function in functions)
		{
			if (function.meToken == null || function.keyToken.kind != Token.Kind.FuncKeyword || function.ownDefine is not TypeDefine) continue;
			var called = new List<FuncDefine>();
			receiverCalls[function] = called;
			if (findMoves((CodeScope)function.definition!, called)) moving.Add(function);
		}

		bool changed;
		do
		{
			changed = false;
			foreach (var entry in receiverCalls)
			{
				if (moving.Contains(entry.Key)) continue;
				foreach (var callee in entry.Value)
				{
					if (!moving.Contains(callee)) continue;
					moving.Add(entry.Key);
					changed = true;
					break;
				}
			}
		} while (changed);

		// 2. Check each function body in order.
		foreach (var function in functions)
		{
			var state = new State();
			checkScope((CodeScope)function.definition!, state);
		}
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

	private static bool findMoves(CodeScope scope, List<FuncDefine> called)
	{
		var found = false;
		foreach (var node in scope.nodes)
		{
			if (findMoves(node, called)) found = true;
		}
		return found;
	}

	private static bool findMoves(Node? node, List<FuncDefine> called)
	{
		if (node == null) return false;
		var found = false;
		if (node is BinaryOperator { token.kind: Token.Kind.EqualOperator } assign && isMeField(assign.nodeA, out var field))
		{
			var type = field!.getTypeName();
			if (type != null && type.hasPointerMarks()) found = true;
		}
		if (node is Call { funcDefine: not null } call && call.node.findMeNode() is Node receiver && TakeAction.unwrapParentheses(receiver) is Name { isMe: true })
			called.Add(call.funcDefine);

		foreach (var child in children(node))
		{
			if (child is CodeScope scope)
			{
				if (findMoves(scope, called)) found = true;
			}
			else if (findMoves((Node)child, called)) found = true;
		}
		return found;
	}

	// The parts of a statement or expression, in the order they run.
	private static List<object> children(Node node)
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

	// `names`, `me.names`, `world.names`: the defines a plain path names, or null for any other expression.
	private static List<object>? pathOf(Node node, out string text)
	{
		text = "";
		node = TakeAction.unwrapParentheses(node);
		if (node is Name name and not TypeName)
		{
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

	private static bool samePath(List<object> a, List<object> b)
	{
		if (a.Count != b.Count) return false;
		for (int i = 0; i < a.Count; ++i)
		{
			if (!ReferenceEquals(a[i], b[i])) return false;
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
					throw new Compiler.Error($"Cannot use `{name.token.toText()}`: it refers to an item of `{borrow.collectionText}`, and `{borrow.movedBy.toText()}` on line {borrow.movedBy.line} may have moved the items. Index `{borrow.collectionText}` again after that call: {name.token.toError()}");
				return;

			case Call { funcDefine: not null } call:
				checkChildren(call, state);
				if (moving.Contains(call.funcDefine) && call.node.findMeNode() is Node receiver)
				{
					var path = pathOf(receiver, out _);
					if (path != null) markMoved(path, call.node.findTail<Name>()?.token ?? call.openToken, state);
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
			if (borrow.isMoved || !samePath(borrow.collection, collection)) continue;
			borrow.isMoved = true;
			borrow.movedBy = by;
		}
	}
}

namespace Ez;

using System.Collections.Generic;

// A borrow taken inside a `free { }` scope may refer to an instance the scope destroys when it drains, so it cannot be
// stored in anything that outlives the scope. `FreeScope.validateRefEscape` checks the assignments written in the scope.
// This checks the calls: one fact per function, "may assign a `ref` field of what this parameter (or `me`) refers to",
// solved over the calls. Inside a `free` scope, such a parameter can only be given a `var` local of the scope.
internal static class BorrowStoreAnalysis
{
	private const int meRoot = -1;
	private const int noRoot = -2;

	private sealed class Store
	{
		public int root;
		public Token token; // The assignment, or the call that passes the parameter on.
		public FuncDefine? callee;
		public int calleeRoot;
	}

	private sealed class Facts
	{
		public readonly List<Store> stores = new();
		public readonly List<Call> calls = new();
	}

	private static readonly Dictionary<FuncDefine, Facts> facts = new();

	internal static void resolve(List<FuncDefine> functions)
	{
		facts.Clear();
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
			// A function of a trait stores what any of its implementations stores.
			foreach (var function in declared)
			{
				var own = facts[function];
				foreach (var target in TraitImpl.implementationsOf(function))
				{
					if (!facts.TryGetValue(target, out var targetFacts)) continue;
					foreach (var store in targetFacts.stores)
					{
						if (find(own, store.root) != null) continue;
						var lifted = new Store();
						lifted.root = store.root;
						lifted.token = store.token;
						lifted.callee = store.callee;
						lifted.calleeRoot = store.calleeRoot;
						own.stores.Add(lifted);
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
					var known = calleeFacts.stores.Count;
					for (var s = 0; s < known; ++s)
					{
						var store = calleeFacts.stores[s];
						var root = rootOf(function, argumentOf(call, store.root));
						if (root == noRoot || find(own, root) != null) continue;
						var lifted = new Store();
						lifted.root = root;
						lifted.token = call.openToken;
						lifted.callee = call.funcDefine;
						lifted.calleeRoot = store.root;
						own.stores.Add(lifted);
						changed = true;
					}
				}
			}
		} while (changed);

		foreach (var function in functions) check((CodeScope)function.definition!, null);
	}

	private static Store? find(Facts own, int root)
	{
		foreach (var store in own.stores)
			if (store.root == root) return store;
		return null;
	}

	private static Node? argumentOf(Call call, int root)
	{
		if (root == meRoot) return call.node.findMeNode();
		if (call.arguments != null && root >= 0 && root < call.arguments.Length) return call.arguments[root];
		return null;
	}

	// The name a path starts with: `pair` in `pair.inner.item`.
	private static Name? rootName(Node? node)
	{
		while (node != null)
		{
			node = TakeAction.unwrapParentheses(node);
			if (node is DotOperator dot) { node = dot.nodeA; continue; }
			if (node is Name name and not TypeName) return name;
			return null;
		}
		return null;
	}

	private static int rootOf(FuncDefine function, Node? node)
	{
		var name = rootName(node);
		if (name == null) return noRoot;
		if (name.isMe) return function.meToken != null ? meRoot : noRoot;
		if (name.define is ParamDefine parameter && function.parameters != null)
		{
			for (var i = 0; i < function.parameters.Length; ++i)
				if (function.parameters[i] == parameter) return i;
		}
		return noRoot;
	}

	// A member `ref` field that holds a plain borrow: not weak, not a raw pointer.
	private static bool isBorrowField(Node target)
	{
		if (TakeAction.unwrapParentheses(target) is not DotOperator dot || dot.nodeB is not Name { define: VarDefine field }) return false;
		if (!field.isMember() || !field.isRef()) return false;
		var type = field.getTypeName();
		return type != null && !type.isWeak() && !type.hasPointerMarks();
	}

	private static void collect(CodeScope scope, FuncDefine function, Facts found)
	{
		foreach (var node in scope.nodes) collect(node, function, found);
	}

	private static void collect(Node? node, FuncDefine function, Facts found)
	{
		if (node == null) return;
		if (node is BinaryOperator { token.kind: Token.Kind.EqualOperator } assign && isBorrowField(assign.nodeA) &&
			TakeAction.unwrapParentheses(assign.nodeB) is not Literal { token.kind: Token.Kind.NoneLiteral } &&
			function.keyToken.kind != Token.Kind.InitKeyword)
		{
			var root = rootOf(function, assign.nodeA);
			if (root != noRoot && find(found, root) == null)
			{
				var store = new Store();
				store.root = root;
				store.token = assign.token;
				found.stores.Add(store);
			}
		}
		if (node is Call { funcDefine: not null } call) found.calls.Add(call);

		foreach (var child in ElementBorrowAnalysis.children(node))
		{
			if (child is CodeScope scope) collect(scope, function, found);
			else collect((Node)child, function, found);
		}
	}

	private static string rootText(FuncDefine function, int root)
	{
		if (root == meRoot) return "me";
		return function.parameters![root].nameToken.toText();
	}

	// "`store` assigns a `ref` field of `pair` (line 16 ...)", through the calls that pass the parameter on.
	private static string describe(FuncDefine function, int root)
	{
		var text = "";
		for (var depth = 0; depth < 6; ++depth)
		{
			if (!facts.TryGetValue(function, out var own) || find(own, root) is not Store store) break;
			if (text.Length > 0) text += ", ";
			if (store.callee == null)
				return text + $"`{function.nameToken.toText()}` assigns a `ref` field of `{rootText(function, root)}` ({store.token.toError()})";
			text += $"`{function.nameToken.toText()}` passes `{rootText(function, root)}` to `{store.callee.nameToken.toText()}` ({store.token.toError()})";
			function = store.callee;
			root = store.calleeRoot;
		}
		return text;
	}

	private static void check(CodeScope scope, FreeScope? free)
	{
		foreach (var node in scope.nodes) check(node, free);
	}

	private static void check(Node? node, FreeScope? free)
	{
		if (node == null) return;
		if (node is FreeScope inner) free = inner;

		if (free != null && node is Call { funcDefine: not null } call && !call.openToken.isGenerated() &&
			facts.TryGetValue(call.funcDefine, out var calleeFacts))
		{
			foreach (var store in calleeFacts.stores)
			{
				var name = rootName(argumentOf(call, store.root));
				if (name == null) continue;
				// A `var` local of the scope is destroyed with it, so what it holds does not outlive the scope.
				if (!name.isMe && name.define is VarDefine local && local.isVar() && free.declares(local)) continue;
				var chain = describe(call.funcDefine, store.root);
				throw new Compiler.Error($"`{name.token.toText()}` outlives this `free` scope, and {chain}. A borrow taken in the scope may refer to an instance the scope destroys; pass a `var` local of the scope: {call.openToken.toError()}" + Compiler.guide("ref"));
			}
		}

		foreach (var child in ElementBorrowAnalysis.children(node))
		{
			if (child is CodeScope scope) check(scope, free);
			else check((Node)child, free);
		}
	}
}

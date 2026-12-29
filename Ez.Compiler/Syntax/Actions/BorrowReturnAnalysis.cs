namespace Ez;

using System.Collections.Generic;

// A borrow of a local does not survive the return of its function. `ReturnAction` rejects `return local` in a function
// whose result is a borrow. This follows the borrow through calls and tuples: one fact per function, "the result may
// carry a borrow of this parameter (or `me`)", solved over the calls. With it, `return same(local)` and
// `return View(local)` are seen for what they are.
internal static class BorrowReturnAnalysis
{
	private const int meRoot = -1;

	// Stands for `me` in a list of sources.
	private sealed class MeSource { }
	private static readonly MeSource meSource = new();

	private sealed class Facts
	{
		public readonly HashSet<int> carries = new();
		public readonly List<ReturnAction> returns = new();
	}

	private static readonly Dictionary<FuncDefine, Facts> facts = new();

	internal static void resolve(List<FuncDefine> functions)
	{
		facts.Clear();
		foreach (var function in functions)
		{
			if (function.keyToken.kind != Token.Kind.FuncKeyword || !carriesBorrow(function.returnDefine)) continue;
			var found = new Facts();
			facts[function] = found;
			collect((CodeScope)function.definition!, found);
		}

		bool changed;
		do
		{
			changed = false;
			foreach (var entry in facts)
			{
				var function = entry.Key;
				foreach (var action in entry.Value.returns)
				{
					var sources = new List<object>();
					addSources(action.result!, sources, 0, isMoved(function));
					foreach (var source in sources)
					{
						var root = rootOf(function, source);
						if (root != null && entry.Value.carries.Add(root.Value)) changed = true;
					}
				}
			}
		} while (changed);

		foreach (var entry in facts)
		{
			foreach (var action in entry.Value.returns)
			{
				var sources = new List<object>();
				addSources(action.result!, sources, 0, isMoved(entry.Key));
				foreach (var source in sources)
				{
					if (source is not DataDefine data || !diesAtReturn(data)) continue;
					var name = data.nameToken.toText();
					var what = data is ParamDefine ? $"the `in` parameter `{name}`" : $"the local `{name}`";
					throw new Compiler.Error($"What is returned here holds a borrow of {what}, which is destroyed when the function returns. Return an owner (`out`), or borrow from something the caller holds: {action.keyToken.toError()}" + Compiler.guide("out"));
				}
			}
		}
	}

	// True when a value of this binding's type can hold a borrow: an unmarked or `ref` result of a type that is
	// passed by reference, or a `tuple` with a `ref` field.
	private static bool carriesBorrow(DataDefine? define)
	{
		if (define == null) return false;
		var type = define.getTypeName();
		if (type == null || type.isWeak() || type.hasPointerMarks()) return false;
		var typeDefine = type.getTypeDefine();
		var actual = typeDefine?.getTypeDefine() ?? typeDefine;
		if (actual == null || actual is GenericDefine) return false;
		if (FreeScope.carriesBorrow(type)) return true;
		if (define.isOut()) return false;
		return define.isRef() || actual.isPointerWhenPassed();
	}

	// An `out` result is moved to the caller: its own storage is not borrowed, only what it carries matters.
	private static bool isMoved(FuncDefine function)
	{
		return function.returnDefine != null && function.returnDefine.isOut();
	}

	private static bool diesAtReturn(DataDefine data)
	{
		if (data is ParamDefine parameter) return parameter.isIn();
		if (data is not VarDefine local || !local.isLocal() || local.isCompilerGenerated) return false;
		return true;
	}

	private static int? rootOf(FuncDefine function, object source)
	{
		if (source is MeSource) return function.meToken != null ? meRoot : null;
		if (source is ParamDefine parameter && function.parameters != null && !parameter.isIn())
		{
			for (var i = 0; i < function.parameters.Length; ++i)
				if (function.parameters[i] == parameter) return i;
		}
		return null;
	}

	private static void collect(CodeScope scope, Facts found)
	{
		foreach (var node in scope.nodes) collect(node, found);
	}

	private static void collect(Node? node, Facts found)
	{
		if (node == null) return;
		if (node is ReturnAction { isYield: false, result: not null } action && !action.keyToken.isGenerated()) found.returns.Add(action);
		foreach (var child in ElementBorrowAnalysis.children(node))
		{
			if (child is CodeScope scope) collect(scope, found);
			else collect((Node)child, found);
		}
	}

	// The storage a value may borrow from: locals, parameters and `me`.
	// `carried`: the value itself is moved or copied, so only the borrows it holds count, not its own storage.
	private static void addSources(Node node, List<object> sources, int depth, bool carried = false)
	{
		if (depth > 12) return;
		node = TakeAction.unwrapParentheses(node);
		switch (node)
		{
			case FailHandler failHandler:
				addSources(failHandler.node, sources, depth + 1, carried);
				return;

			case FaultHandler faultHandler:
				addSources(faultHandler.node, sources, depth + 1, carried);
				return;

			case TypeName:
				return;

			case Name name:
				if (name.isMe)
				{
					if (!sources.Contains(meSource)) sources.Add(meSource);
					return;
				}
				if (name.define is ParamDefine parameter)
				{
					// What an `in` parameter carries came from the caller and outlives the call.
					if (carried && parameter.isIn()) return;
					if (!sources.Contains(parameter)) sources.Add(parameter);
					return;
				}
				if (name.define is not VarDefine local || !local.isLocal()) return;
				if (local.isIteratorBinding || local.isAllBinding) return;
				var type = local.getTypeName();
				if (type != null && (type.isWeak() || type.hasPointerMarks())) return;
				// A local that is itself a borrow refers to what it was set from.
				if (local.isRef())
				{
					if (local.assignment != null) addSources(local.assignment.node, sources, depth + 1, carried);
					return;
				}
				if (carried)
				{
					// A local that holds borrows carries what it was built from.
					if (FreeScope.carriesBorrow(type) && local.assignment != null) addSources(local.assignment.node, sources, depth + 1, true);
					return;
				}
				if (!sources.Contains(local)) sources.Add(local);
				return;

			case DotOperator dot:
				if (dot.nodeB is Call memberCall)
				{
					addSources(memberCall, sources, depth + 1);
					return;
				}
				// A weak field is checked where it is used, and a raw pointer is not tracked.
				var throughRef = false;
				if (dot.nodeB is Name { define: DataDefine member })
				{
					var memberType = member.getTypeName();
					if (memberType != null && (memberType.isWeak() || memberType.hasPointerMarks())) return;
					// A `ref` field refers to storage its holder does not own: only what the holder carries counts.
					throughRef = member.isRef();
				}
				if (dot.nodeA.isTypeName()) return;
				addSources(dot.nodeA, sources, depth + 1, carried || throughRef);
				return;

			case Bracket { indexCall: not null } indexed:
				addSources(indexed.indexCall, sources, depth + 1);
				return;

			case Call call:
				addCallSources(call, sources, depth);
				return;
		}
	}

	private static void addCallSources(Call call, List<object> sources, int depth)
	{
		var callee = call.funcDefine;
		if (callee == null) return;

		// A constructor of a `tuple` with `ref` fields: what it is given may end up in those fields.
		if (callee.keyToken.kind == Token.Kind.InitKeyword)
		{
			var built = callee.ownDefine as TypeDefine;
			var builtType = built?.getTypeName();
			if (builtType == null || !FreeScope.carriesBorrow(builtType) || call.arguments == null || callee.parameters == null) return;
			for (var i = 0; i < call.arguments.Length && i < callee.parameters.Length; ++i)
			{
				if (callee.parameters[i].isIn()) continue; // Taken over, not borrowed.
				if (!isReference(callee.parameters[i])) continue;
				addSources(call.arguments[i], sources, depth + 1);
			}
			return;
		}

		if (!carriesBorrow(callee.returnDefine)) return;

		var receiver = call.node.findMeNode();
		if (facts.TryGetValue(callee, out var known))
		{
			foreach (var root in known.carries)
			{
				if (root == meRoot)
				{
					if (receiver != null) addSources(receiver, sources, depth + 1);
				}
				else if (call.arguments != null && root < call.arguments.Length)
				{
					addSources(call.arguments[root], sources, depth + 1);
				}
			}
			return;
		}

		// A function the analysis has no body for: its result may borrow from anything it was given by reference.
		if (receiver != null) addSources(receiver, sources, depth + 1);
		if (call.arguments == null || callee.parameters == null) return;
		for (var i = 0; i < call.arguments.Length && i < callee.parameters.Length; ++i)
		{
			if (callee.parameters[i].isIn() || !isReference(callee.parameters[i])) continue;
			addSources(call.arguments[i], sources, depth + 1);
		}
	}

	// A parameter that receives a reference to the caller's storage.
	private static bool isReference(ParamDefine parameter)
	{
		var type = parameter.getTypeName();
		if (type == null || type.isWeak() || type.hasPointerMarks()) return false;
		var define = type.getTypeDefine();
		var actual = define?.getTypeDefine() ?? define;
		if (actual == null) return false;
		return parameter.isRef() || actual.isPointerWhenPassed() || actual is GenericDefine;
	}
}

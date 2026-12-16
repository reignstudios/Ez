namespace Ez;

using System.Collections.Generic;

// Infers which functions may `fail`, then checks that every call that may fail is covered by a `!?` handler.
// A function may fail when its body holds a `fail`. An alias may fail when its target does.
internal static class EffectAnalysis
{
	private sealed class Handler
	{
		public FailHandler node = null!;
		public readonly List<Call> calls = new(); // The calls on its left side.
	}

	private sealed class Facts
	{
		public bool mayFail;
		public Token cause; // The `fail`, or the call an alias forwards.
		public readonly List<Call> openCalls = new(); // Calls no handler covers.
		public readonly List<Handler> handlers = new();
	}

	private static readonly Dictionary<FuncDefine, Facts> functions = new();
	private static readonly HashSet<FuncDefine> escaped = new();

	internal static void begin()
	{
		functions.Clear();
		escaped.Clear();
	}

	internal static void registerFunction(FuncDefine function)
	{
		if (function.definition is not CodeScope) return;
		functions.TryAdd(function, new Facts());
	}

	// The function is used as a value instead of being called.
	internal static void recordFunctionEscape(FuncDefine function)
	{
		escaped.Add(function);
	}

	internal static bool mayFail(FuncDefine? function)
	{
		return function != null && functions.TryGetValue(function, out var facts) && facts.mayFail;
	}

	internal static void resolve()
	{
		foreach (var entry in functions)
		{
			walkScope((CodeScope)entry.Key.definition!, entry.Value, null);
		}

		bool changed;
		do
		{
			changed = false;
			foreach (var entry in functions)
			{
				var facts = entry.Value;
				if (facts.mayFail || !isForwardingAlias(entry.Key)) continue;
				foreach (var call in facts.openCalls)
				{
					if (!mayFail(call.funcDefine)) continue;
					facts.mayFail = true;
					facts.cause = call.openToken;
					changed = true;
					break;
				}
			}
		} while (changed);

		foreach (var entry in functions)
		{
			var function = entry.Key;
			var facts = entry.Value;
			if (facts.mayFail) validatePlacement(function, facts);

			if (!isForwardingAlias(function))
			{
				foreach (var call in facts.openCalls)
				{
					if (!mayFail(call.funcDefine)) continue;
					throw new Compiler.Error($"This call may fail and must be handled with `!?` ({describe(call.funcDefine!)}): {call.openToken.toError()}");
				}
			}

			foreach (var handler in facts.handlers) validateHandler(handler);
		}
	}

	private static bool isForwardingAlias(FuncDefine function)
	{
		return function.isAlias && function.keyToken.kind == Token.Kind.FuncKeyword;
	}

	private static string describe(FuncDefine callee)
	{
		var facts = functions[callee];
		return $"`{callee.nameToken.toText()}` may fail because of {facts.cause.toError()}";
	}

	private static void validatePlacement(FuncDefine function, Facts facts)
	{
		var where = facts.cause.toError();
		switch (function.keyToken.kind)
		{
			case Token.Kind.FuncKeyword:
				if (function.nameToken.kind != Token.Kind.LowerCaseWord)
					throw new Compiler.Error($"An operator must be total; it cannot `fail`: {where}");
				break;
			case Token.Kind.IterKeyword:
				throw new Compiler.Error($"An iterator must be total; it cannot `fail`: {where}");
			case Token.Kind.FiniKeyword:
				throw new Compiler.Error($"A `fini` must be total; it cannot `fail`: {where}");
			case Token.Kind.InitKeyword:
				if (function.ownDefine is Module)
					throw new Compiler.Error($"A `fail` cannot escape the entry point: {where}");
				throw new Compiler.Error($"A fallible `init` is not supported yet: {where}");
			default:
				throw new Compiler.Error($"`fail` is not allowed here: {where}");
		}

		if (escaped.Contains(function))
			throw new Compiler.Error($"A function that may fail cannot be used as a value yet: {function.nameToken.toError()}");
	}

	private static void validateHandler(Handler handler)
	{
		var node = handler.node;
		var covers = false;
		foreach (var call in handler.calls)
		{
			if (mayFail(call.funcDefine)) covers = true;
		}
		if (!covers)
			throw new Compiler.Error($"`!?` has no call that may fail on its left: {node.token.toError()}");

		if (node.block != null)
		{
			if ((ReturnFlow.analyze(node.block) & ReturnFlow.Exit.Next) != 0)
				throw new Compiler.Error($"A `!?` block must end the path with `return`, `break`, `fail` or `fatal`: {node.token.toError()}");
		}
		else if (!FailHandler.isExit(node.handler!) && node.node.getTypeName() == null)
		{
			throw new Compiler.Error($"A `!?` fallback value needs a left side with a result: {node.token.toError()}");
		}
	}

	private static void walkScope(CodeScope scope, Facts facts, Handler? cover)
	{
		foreach (var node in scope.nodes) walk(node, facts, cover);
	}

	// `cover` is the innermost handler whose left side holds `node`.
	private static void walk(Node? node, Facts facts, Handler? cover)
	{
		switch (node)
		{
			case FailAction fail:
				if (!facts.mayFail)
				{
					facts.mayFail = true;
					facts.cause = fail.keyToken;
				}
				break;

			case FailHandler failHandler:
				var handler = new Handler();
				handler.node = failHandler;
				facts.handlers.Add(handler);
				walk(failHandler.node, facts, handler);
				walk(failHandler.handler, facts, cover);
				if (failHandler.block != null) walkScope(failHandler.block, facts, cover);
				break;

			case BranchAction branch:
				walk(branch.condition, facts, cover);
				walkScope(branch.definition, facts, cover);
				break;
			case ForAction loop:
				walk(loop.condition, facts, cover);
				walkScope(loop.definition, facts, cover);
				break;
			case AllAction all:
				walkScope(all.definition, facts, cover);
				break;

			case VarDefine variable:
				walk(variable.assignment?.node, facts, cover);
				break;
			case ReturnAction ret:
				walk(ret.result, facts, cover);
				break;
			case FreeAction free:
				walk(free.node, facts, cover);
				break;
			case TakeAction take:
				walk(take.node, facts, cover);
				break;
			case CopyAction copy:
				walk(copy.node, facts, cover);
				break;

			case Parentheses paren:
				walk(paren.node, facts, cover);
				break;
			case Bracket bracket:
				walk(bracket.node, facts, cover);
				if (bracket.arguments != null)
				{
					foreach (var argument in bracket.arguments) walk(argument, facts, cover);
				}
				if (bracket is Call call) recordCall(call, facts, cover);
				break;

			case UnaryOperator unary:
				walk(unary.node, facts, cover);
				break;
			case BinaryOperator binary:
				walk(binary.nodeA, facts, cover);
				walk(binary.nodeB, facts, cover);
				break;
			case DotOperator dot:
				walk(dot.nodeA, facts, cover);
				walk(dot.nodeB, facts, cover);
				if (dot.implicitInitializer != null) recordCall(dot.implicitInitializer, facts, cover);
				break;
			case Name name:
				if (name.implicitInitializer != null) recordCall(name.implicitInitializer, facts, cover);
				break;
		}
	}

	private static void recordCall(Call call, Facts facts, Handler? cover)
	{
		if (cover != null) cover.calls.Add(call);
		else facts.openCalls.Add(call);
	}
}

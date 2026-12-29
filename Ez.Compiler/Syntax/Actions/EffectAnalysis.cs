namespace Ez;

using System.Collections.Generic;

// Infers which functions may `fail` or `fault`, then checks the handlers.
// A function may fail when its body holds a `fail`. An alias may fail when its target does.
// A function may fault when its body holds a `fault`, or calls a function that may fault outside a catch-all `!!`.
internal static class EffectAnalysis
{
	private sealed class Handler
	{
		public FailHandler node = null!;
		public readonly List<Call> calls = new(); // The calls on its left side.
	}

	private sealed class FaultCover
	{
		public FaultHandler node = null!;
		public FaultCover? outer; // The handler whose left side holds this one.
		public FaultCover? blockCover; // The handler that covers this one's own handler code.
		public readonly List<Call> calls = new(); // The calls on its left side.
	}

	private sealed class Facts
	{
		public bool mayFail;
		public Token cause; // The `fail`, or the call an alias forwards.
		public readonly List<Call> openCalls = new(); // Calls no `!?` covers.
		public readonly List<Handler> handlers = new();

		public bool mayFault;
		public Token faultCause; // The `fault`, or the call whose fault passes through.
		public readonly List<Call> openFaultCalls = new(); // Calls no catch-all `!!` covers.
		public readonly List<FaultCover> faultHandlers = new();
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

	// Every function with a body.
	internal static IEnumerable<FuncDefine> registered()
	{
		return functions.Keys;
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

	internal static bool mayFault(FuncDefine? function)
	{
		return function != null && functions.TryGetValue(function, out var facts) && facts.mayFault;
	}

	internal static void resolve()
	{
		foreach (var entry in functions)
		{
			walkScope((CodeScope)entry.Key.definition!, entry.Value, null, null);
		}

		bool changed;
		do
		{
			changed = false;
			foreach (var entry in functions)
			{
				var facts = entry.Value;
				if (!facts.mayFail && isForwardingAlias(entry.Key))
				{
					foreach (var call in facts.openCalls)
					{
						if (!mayFail(call.funcDefine)) continue;
						facts.mayFail = true;
						facts.cause = call.openToken;
						changed = true;
						break;
					}
				}

				if (!facts.mayFault)
				{
					foreach (var call in facts.openFaultCalls)
					{
						if (!mayFault(call.funcDefine)) continue;
						facts.mayFault = true;
						facts.faultCause = call.openToken;
						changed = true;
						break;
					}
				}
			}
		} while (changed);

		foreach (var entry in functions)
		{
			var function = entry.Key;
			var facts = entry.Value;
			if (facts.mayFail) validatePlacement(function, "fail", facts.cause.toError());
			if (facts.mayFault) validatePlacement(function, "fault", facts.faultCause.toError());

			if (!isForwardingAlias(function))
			{
				foreach (var call in facts.openCalls)
				{
					if (!mayFail(call.funcDefine)) continue;
					throw new Compiler.Error($"This call may fail and must be handled with `!?` ({describe(call.funcDefine!)}): {call.openToken.toError()}" + Compiler.guide("handleFail"));
				}
			}

			foreach (var handler in facts.handlers) validateHandler(handler);
			foreach (var handler in facts.faultHandlers) validateFaultHandler(handler);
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

	private static void validatePlacement(FuncDefine function, string effect, string where)
	{
		switch (function.keyToken.kind)
		{
			case Token.Kind.FuncKeyword:
				if (function.nameToken.kind != Token.Kind.LowerCaseWord)
					throw new Compiler.Error($"An operator must be total; it cannot `{effect}`: {where}" + Compiler.guide("totality"));
				break;
			case Token.Kind.IterKeyword:
				throw new Compiler.Error($"An iterator must be total; it cannot `{effect}`: {where}" + Compiler.guide("totality"));
			case Token.Kind.FiniKeyword:
				throw new Compiler.Error($"A `fini` must be total; it cannot `{effect}`: {where}" + Compiler.guide("fini"));
			case Token.Kind.InitKeyword:
				if (function.ownDefine is Module)
				{
					if (effect == "fault") break; // Reported by the entry point at run time.
					throw new Compiler.Error($"A `fail` cannot escape the entry point: {where}" + Compiler.guide("fail"));
				}
				if (function.ownDefine is TypeDefine initOwner && !function.isAlias &&
					(initOwner.isTuple() || initOwner.isAspect() || initOwner.keyToken.kind == Token.Kind.PieceKeyword))
					break;
				if (function.ownDefine is TypeDefine heapOwner && !function.isAlias &&
					(heapOwner.isObject() || heapOwner.isError() || (heapOwner.isEntity() && heapOwner != Compiler.ezType_Entity) || (heapOwner.isMemory() && heapOwner != Compiler.ezType_Memory)))
					break;
				throw new Compiler.Error($"A fallible `init` is not supported yet for this kind of type: {where}");
			default:
				throw new Compiler.Error($"`{effect}` is not allowed here: {where}" + Compiler.guide("totality"));
		}

		if (escaped.Contains(function))
			throw new Compiler.Error($"A function that may {effect} cannot be used as a value yet: {function.nameToken.toError()}" + Compiler.guide("totality"));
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
			throw new Compiler.Error($"`!?` has no call that may fail on its left: {node.token.toError()}" + Compiler.guide("handleFail"));

		if (node.block != null)
		{
			if ((ReturnFlow.analyze(node.block) & ReturnFlow.Exit.Next) != 0)
				throw new Compiler.Error($"A `!?` block must end the path with `return`, `break`, `fail`, `fault` or `fatal`: {node.token.toError()}" + Compiler.guide("handleFail"));
		}
		else if (!FailHandler.isExit(node.handler!) && node.node.getTypeName() == null)
		{
			throw new Compiler.Error($"A `!?` fallback value needs a left side with a result: {node.token.toError()}" + Compiler.guide("handleFail"));
		}
	}

	private static void validateFaultHandler(FaultCover handler)
	{
		var node = handler.node;
		var covers = false;
		foreach (var call in handler.calls)
		{
			if (mayFault(call.funcDefine)) covers = true;
		}
		if (!covers)
			throw new Compiler.Error($"`!!` has no call that may fault on its left: {node.token.toError()}" + Compiler.guide("handleFault"));

		if (node.node is FaultHandler earlier && earlier.isCatchAll())
			throw new Compiler.Error($"A catch-all `!!` must come last: {earlier.token.toError()}" + Compiler.guide("handleFault"));

		if (!node.isStatement && node.block != null && (ReturnFlow.analyze(node.block) & ReturnFlow.Exit.Next) != 0)
			throw new Compiler.Error($"A `!!` block in a value position must end the path with `return`, `break`, `fail`, `fault` or `fatal`: {node.token.toError()}" + Compiler.guide("handleFault"));
	}

	// A handler chain used as a statement may fall through.
	private static void markStatement(Node node)
	{
		while (true)
		{
			if (node is FaultHandler faultHandler)
			{
				faultHandler.isStatement = true;
				node = faultHandler.node;
			}
			else if (node is FailHandler failHandler) node = failHandler.node;
			else return;
		}
	}

	private static void walkScope(CodeScope scope, Facts facts, Handler? cover, FaultCover? faultCover)
	{
		foreach (var node in scope.nodes)
		{
			markStatement(node);
			walk(node, facts, cover, faultCover);
		}
	}

	// `cover` is the innermost `!?` whose left side holds `node`; `faultCover` is the innermost `!!`.
	private static void walk(Node? node, Facts facts, Handler? cover, FaultCover? faultCover)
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

			case FaultAction fault:
				walk(fault.value, facts, cover, faultCover);
				if (!facts.mayFault)
				{
					facts.mayFault = true;
					facts.faultCause = fault.keyToken;
				}
				break;

			case FailHandler failHandler:
				var handler = new Handler();
				handler.node = failHandler;
				facts.handlers.Add(handler);
				walk(failHandler.node, facts, handler, faultCover);
				walk(failHandler.handler, facts, cover, faultCover);
				if (failHandler.block != null) walkScope(failHandler.block, facts, cover, faultCover);
				break;

			case FaultHandler faultHandler:
				// The clauses of one chain do not cover each other's handlers.
				var blockCover = faultCover;
				if (faultCover != null && faultCover.node.node == faultHandler) blockCover = faultCover.blockCover;
				var inner = new FaultCover();
				inner.node = faultHandler;
				inner.outer = faultCover;
				inner.blockCover = blockCover;
				facts.faultHandlers.Add(inner);
				walk(faultHandler.node, facts, cover, inner);
				walk(faultHandler.handler, facts, cover, blockCover);
				if (faultHandler.block != null) walkScope(faultHandler.block, facts, cover, blockCover);
				break;

			case BranchAction branch:
				walk(branch.condition, facts, cover, faultCover);
				walkScope(branch.definition, facts, cover, faultCover);
				break;
			case MatchAction match:
				walk(match.value, facts, cover, faultCover);
				foreach (var matchCase in match.cases) walkScope(matchCase.definition, facts, cover, faultCover);
				break;
			case ForAction loop:
				walk(loop.condition, facts, cover, faultCover);
				walkScope(loop.definition, facts, cover, faultCover);
				break;
			case AllAction all:
				walkScope(all.definition, facts, cover, faultCover);
				break;

			case VarDefine variable:
				walk(variable.assignment?.node, facts, cover, faultCover);
				break;
			case ReturnAction ret:
				walk(ret.result, facts, cover, faultCover);
				break;
			case FreeAction free:
				walk(free.node, facts, cover, faultCover);
				break;
			case TakeAction take:
				walk(take.node, facts, cover, faultCover);
				break;
			case CopyAction copy:
				walk(copy.node, facts, cover, faultCover);
				break;

			case Parentheses paren:
				walk(paren.node, facts, cover, faultCover);
				break;
			case Bracket { indexCall: not null } indexed:
				walk(indexed.indexCall, facts, cover, faultCover);
				break;
			case Bracket bracket:
				walk(bracket.node, facts, cover, faultCover);
				if (bracket.arguments != null)
				{
					foreach (var argument in bracket.arguments) walk(argument, facts, cover, faultCover);
				}
				if (bracket is Call call) recordCall(call, facts, cover, faultCover);
				break;

			case UnaryOperator unary:
				walk(unary.node, facts, cover, faultCover);
				break;
			case BinaryOperator binary:
				walk(binary.nodeA, facts, cover, faultCover);
				walk(binary.nodeB, facts, cover, faultCover);
				break;
			case DotOperator dot:
				walk(dot.nodeA, facts, cover, faultCover);
				walk(dot.nodeB, facts, cover, faultCover);
				if (dot.implicitInitializer != null) recordCall(dot.implicitInitializer, facts, cover, faultCover);
				break;
			case Name name:
				if (name.implicitInitializer != null) recordCall(name.implicitInitializer, facts, cover, faultCover);
				break;
		}
	}

	private static void recordCall(Call call, Facts facts, Handler? cover, FaultCover? faultCover)
	{
		if (cover != null) cover.calls.Add(call);
		else facts.openCalls.Add(call);

		var caught = false;
		for (var current = faultCover; current != null; current = current.outer)
		{
			current.calls.Add(call);
			if (current.node.isCatchAll()) caught = true;
		}
		if (!caught) facts.openFaultCalls.Add(call);
	}
}

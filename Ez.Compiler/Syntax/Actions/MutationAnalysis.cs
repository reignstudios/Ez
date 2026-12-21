namespace Ez;

using System.Collections.Generic;

// Infers which methods change their receiver, then rejects calls to them on `const` or temporary receivers.
// A method is mutating when it assigns to `me` (or storage inside `me`) or calls a mutating method on it.
// Operators are exempt: they are invoked on a copy of their receiver.
internal static class MutationAnalysis
{
	private sealed class MethodFacts
	{
		public bool isMutating;
		public readonly List<FuncDefine> receiverCalls = new();
	}

	private static readonly Dictionary<FuncDefine, MethodFacts> methods = new();
	private static readonly List<Call> calls = new();

	internal static void begin()
	{
		methods.Clear();
		calls.Clear();
	}

	internal static void registerFunction(FuncDefine function)
	{
		if (function.meToken == null || function.keyToken.kind != Token.Kind.FuncKeyword) return;
		if (function.ownDefine is not TypeDefine || function.definition is not CodeScope) return;
		methods.TryAdd(function, new MethodFacts());
	}

	internal static void recordCall(Call call)
	{
		calls.Add(call);
	}

	internal static bool isMutating(FuncDefine function)
	{
		return methods.TryGetValue(function, out var facts) && facts.isMutating;
	}

	internal static void resolve()
	{
		foreach (var entry in methods)
		{
			walkScope((CodeScope)entry.Key.definition!, entry.Value);
		}

		bool changed;
		do
		{
			changed = false;
			foreach (var facts in methods.Values)
			{
				if (facts.isMutating) continue;
				foreach (var callee in facts.receiverCalls)
				{
					if (!isMutating(callee)) continue;
					facts.isMutating = true;
					changed = true;
					break;
				}
			}
		} while (changed);

		foreach (var call in calls)
		{
			if (call.openToken.line < 0 || call.funcDefine == null || !isMutating(call.funcDefine)) continue;
			var receiver = call.node.findMeNode();
			if (receiver == null) continue;

			if (BinaryOperator.isConstTarget(receiver))
				throw new Compiler.Error($"Cannot call a mutating method on a `const` binding: {call.openToken.toError()}");

			var owner = (TypeDefine)call.funcDefine.ownDefine!;
			if (!owner.isPointerWhenMember() && isTemporary(receiver))
				throw new Compiler.Error($"Cannot call a mutating method on a temporary value: {call.openToken.toError()}");
		}
	}

	private static bool isTemporary(Node receiver)
	{
		receiver = TakeAction.unwrapParentheses(receiver);
		if (receiver is Name { isMe: true }) return false;
		return !receiver.hasMemoryAddress();
	}

	// True when `node` names `me` or storage held inline inside it.
	private static bool isInsideMe(Node node)
	{
		node = TakeAction.unwrapParentheses(node);
		if (node is Name name) return name.isMe;
		if (node is not DotOperator dot) return false;

		// A member reached through a reference is other storage.
		var ownerType = dot.nodeA.getTypeName();
		if (ownerType != null && TakeAction.unwrapParentheses(dot.nodeA) is not Name { isMe: true })
		{
			if (ownerType.isWeak() || ownerType.hasPointerMarks()) return false;
			var ownerDefine = ownerType.getTypeDefine();
			ownerDefine = ownerDefine?.getTypeDefine() ?? ownerDefine;
			if (ownerDefine != null && ownerDefine.isPointerWhenMember()) return false;
		}
		return isInsideMe(dot.nodeA);
	}

	private static bool isAssignment(Token.Kind kind)
	{
		switch (kind)
		{
			case Token.Kind.EqualOperator:
			case Token.Kind.PlusEqualOperator:
			case Token.Kind.MinusEqualOperator:
			case Token.Kind.MultiplyEqualOperator:
			case Token.Kind.DivideEqualOperator:
			case Token.Kind.ModuloEqualOperator:
				return true;
		}
		return false;
	}

	private static void walkScope(CodeScope scope, MethodFacts facts)
	{
		foreach (var node in scope.nodes) walk(node, facts);
	}

	private static void walk(Node? node, MethodFacts facts)
	{
		switch (node)
		{
			case BranchAction branch:
				walk(branch.condition, facts);
				walkScope(branch.definition, facts);
				break;
			case MatchAction match:
				walk(match.value, facts);
				foreach (var matchCase in match.cases) walkScope(matchCase.definition, facts);
				break;
			case ForAction loop:
				walk(loop.condition, facts);
				walkScope(loop.definition, facts);
				break;
			case AllAction all:
				walkScope(all.definition, facts);
				break;

			case VarDefine variable:
				walk(variable.assignment?.node, facts);
				break;
			case ReturnAction ret:
				walk(ret.result, facts);
				break;
			case FreeAction free:
				walk(free.node, facts);
				break;
			case TakeAction take:
				walk(take.node, facts);
				break;
			case CopyAction copy:
				walk(copy.node, facts);
				break;

			case FaultAction fault:
				walk(fault.value, facts);
				break;

			case FaultHandler faultHandler:
				walk(faultHandler.node, facts);
				walk(faultHandler.handler, facts);
				if (faultHandler.block != null) walkScope(faultHandler.block, facts);
				break;

			case FailHandler failHandler:
				walk(failHandler.node, facts);
				walk(failHandler.handler, facts);
				if (failHandler.block != null) walkScope(failHandler.block, facts);
				break;

			case Parentheses paren:
				walk(paren.node, facts);
				break;
			case Bracket { indexCall: not null } indexed:
				walk(indexed.indexCall, facts);
				break;
			case Bracket bracket:
				walk(bracket.node, facts);
				if (bracket.arguments != null)
				{
					foreach (var argument in bracket.arguments) walk(argument, facts);
				}
				if (bracket is Call { funcDefine: not null } call)
				{
					var receiver = call.node.findMeNode();
					if (receiver != null && isInsideMe(receiver)) facts.receiverCalls.Add(call.funcDefine);
				}
				break;

			case UnaryOperator unary:
				walk(unary.node, facts);
				break;
			case BinaryOperator binary:
				walk(binary.nodeA, facts);
				walk(binary.nodeB, facts);
				if (isAssignment(binary.token.kind) && isInsideMe(binary.nodeA)) facts.isMutating = true;
				break;
			case DotOperator dot:
				walk(dot.nodeA, facts);
				walk(dot.nodeB, facts);
				break;
		}
	}
}

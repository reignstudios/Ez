namespace Ez;

using System.Collections.Generic;

// Infers which methods change their receiver, then rejects calls to them on `const` or temporary receivers.
// A method is mutating when it assigns to `me` (or storage inside `me`) or calls a mutating method on it.
// Operators are exempt: they are invoked on a copy of their receiver.
internal static class MutationAnalysis
{
	// What a function does to one of its bindings: `me`, or a parameter that borrows inline storage.
	private sealed class BindingFacts
	{
		public bool isMutated;
		public readonly List<FuncDefine> receiverCalls = new(); // Called with the binding as the receiver.
		public readonly List<(FuncDefine callee, int index)> argumentPasses = new(); // Passed as a borrowed argument.
	}

	private sealed class MethodFacts
	{
		public bool hasReceiver;
		public readonly BindingFacts receiver = new();
		public readonly Dictionary<ParamDefine, BindingFacts> parameters = new();
		public bool isMutating => this.receiver.isMutated;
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
		if (function.definition is not CodeScope) return;
		var facts = new MethodFacts();
		facts.hasReceiver = function.meToken != null && function.keyToken.kind == Token.Kind.FuncKeyword && function.ownDefine is TypeDefine;
		if (function.parameters != null)
		{
			foreach (var parameter in function.parameters)
			{
				if (parameter.isSpecializationParameter || parameter is VarArgsParamDefine) continue;
				if (borrowsInline(parameter)) facts.parameters[parameter] = new BindingFacts();
			}
		}
		if (!facts.hasReceiver && facts.parameters.Count == 0) return;
		methods.TryAdd(function, facts);
	}

	// A parameter that refers to inline storage of the caller: writing inside it writes the argument.
	private static bool borrowsInline(ParamDefine parameter)
	{
		var type = parameter.getTypeName();
		if (type == null || type.hasPointerMarks() || type.isWeak() || type.isConst()) return false;
		return parameter.isIndirectRef(type);
	}

	internal static void recordCall(Call call)
	{
		calls.Add(call);
	}

	internal static bool isMutating(FuncDefine function)
	{
		// A function of a trait changes its receiver when an implementation does.
		if (function.ownDefine is TypeDefine trait && trait.isTrait())
		{
			foreach (var target in TraitImpl.implementationsOf(function))
			{
				if (isMutating(target)) return true;
			}
			return false;
		}
		return methods.TryGetValue(function, out var facts) && facts.hasReceiver && facts.isMutating;
	}

	// True when `function` may write the storage its parameter at `index` borrows.
	internal static bool mutatesParameter(FuncDefine function, int index)
	{
		if (function.parameters == null || index >= function.parameters.Length) return false;
		var parameter = function.parameters[index];
		if (parameter.isSpecializationParameter || parameter is VarArgsParamDefine || !borrowsInline(parameter)) return false;
		if (function.ownDefine is TypeDefine trait && trait.isTrait())
		{
			foreach (var target in TraitImpl.implementationsOf(function))
			{
				if (mutatesParameter(target, index)) return true;
			}
			return false;
		}
		// A function without a body, such as a C function, may write through any borrow that is not `const`.
		if (function.definition is not CodeScope) return true;
		return methods.TryGetValue(function, out var facts) && facts.parameters.TryGetValue(parameter, out var binding) && binding.isMutated;
	}

	private static bool propagate(BindingFacts binding)
	{
		if (binding.isMutated) return false;
		foreach (var callee in binding.receiverCalls)
		{
			if (!isMutating(callee)) continue;
			binding.isMutated = true;
			return true;
		}
		foreach (var pass in binding.argumentPasses)
		{
			if (!mutatesParameter(pass.callee, pass.index)) continue;
			binding.isMutated = true;
			return true;
		}
		return false;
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
				if (facts.hasReceiver && propagate(facts.receiver)) changed = true;
				foreach (var binding in facts.parameters.Values)
				{
					if (propagate(binding)) changed = true;
				}
			}
		} while (changed);

		foreach (var call in calls)
		{
			if (call.openToken.line < 0 || call.funcDefine == null || !isMutating(call.funcDefine)) continue;
			var receiver = call.node.findMeNode();
			if (receiver == null) continue;

			if (BinaryOperator.isConstTarget(receiver))
				throw new Compiler.Error($"Cannot call a mutating method on a `const` binding: {call.openToken.toError()}" + Compiler.guide("const"));

			var owner = (TypeDefine)call.funcDefine.ownDefine!;
			if (!owner.isPointerWhenMember() && isTemporary(receiver))
				throw new Compiler.Error($"Cannot call a mutating method on a temporary value: {call.openToken.toError()}");

			// A mutating call on an inline field changes the field.
			if (!owner.isPointerWhenMember()) AccessAnalysis.validateWrite(receiver, call.accessModule, call.openToken, "a mutating function call");
		}

		AccessAnalysis.resolve();
	}

	private static bool isTemporary(Node receiver)
	{
		receiver = TakeAction.unwrapParentheses(receiver);
		if (receiver is Name { isMe: true }) return false;
		return !receiver.hasMemoryAddress();
	}

	// The binding whose inline storage `node` names: `me`, a borrowing parameter, or null for anything else.
	private static BindingFacts? findRoot(Node node, MethodFacts facts)
	{
		node = TakeAction.unwrapParentheses(node);
		if (node is Name name)
		{
			if (name.isMe) return facts.hasReceiver ? facts.receiver : null;
			if (name is not TypeName && name.define is ParamDefine parameter && facts.parameters.TryGetValue(parameter, out var binding)) return binding;
			return null;
		}
		// `r[]` is the storage `r` refers to. What a pointer refers to is other storage.
		if (node is Bracket { isValueOf: true } valueOf) return valueOf.node.getTypeName()?.pointerTokens == null ? findRoot(valueOf.node, facts) : null;
		if (node is not DotOperator dot) return null;

		// A member reached through a reference is other storage.
		var ownerType = dot.nodeA.getTypeName();
		if (ownerType != null && TakeAction.unwrapParentheses(dot.nodeA) is not Name { isMe: true })
		{
			if (ownerType.isWeak() || ownerType.hasPointerMarks()) return null;
			var ownerDefine = ownerType.getTypeDefine();
			ownerDefine = ownerDefine?.getTypeDefine() ?? ownerDefine;
			if (ownerDefine != null && ownerDefine.isPointerWhenMember()) return null;
		}
		return findRoot(dot.nodeA, facts);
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

	// Whether `callee` could write the storage borrowed by its parameter at `index`; settled by `propagate`.
	private static bool mayMutateArgument(FuncDefine callee, int index)
	{
		if (callee.parameters == null || index >= callee.parameters.Length) return false;
		var parameter = callee.parameters[index];
		return !parameter.isSpecializationParameter && parameter is not VarArgsParamDefine && borrowsInline(parameter);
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
				// Taking a field out of a binding changes it. Taking the binding itself moves it.
				if (TakeAction.unwrapParentheses(take.node) is DotOperator && findRoot(take.node, facts) is BindingFacts taken) taken.isMutated = true;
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
					if (receiver != null) findRoot(receiver, facts)?.receiverCalls.Add(call.funcDefine);
					if (call.arguments != null)
					{
						for (int i = 0; i < call.arguments.Length; ++i)
						{
							if (mayMutateArgument(call.funcDefine, i)) findRoot(call.arguments[i], facts)?.argumentPasses.Add((call.funcDefine, i));
						}
					}
				}
				break;

			case UnaryOperator unary:
				walk(unary.node, facts);
				break;
			case BinaryOperator binary:
				walk(binary.nodeA, facts);
				walk(binary.nodeB, facts);
				if (isAssignment(binary.token.kind) && BinaryOperator.findRebound(binary.nodeA) == null) // Re-aiming a `ref` writes nothing.
				{
					var written = findRoot(binary.nodeA, facts);
					if (written != null) written.isMutated = true;
				}
				break;
			case DotOperator dot:
				walk(dot.nodeA, facts);
				walk(dot.nodeB, facts);
				break;
		}
	}
}

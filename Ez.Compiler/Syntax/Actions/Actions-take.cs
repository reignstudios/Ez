namespace Ez;

using System.Collections.Generic;

public class TakeAction : KeyAction
{
	public Node node;
	internal bool isNullingField;

	public TakeAction(
		Module? ownModule,
		KeyDefine? ownDefine,
		CodeScope? ownScope,
		Token keyToken,
		Node node
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		keyToken
	)
	{
		this.node = node;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		this.node.resolveStructure(ownModule, ownScope, null);
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		this.node.resolveStatements(ownModule, ownScope, null, caller);

		var target = unwrapParentheses(this.node);

		if (target is Name targetName && targetName is not TypeName && !targetName.isMe)
		{
			var isLocalOut = targetName.define is VarDefine localVar &&
				localVar.isLocal() &&
				localVar.meToken == null &&
				localVar.isOut();
			var isParamIn = targetName.define is ParamDefine paramDef && paramDef.isIn();

			if (!isLocalOut && !isParamIn)
			{
				throw new Compiler.Error($"`take` on a local or parameter is only valid on `out` variables and `in` parameters: {this.keyToken.toError()}");
			}

			this.isNullingField = false;
			return;
		}

		if (target is DotOperator dotOp &&
			!dotOp.nodeA.isTypeName() &&
			dotOp.nodeB is Name memberName &&
			memberName.define is VarDefine memberVar &&
			memberVar.isMember())
		{
			if (!memberVar.isVar() && !(memberVar.isOut() && memberVar.ownDefine is TypeDefine owner &&
				owner.keyToken.kind == Token.Kind.TupleKeyword))
			{
				throw new Compiler.Error($"`take` on a member field requires an owning `var` field or an `out` tuple field: {this.keyToken.toError()}");
			}

			var fieldTypeName = this.node.getTypeName();
			var fieldTypeDef = this.node.getTypeDefine();
			if (fieldTypeName == null || fieldTypeDef == null)
			{
				throw new Compiler.Error($"Failed to resolve target type of `take`: {this.keyToken.toError()}");
			}

			validateFieldType(fieldTypeName, fieldTypeDef, this.keyToken);

			var actualTypeDef = fieldTypeDef.getTypeDefine() ?? fieldTypeDef;
			if (CopyAction.findEnclosingGenericType(this.ownDefine) is TypeDefine ownerGenericType &&
				CopyAction.containsGenericParameter(fieldTypeName))
			{
				ownerGenericType.registerGenericTakeAction(this);
			}

			if (actualTypeDef is not GenericDefine)
			{
				actualTypeDef.usesMemberTake = true;
				var usedType = ownModule?.addUsedTypeDefine(actualTypeDef);
				if (usedType != null && fieldTypeName.hasConcreteGenericArgs())
				{
					actualTypeDef.findOrAddGenerics(fieldTypeName);
					usedType.findOrAddGenerics(fieldTypeName);
				}
			}

			this.isNullingField = true;
			return;
		}

		throw new Compiler.Error($"`take` is only valid on `out` locals, `in` parameters, or optional (`?`) owned `object` fields: {this.keyToken.toError()}");
	}

	internal static void validateFieldType(TypeName resolvedTypeName, TypeDefine resolvedTypeDef, Token errorToken)
	{
		if (!resolvedTypeName.hasQuestionMark() ||
			resolvedTypeName.isUnowned() ||
			resolvedTypeName.hasPointerMarks())
		{
			throw new Compiler.Error($"`take` on a member field is only valid on optional (`?`) strong-owned `object` fields: {errorToken.toError()}");
		}

		var actualTypeDef = resolvedTypeDef.getTypeDefine() ?? resolvedTypeDef;
		if (actualTypeDef is GenericDefine) return;

		if (actualTypeDef.keyToken.kind != Token.Kind.ObjectKeyword)
		{
			throw new Compiler.Error($"`take` on a member field is only valid on optional (`?`) strong-owned `object` fields: {errorToken.toError()}");
		}
	}

	internal static Node unwrapParentheses(Node expr)
	{
		while (expr is Parentheses paren)
		{
			expr = paren.node;
		}
		return expr;
	}

	private static bool isTakeTrackedBinding(NamedDefine? define, out DataDefine trackedDefine)
	{
		if (define is ParamDefine paramDef && paramDef.isIn())
		{
			trackedDefine = paramDef;
			return true;
		}

		if (define is VarDefine localVar &&
			localVar.isLocal() &&
			localVar.meToken == null &&
			localVar.nameToken.kind != Token.Kind.MeKeyword &&
			localVar.isOut())
		{
			trackedDefine = localVar;
			return true;
		}

		trackedDefine = null!;
		return false;
	}

	internal static void validateFunctionInvalidation(FuncDefine funcDef)
	{
		if (funcDef.definition is not CodeScope codeScope) return;

		var invalidated = new OwnershipState();
		var frame = new ExitFrame(null, false);
		foreach (var param in funcDef.parameters ?? [])
			if (param.isIn()) frame.bindings.Add(param);
		analyzeScope(codeScope, invalidated, null, frame);
	}

	private sealed class OwnershipState
	{
		private readonly HashSet<DataDefine> maybeConsumed = new();
		private readonly HashSet<DataDefine> definitelyHandled = new();

		public OwnershipState() { }
		public OwnershipState(OwnershipState other)
		{
			maybeConsumed.UnionWith(other.maybeConsumed);
			definitelyHandled.UnionWith(other.definitelyHandled);
		}
		public bool Contains(DataDefine binding) => maybeConsumed.Contains(binding);
		public bool isHandled(DataDefine binding) => definitelyHandled.Contains(binding);
		public void markNil(DataDefine binding) => definitelyHandled.Add(binding);
		public void Add(DataDefine binding) { maybeConsumed.Add(binding); definitelyHandled.Add(binding); }
		public void Remove(DataDefine binding) { maybeConsumed.Remove(binding); definitelyHandled.Remove(binding); }
		public bool IsSubsetOf(OwnershipState other) => maybeConsumed.IsSubsetOf(other.maybeConsumed);
		public void merge(OwnershipState other)
		{
			maybeConsumed.UnionWith(other.maybeConsumed);
			definitelyHandled.IntersectWith(other.definitelyHandled);
		}
		public void replace(OwnershipState other)
		{
			maybeConsumed.Clear();
			definitelyHandled.Clear();
			maybeConsumed.UnionWith(other.maybeConsumed);
			definitelyHandled.UnionWith(other.definitelyHandled);
		}
	}

	private sealed class ExitFrame(ExitFrame? outerFrame, bool isLoop, FreeScope? freeScope = null)
	{
		private readonly ExitFrame? parent = outerFrame;
		private readonly bool loop = isLoop;
		public readonly List<DataDefine> bindings = new();

		public VarDefine[] collect(OwnershipState state, bool unwind, bool stopAtLoop, List<(int, FreeScope)>? freeExits = null)
		{
			var frees = new List<VarDefine>();
			for (ExitFrame? frame = this; frame != null; frame = frame.parent)
			{
				for (var i = frame.bindings.Count - 1; i >= 0; --i)
				{
					var binding = frame.bindings[i];
					if (isTakeTrackedBinding(binding, out _) && !state.isHandled(binding))
						throw new Compiler.Error($"Unhandled `{binding.keyToken.toText()}` binding `{binding.nameToken.toText()}` at scope exit; use `take` or `free`: {binding.nameToken.toError()}");
					if (binding is VarDefine local && local.isVar() && local.getTypeName() is TypeName type &&
						!type.isUnowned() && !type.hasPointerMarks() && type.getTypeDefine() is TypeDefine typeDef)
					{
						var actualType = typeDef.getTypeDefine() ?? typeDef;
						if (actualType is GenericDefine || (actualType.keyToken.kind == Token.Kind.ObjectKeyword && !actualType.hasAttribute<ExternAttribute>()))
						{
							local.hasScopeExitCleanup = true;
							frees.Add(local);
							if (actualType.freeFuncDefine is FuncDefine destructor)
							{
								local.ownModule?.addUsedFuncDefine(destructor);
								if (destructor.ownModule != local.ownModule) destructor.isUsedByOtherModules = true;
							}
						}
					}
				}
				if (frame.freeScopeNode is { } exit) freeExits?.Add((frees.Count, exit));
				if (!unwind || (stopAtLoop && frame.loop)) break;
			}
			return frees.ToArray();
		}
		private readonly FreeScope? freeScopeNode = freeScope;
	}

	private static bool analyzeScope(
		CodeScope scope,
		OwnershipState invalidated,
		List<OwnershipState>? loopBreakStates,
		ExitFrame frame
	)
	{
		scope.scopeExitFrees = null;
		var nodes = scope.nodes;
		for (int i = 0; i < nodes.Length; ++i)
		{
			var node = nodes[i];

			if (node is ReturnAction returnAction)
			{
				if (returnAction.result != null)
				{
					analyzeExpr(returnAction.result, invalidated);
				}
				returnAction.freeScopeExits.Clear();
				returnAction.scopeExitFrees = frame.collect(invalidated, true, false, returnAction.freeScopeExits);
				return false;
			}

			if (node is BreakAction breakAction)
			{
				breakAction.freeScopeExits.Clear();
				breakAction.scopeExitFrees = frame.collect(invalidated, true, true, breakAction.freeScopeExits);
				loopBreakStates?.Add(new OwnershipState(invalidated));
				return false;
			}

			if (node is FreeScope freeScope)
			{
				if (!analyzeScope(freeScope.definition, invalidated, loopBreakStates, new ExitFrame(frame, false, freeScope))) return false;
				continue;
			}

			if (node is IfAction ifAction)
			{
				var condState = new OwnershipState(invalidated);
				if (ifAction.condition != null)
				{
					analyzeExpr(ifAction.condition, condState);
				}

				OwnershipState? mergedFallthrough = null;
				void mergeFallthrough(OwnershipState state)
				{
					if (mergedFallthrough == null) mergedFallthrough = state;
					else mergedFallthrough.merge(state);
				}

				var ifBranchState = new OwnershipState(condState);
				refineNilCondition(ifAction.condition, ifBranchState, true);
				refineNilCondition(ifAction.condition, condState, false);
				if (analyzeScope(ifAction.definition, ifBranchState, loopBreakStates, new ExitFrame(frame, false)))
				{
					mergeFallthrough(ifBranchState);
				}

				var hasUnconditionalElse = false;
				while ((i + 1) < nodes.Length && nodes[i + 1] is ElseAction elseAction)
				{
					++i;
					if (elseAction.condition != null)
					{
						analyzeExpr(elseAction.condition, condState);
					}
					else
					{
						hasUnconditionalElse = true;
					}

					var elseBranchState = new OwnershipState(condState);
					refineNilCondition(elseAction.condition, elseBranchState, true);
					refineNilCondition(elseAction.condition, condState, false);
					if (analyzeScope(elseAction.definition, elseBranchState, loopBreakStates, new ExitFrame(frame, false)))
					{
						mergeFallthrough(elseBranchState);
					}
				}

				if (!hasUnconditionalElse)
				{
					mergeFallthrough(condState);
				}

				if (mergedFallthrough == null)
				{
					return false;
				}

				invalidated.replace(mergedFallthrough);
				continue;
			}

			if (node is ForAction forAction)
			{
				if (!analyzeLoop(forAction.condition, forAction.definition, invalidated, frame, forAction.condition != null))
					return false;
				continue;
			}

			if (node is AllAction allAction)
			{
				analyzeLoop(null, allAction.definition, invalidated, frame, true);
				continue;
			}

			if (node is VarDefine varDefine)
			{
				if (varDefine.assignment != null)
				{
					analyzeExpr(varDefine.assignment.node, invalidated);
				}
				invalidated.Remove(varDefine);
				if (varDefine.isLocal() && varDefine.meToken == null && varDefine.nameToken.kind != Token.Kind.MeKeyword)
					frame.bindings.Add(varDefine);
				continue;
			}

			if (node is FuncDefine || node is TypeDefine)
			{
				continue;
			}

			analyzeExpr(node, invalidated);
		}

		scope.scopeExitFrees = frame.collect(invalidated, false, false);
		foreach (var binding in frame.bindings) invalidated.Remove(binding);
		return true;
	}

	private static void refineNilCondition(Node? condition, OwnershipState state, bool conditionIsTrue)
	{
		if (condition == null || unwrapParentheses(condition) is not BinaryOperator comparison) return;
		var kind = comparison.token.kind;
	if (kind != Token.Kind.IsEqualOperator && kind != Token.Kind.NotEqualOperator) return;
		var left = unwrapParentheses(comparison.nodeA);
		var right = unwrapParentheses(comparison.nodeB);
		if (left is Literal { token.kind: Token.Kind.NoneLiteral }) (left, right) = (right, left);
		if (right is not Literal { token.kind: Token.Kind.NoneLiteral } || left is not Name name ||
			!isTakeTrackedBinding(name.define, out var binding) || binding.getTypeName()?.hasQuestionMark() != true) return;
	if (conditionIsTrue == (kind == Token.Kind.IsEqualOperator)) state.markNil(binding);
	}

	private static bool analyzeLoop(
		Node? condition,
		CodeScope bodyScope,
		OwnershipState invalidated,
		ExitFrame parent,
		bool canSkipBody
	)
	{
		var entryState = new OwnershipState(invalidated);
		if (condition != null)
		{
			analyzeExpr(condition, invalidated);
		}

		var breakStates = new List<OwnershipState>();
		var bodyState = new OwnershipState(invalidated);
		var bodyFallsThrough = analyzeScope(bodyScope, bodyState, breakStates, new ExitFrame(parent, true));

		if (bodyFallsThrough && !bodyState.IsSubsetOf(entryState))
		{
			var secondIterState = new OwnershipState(entryState);
			secondIterState.merge(bodyState);
			if (condition != null)
			{
				analyzeExpr(condition, secondIterState);
			}
			analyzeScope(bodyScope, secondIterState, breakStates, new ExitFrame(parent, true));
		}

		if (!canSkipBody)
		{
			if (breakStates.Count == 0) return false;
			invalidated.replace(breakStates[0]);
		}
		else if (bodyFallsThrough)
		{
			invalidated.merge(bodyState);
		}

		foreach (var breakState in breakStates)
		{
			invalidated.merge(breakState);
		}
		return true;
	}

	private static void analyzeExpr(Node expr, OwnershipState invalidated)
	{
		switch (expr)
		{
			case TakeAction takeAction:
			{
				var target = unwrapParentheses(takeAction.node);
				if (target is Name targetName &&
					targetName is not TypeName &&
					isTakeTrackedBinding(targetName.define, out var trackedDef))
				{
					if (invalidated.Contains(trackedDef))
					{
						throw new Compiler.Error($"Cannot use `{targetName.token.toText()}` after ownership was transferred with `take`: {targetName.token.toError()}");
					}
					invalidated.Add(trackedDef);
				}
				else
				{
					analyzeExpr(takeAction.node, invalidated);
				}
				break;
			}

			case CopyAction copyAction:
				analyzeExpr(copyAction.node, invalidated);
				break;

			case FreeAction freeAction:
			{
				var target = unwrapParentheses(freeAction.node);
				if (target is Name targetName &&
					targetName is not TypeName &&
					isTakeTrackedBinding(targetName.define, out var trackedDef))
				{
					if (invalidated.Contains(trackedDef))
					{
						throw new Compiler.Error($"Cannot use `{targetName.token.toText()}` after ownership was transferred or freed: {targetName.token.toError()}");
					}
					invalidated.Add(trackedDef);
				}
				else
				{
					analyzeExpr(freeAction.node, invalidated);
				}
				break;
			}

			case Parentheses paren:
				analyzeExpr(paren.node, invalidated);
				break;

			case UnaryOperator unaryOp:
				analyzeExpr(unaryOp.node, invalidated);
				break;

			case BinaryOperator binOp:
				if (binOp.token.kind == Token.Kind.EqualOperator)
				{
					analyzeExpr(binOp.nodeB, invalidated);
					var lhs = unwrapParentheses(binOp.nodeA);
					if (lhs is Name lhsName &&
						lhsName is not TypeName &&
						isTakeTrackedBinding(lhsName.define, out var lhsTrackedDef))
					{
						invalidated.Remove(lhsTrackedDef);
					}
					else
					{
						analyzeExpr(binOp.nodeA, invalidated);
					}
				}
				else
				{
					analyzeExpr(binOp.nodeA, invalidated);
					analyzeExpr(binOp.nodeB, invalidated);
				}
				break;

			case DotOperator dotOp:
				if (!dotOp.nodeA.isTypeName())
				{
					analyzeExpr(dotOp.nodeA, invalidated);
				}
				break;

			case Call call:
				if (call.node is DotOperator callDot)
				{
					if (!callDot.nodeA.isTypeName())
					{
						analyzeExpr(callDot.nodeA, invalidated);
					}
				}
				else if (call.node is not Name)
				{
					analyzeExpr(call.node, invalidated);
				}

				if (call.arguments != null)
				{
					foreach (var arg in call.arguments)
					{
						analyzeExpr(arg, invalidated);
					}
				}
				break;

			case Bracket bracket:
				analyzeExpr(bracket.node, invalidated);
				if (bracket.arguments != null)
				{
					foreach (var arg in bracket.arguments)
					{
						analyzeExpr(arg, invalidated);
					}
				}
				break;

			case Name name:
				if (name is not TypeName &&
					isTakeTrackedBinding(name.define, out var readTrackedDef) &&
					invalidated.Contains(readTrackedDef))
				{
					throw new Compiler.Error($"Cannot use `{name.token.toText()}` after ownership was transferred with `take`: {name.token.toError()}");
				}
				break;
		}
	}

	public override TypeName? getTypeName() { return this.node.getTypeName(); }
	public override TypeDefine? getTypeDefine() { return this.node.getTypeDefine(); }
	public override bool isTypeName() { return false; }
	public override bool hasMemoryAddress() { return false; }

	public override int getPointerDepth(DefineContext context, int depth)
	{
		var typeName = this.getTypeName();
		return (typeName != null) ? typeName.getPointerDepth(context, depth) : depth;
	}
}

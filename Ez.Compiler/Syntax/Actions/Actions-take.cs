namespace Ez;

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
			if (!memberVar.isVar())
			{
				throw new Compiler.Error($"`take` on a member field requires an owning `var` field: {this.keyToken.toError()}");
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

		var invalidated = new System.Collections.Generic.HashSet<DataDefine>();
		analyzeScope(codeScope, invalidated, null);
	}

	private static bool analyzeScope(
		CodeScope scope,
		System.Collections.Generic.HashSet<DataDefine> invalidated,
		System.Collections.Generic.List<System.Collections.Generic.HashSet<DataDefine>>? loopBreakStates
	)
	{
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
				return false;
			}

			if (node is BreakAction)
			{
				loopBreakStates?.Add(new System.Collections.Generic.HashSet<DataDefine>(invalidated));
				return false;
			}

			if (node is IfAction ifAction)
			{
				var condState = new System.Collections.Generic.HashSet<DataDefine>(invalidated);
				if (ifAction.condition != null)
				{
					analyzeExpr(ifAction.condition, condState);
				}

				var mergedFallthrough = new System.Collections.Generic.HashSet<DataDefine>();
				var anyFallthrough = false;

				var ifBranchState = new System.Collections.Generic.HashSet<DataDefine>(condState);
				if (analyzeScope(ifAction.definition, ifBranchState, loopBreakStates))
				{
					mergedFallthrough.UnionWith(ifBranchState);
					anyFallthrough = true;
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

					var elseBranchState = new System.Collections.Generic.HashSet<DataDefine>(condState);
					if (analyzeScope(elseAction.definition, elseBranchState, loopBreakStates))
					{
						mergedFallthrough.UnionWith(elseBranchState);
						anyFallthrough = true;
					}
				}

				if (!hasUnconditionalElse)
				{
					mergedFallthrough.UnionWith(condState);
					anyFallthrough = true;
				}

				if (!anyFallthrough)
				{
					return false;
				}

				invalidated.Clear();
				invalidated.UnionWith(mergedFallthrough);
				continue;
			}

			if (node is ForAction forAction)
			{
				analyzeLoop(forAction.condition, forAction.definition, invalidated);
				continue;
			}

			if (node is AllAction allAction)
			{
				analyzeLoop(null, allAction.definition, invalidated);
				continue;
			}

			if (node is VarDefine varDefine)
			{
				if (varDefine.assignment != null)
				{
					analyzeExpr(varDefine.assignment.node, invalidated);
				}
				invalidated.Remove(varDefine);
				continue;
			}

			if (node is FuncDefine || node is TypeDefine)
			{
				continue;
			}

			analyzeExpr(node, invalidated);
		}

		return true;
	}

	private static void analyzeLoop(
		Node? condition,
		CodeScope bodyScope,
		System.Collections.Generic.HashSet<DataDefine> invalidated
	)
	{
		var entryState = new System.Collections.Generic.HashSet<DataDefine>(invalidated);
		if (condition != null)
		{
			analyzeExpr(condition, invalidated);
		}

		var breakStates = new System.Collections.Generic.List<System.Collections.Generic.HashSet<DataDefine>>();
		var bodyState = new System.Collections.Generic.HashSet<DataDefine>(invalidated);
		var bodyFallsThrough = analyzeScope(bodyScope, bodyState, breakStates);

		if (bodyFallsThrough && !bodyState.IsSubsetOf(entryState))
		{
			var secondIterState = new System.Collections.Generic.HashSet<DataDefine>(entryState);
			secondIterState.UnionWith(bodyState);
			if (condition != null)
			{
				analyzeExpr(condition, secondIterState);
			}
			analyzeScope(bodyScope, secondIterState, null);
		}

		if (bodyFallsThrough)
		{
			invalidated.UnionWith(bodyState);
		}

		foreach (var breakState in breakStates)
		{
			invalidated.UnionWith(breakState);
		}
	}

	private static void analyzeExpr(Node expr, System.Collections.Generic.HashSet<DataDefine> invalidated)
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

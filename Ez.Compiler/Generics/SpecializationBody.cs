namespace Ez;

// Bind expression types while specialization discovery is still active.
internal sealed class SpecializationBody(KeyDefine owner, UsedGenerics specialization, UsedGenerics? enclosing = null)
{
	internal void bind(Definition? definition)
	{
		if (definition is Assignment assignment)
		{
			this.bindNode(assignment.node);
		}
		else if (definition is Scope scope)
		{
			foreach (var node in scope.nodes)
			{
				this.bindNode(node);
			}
		}
	}

	private TypeName? bindType(TypeName? type)
	{
		if (type == null) return null;

		if (enclosing != null && owner.ownDefine is TypeDefine enclosingType)
		{
			type = enclosing.bindType(enclosingType, type);
		}
		
		var bound = specialization.bindType(owner, type);
		if (owner.ownModule is Module module &&
			(bound.usedGenerics != null || bound != type) &&
			bound.getTypeDefine() is TypeDefine typeDefine)
		{
			module.addUsedTypeDefine(typeDefine)?.findOrAddGenerics(bound);
		}
		return bound;
	}

	internal void bindNode(Node? node)
	{
		if (node == null) return;

		switch (node)
		{
			case BranchAction branch:
				this.bindNode(branch.condition);
				this.bind(branch.definition);
				return;

			case MatchAction match:
				this.bindNode(match.value);
				foreach (var matchCase in match.cases) this.bind(matchCase.definition);
				return;

			case ForAction loop:
				this.bindNode(loop.condition);
				this.bind(loop.definition);
				return;

			case AllAction all:
				this.bind(all.definition);
				return;

			case VarDefine variable:
				this.bind(variable.assignment);
				break;

			case ReturnAction ret:
				this.bindNode(ret.result);
				return;

			case FreeAction free:
				if (free.isSpecialized) this.bindNode(free.node);
				else this.bindNode(free.call);
				return;

			case SendAction send:
				this.bindNode(send.node);
				return;

			case TakeAction take:
				this.bindNode(take.node);
				return;

			case CopyAction copy:
				this.bindNode(copy.call ?? copy.node);
				return;

			case FaultAction fault:
				this.bindNode(fault.value);
				return;

			case FaultHandler faultHandler:
				this.bindNode(faultHandler.node);
				this.bindNode(faultHandler.handler);
				if (faultHandler.block != null) this.bind(faultHandler.block);
				break;

			case FailHandler failHandler:
				this.bindNode(failHandler.node);
				this.bindNode(failHandler.handler);
				if (failHandler.block != null) this.bind(failHandler.block);
				break;

			case Parentheses paren:
				this.bindNode(paren.node);
				break;

			case Bracket { indexCall: not null } indexed:
				this.bindNode(indexed.indexCall);
				break;

			case Bracket bracket:
				// The `me` of `me.base(args)` and of a delegating `me(args)` is not a resolved name.
				var isBaseCall = bracket is Call { baseInitOwner: not null };
				if (!isBaseCall) this.bindNode(bracket.node);
				if (bracket.openToken.kind == Token.Kind.OpenBracket && bracket.node.getTypeDefine() is GenericDefine)
					bracket.validateIndexReceiver(this.bindType(bracket.node.getTypeName()));
				if (bracket.arguments != null)
				{
					foreach (var argument in bracket.arguments) this.bindNode(argument);
				}
				if (bracket is Call call) this.bindType(call.getGenericContextTypeName());
				break;

			case UnaryOperator unary:
				this.bindNode(unary.node);
				break;

			case BinaryOperator binary:
				this.bindNode(binary.nodeA);
				this.bindNode(binary.nodeB);
				break;

			case DotOperator dot:
				if (dot.memoryLayoutType != null)
				{
					this.bindNode(dot.nodeA);
					break;
				}
				if (dot.swizzleFields != null && dot.implicitInitializer != null)
				{
					this.bindNode(dot.implicitInitializer);
					break;
				}
				this.bindNode(dot.nodeA);
				this.bindNode(dot.nodeB);
				break;

			case ParamDefine:
			case ReturnDefine:
			case Name:
				break;

			default:
				return;
		}
		this.bindType(node.getTypeName());
	}
}

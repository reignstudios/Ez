using Ez;

public class FreeAction : KeyAction
{
	public Node node;
	internal Call? call;

	public FreeAction(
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

		var nodeTypeName = this.node.getTypeName();
		var nodeTypeDef = this.node.getTypeDefine();
		if (nodeTypeDef == null) throw new Compiler.Error("Free action's node has no TypeDefine");

		var actualTypeDef = nodeTypeDef.getTypeDefine() ?? nodeTypeDef;
		if (nodeTypeName != null && nodeTypeName.isUnowned())
		{
			throw new Compiler.Error($"`free` cannot be used on weak `!` bindings: {this.keyToken.toError()}");
		}

		if (actualTypeDef.freeFuncDefine == null)
		{
			throw new Compiler.Error($"`free` is only valid on `object`, `entity`, or `tuple` instances: {this.keyToken.toError()}");
		}

		var target = TakeAction.unwrapParentheses(this.node);
		if (target is Name targetName &&
			targetName is not TypeName &&
			!targetName.isMe &&
			targetName.define is DataDefine targetData &&
			targetData.isLocal() &&
			targetData.meToken == null)
		{
			if (actualTypeDef.isOwningModifierAllowed())
			{
				var isOwningLocal = targetData.isOut() || targetData.isIn() || targetData.isVar();
				if (!isOwningLocal)
				{
					throw new Compiler.Error($"`free` on a local `{actualTypeDef.keyToken.toText()}` binding requires an owning binding, not `ref`: {this.keyToken.toError()}");
				}
			}
		}

		this.call = new Call(
			new DotOperator(
				Token.DotOperator,
				this.node,
				actualTypeDef.freeFuncDefine.nameNode
			),
			Token.OpenParameter,
			Token.CloseParameter
		);

		this.call.resolveStatements(ownModule, ownScope, this.node, caller);
	}
}
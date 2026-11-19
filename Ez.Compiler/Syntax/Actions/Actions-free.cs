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

		var nodeTypeDef = this.node.getTypeDefine();
		if (nodeTypeDef == null) throw new Compiler.Error("Free action's node has no TypeDefine");
		if (nodeTypeDef.freeFuncDefine == null) throw new Compiler.Error("Free action's node has no free function");

		this.call = new Call(
			new BinaryOperator(
				Token.DotOperator,
				this.node,
				nodeTypeDef.freeFuncDefine.nameNode
			),
			Token.OpenParameter,
			Token.CloseParameter
		);

		this.call.resolveStatements(ownModule, ownScope, this.node, caller);
	}
}
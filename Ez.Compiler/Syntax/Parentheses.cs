namespace Ez;

public class Parentheses : Node
{

	public Node node;

	public Parentheses(Node node)
	{
		this.node = node;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope)
	{
		this.node.resolveStructure(ownModule, ownScope);
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Name? context, Call? caller)
	{
		this.node.resolveStatements(ownModule, ownScope, context, caller);
	}

	public override TypeDefine? getTypeDefine()
	{
		return this.node.getTypeDefine();
	}
}

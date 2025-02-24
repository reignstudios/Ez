namespace Ez;

using System;

public class Operator : Node
{
	public Token token;
	public Node nodeA;
	public Node nodeB;

	public Operator(Token token, Node nodeA, Node nodeB) : base()
	{
		this.token = token;
		this.nodeA = nodeA;
		this.nodeB = nodeB;
	}

	public override void resolveStructure(Module? ownModule, Scope? scope, bool findName = false)
	{
		this.nodeA.resolveStructure(ownModule, scope);
		this.nodeB.resolveStructure(ownModule, scope);
	}

	public override void resolveStatements(Module? ownModule, Scope? scope, Scope? subScope = null)
	{
		this.nodeA.resolveStatements(ownModule, scope, null);
		this.nodeB.resolveStatements(ownModule, scope, null);
	}
}

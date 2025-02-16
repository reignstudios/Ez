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

	public override void resolve(Scope? scope, Scope? subScope = null)
	{
		this.nodeA.resolve(scope, null);
		this.nodeB.resolve(scope, null);
	}
}

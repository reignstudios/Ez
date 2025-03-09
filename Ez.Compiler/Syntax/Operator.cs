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

		if (this.token.kind == Token.Kind.DotOperator)
		{
			this.resolveStatementsAfterDot(ownModule, scope);
		}
		else
		{
			this.nodeB.resolveStatements(ownModule, scope, null);
		}
	}

	private void resolveStatementsAfterDot(Module? ownModule, Scope? scope)
	{
		var name = this.nodeA as Name;
		if (name == null)
		{
			Console.WriteLine("ERROR - Node in sequence is invalid type.");
			return;
		}

		if (name.define == null)
		{
			Console.Write("ERROR - Node in sequence has null define: '");
			name.token.write();
			Console.WriteLine("'");
			return;
		}

		this.nodeB.resolveStatements(ownModule, scope, name.getDefineScope());
	}
}

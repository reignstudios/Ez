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

	public override void resolveStructure(Module? ownModule, Scope? ownScope, bool findName = false)
	{
		this.nodeA.resolveStructure(ownModule, ownScope);
		this.nodeB.resolveStructure(ownModule, ownScope);
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Scope? subScope = null)
	{
		this.nodeA.resolveStatements(ownModule, ownScope, null);

		if (this.token.kind == Token.Kind.DotOperator)
		{
			this.resolveStatementsAfterDot(ownModule, ownScope);
		}
		else
		{
			this.nodeB.resolveStatements(ownModule, ownScope, null);
		}
	}

	private void resolveStatementsAfterDot(Module? ownModule, Scope? ownScope)
	{
		var name = this.nodeA.asName();
		if (name == null)
		{
			Console.WriteLine("ERROR - Node after dot operator is invalid type.");
			return;
		}

		if (name.define == null)
		{
			Console.Write("ERROR - Node after dot operator has null define: '");
			name.token.write();
			Console.WriteLine("'");
			return;
		}

		this.nodeB.resolveStatements(ownModule, ownScope, name.getDefineScope());
	}
}

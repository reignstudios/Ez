namespace Ez;

using System;

public class Literal : Node
{
	public Token token;

	public Literal(Token token) : base()
	{
		this.token = token;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, bool findName = true)
	{
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Scope? subScope = null)
	{
		Console.Write("--");
		this.token.write();
		Console.WriteLine();
	}
}

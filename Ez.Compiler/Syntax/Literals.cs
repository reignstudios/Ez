namespace Ez;

using System;

public class Literal : Node
{
	public Token token;

	public Literal(Token token) : base()
	{
		this.token = token;
	}

	public override void resolve(Module? ownModule, Scope? scope, Scope? subScope = null)
	{
		Console.Write("--");
		this.token.write();
		Console.WriteLine();
	}
}

namespace Ez;

using System;

public class Literal : Node
{
	public Token token;

	public Literal(Token token) : base()
	{
		this.token = token;
	}

	public override void resolve(Scope? scope, bool lookUp = true)
	{
		Console.WriteLine("Resolve Literal");
	}
}

namespace Ez;

using System;

public class Literal : Node
{
	public Token token;

	public Literal(Token token) : base()
	{
		this.token = token;
	}

	public override void resolve(Node? context)
	{
		Console.WriteLine("Resolve Literal");
	}
}

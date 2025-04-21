namespace Ez;

using System;

public class Literal : Node
{
	public Token token;

	public Literal(Token token) : base()
	{
		this.token = token;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope)
	{
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Scope? subScope, Call? caller)
	{
		Console.Write("--");
		this.token.write();
		Console.WriteLine();
	}

	public override TypeDefine? getTypeDefine()
	{
		TypeDefine? litType;
		switch (this.token.kind)
		{
			case Token.Kind.IntegerLiteral: litType = Compiler.literalType_Integer; break;
			case Token.Kind.NumberLiteral: litType = Compiler.literalType_Number; break;
			case Token.Kind.TextLiteral: litType = Compiler.literalType_Text; break;
			default: litType = null; break;
		}

		if (litType == null)
		{
			Console.Write("ERROR - Failed to get Literal type: ");
			this.token.write();
			Console.Write(" - ");
			Console.Write(this.token.kind);
			Console.WriteLine();
			return null;
		}

		return litType;
	}
}

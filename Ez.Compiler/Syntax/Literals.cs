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

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Name? context, Call? caller)
	{
		//Console.Write("--");
		//this.token.write();
		//Console.WriteLine();
	}

	public override TypeDefine? getTypeDefine()
	{
		TypeDefine? litType;
		switch (this.token.kind)
		{
			case Token.Kind.IntegerLiteral: litType = Compiler.literalType_Integer; break;
			case Token.Kind.NumberLiteral: litType = Compiler.literalType_Number; break;
			case Token.Kind.TextLiteral: litType = Compiler.literalType_Text; break;
			default: throw new Compiler.Error($"Failed to get Literal type: {this.token.toError()} - {this.token.kind.ToString()}");
		}

		return litType;
	}
}

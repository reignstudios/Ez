namespace Ez;

using System.IO;

public partial class Builder_C
{
	public override void writeLiteral(StreamWriter writer, Literal literal)
	{
		//this.writeToken(writer, literal.token);
		switch (literal.token.kind)
		{
			case Token.Kind.TrueLiteral: writer.Write("1"); break;
			case Token.Kind.FalseLiteral: writer.Write("0"); break;
			case Token.Kind.NoneLiteral: writer.Write("0"); break;
			default:
				//writer.Write('`');
				this.writeToken(writer, literal.token);
				//writer.Write('`');
				break;
		}
	}
}
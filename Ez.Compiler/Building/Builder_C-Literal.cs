namespace Ez;

using System.IO;
using System.Globalization;
using System.Numerics;

public partial class Builder_C
{
	public override void writeLiteral(StreamWriter writer, Literal literal)
	{
		if (literal is IntegerLiteral integer)
		{
			writeIntegerConstant(writer, integer.value, integer.token.kind);
			return;
		}
		if (literal is DecimalLiteral number && number.token.kind == Token.Kind.Num32)
		{
			this.writeToken(writer, number.token);
			writer.Write('f');
			return;
		}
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

	private static void writeIntegerConstant(StreamWriter writer, BigInteger value, Token.Kind? kind = null)
	{
		if (value == long.MinValue)
		{
			writer.Write("(-9223372036854775807LL - 1LL)");
			return;
		}
		writer.Write(value.ToString(CultureInfo.InvariantCulture));
		if (kind == Token.Kind.UInt32) writer.Write('U');
		else if (value > long.MaxValue) writer.Write("ULL");
		else if (value < int.MinValue || value > int.MaxValue) writer.Write("LL");
	}
}

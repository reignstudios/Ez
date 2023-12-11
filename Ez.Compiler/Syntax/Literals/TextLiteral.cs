using System;
using Ez.Compiler.Parsing;

namespace Ez.Compiler.Syntax
{
	public class TextLiteral : Node
	{
		public Token token;
		public string value;

		public TextLiteral(Node context, Token token, string value) : base(context)
		{
			this.token = token;
			this.value = value;
		}

		public TextLiteral(Node context, string value) : base(context)
		{
			this.value = value;
		}

		public override void Parse(in string code, ref Parser parser)
		{
		}

		public override void Print(int indentation)
		{
			Console.Write($"\"{value}\"");
		}
	}
}

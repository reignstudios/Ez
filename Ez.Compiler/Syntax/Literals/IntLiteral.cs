using System;
using Ez.Compiler.Parsing;

namespace Ez.Compiler.Syntax
{
	public class IntLiteral : Node
	{
		public int value;
		public Token token;

		public IntLiteral(Node context, Token token, int value) : base(context)
		{
			this.token = token;
			this.value = value;
		}

		public IntLiteral(Node context, int value) : base(context)
		{
			this.value = value;
		}

		public override void Parse(in string code, ref Parser parser)
		{
		}

		public override void Print(int indentation)
		{
			Console.Write(value);
		}
	}
}

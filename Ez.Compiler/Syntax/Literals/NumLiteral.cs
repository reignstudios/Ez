using System;
using Ez.Compiler_OLD.Parsing;

namespace Ez.Compiler_OLD.Syntax
{
	public class NumLiteral : Node
	{
		public Token token;
		public double value;

		// ---

		public NumLiteral(HasScope context, Token token, double value) : base(context)
		{
			this.token = token;
			this.value = value;
		}

		public NumLiteral(HasScope context, double value) : base(context)
		{
			this.value = value;
		}

		// ---

		public override void parse(ref Parser parser)
		{
			throw new Exception("UNUSED");
		}

		// ---

		public override void print(int indentation)
		{
			Console.Write(value);
		}
	}
}

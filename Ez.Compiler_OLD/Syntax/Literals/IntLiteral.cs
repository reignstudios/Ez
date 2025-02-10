using System;
using Ez.Compiler_OLD.Parsing;

namespace Ez.Compiler_OLD.Syntax
{
	public class IntLiteral : Node
	{
		public int value;
		public Token token;

		// ---

		public IntLiteral(HasScope context, Token token, int value) : base(context)
		{
			this.token = token;
			this.value = value;
		}

		public IntLiteral(HasScope context, int value) : base(context)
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
			Console.Write(this.value);
		}
	}
}

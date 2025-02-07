using System;
using Ez.Compiler_OLD.Parsing;

namespace Ez.Compiler_OLD.Syntax
{
	public class TextLiteral : Node
	{
		public Token token;
		public string value;

		// ---

		public TextLiteral(HasScope context, Token token, string value) : base(context)
		{
			this.token = token;
			this.value = value;
		}

		public TextLiteral(HasScope context, string value) : base(context)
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
			Console.Write($"\"{this.value}\"");
		}
	}
}

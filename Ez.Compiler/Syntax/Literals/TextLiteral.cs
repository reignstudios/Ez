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

		public override void parse(ref Parser parser)
		{
			throw new Exception("UNUSED");
		}

		public override void print(int indentation)
		{
			Console.Write($"\"{value}\"");
		}

		public override void resolve()
		{
			throw new NotImplementedException();
		}
	}
}

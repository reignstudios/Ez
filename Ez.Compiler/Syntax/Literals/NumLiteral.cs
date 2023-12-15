using System;
using Ez.Compiler.Parsing;

namespace Ez.Compiler.Syntax
{
	public class NumLiteral : Node
	{
		public Token token;
		public double value;

		public NumLiteral(Node context, Token token, double value) : base(context)
		{
			this.token = token;
			this.value = value;
		}

		public NumLiteral(Node context, double value) : base(context)
		{
			this.value = value;
		}

		public override void parse(ref Parser parser)
		{
			throw new Exception("UNUSED");
		}

		public override void print(int indentation)
		{
			Console.Write(value);
		}

		public override void resolve()
		{
			throw new NotImplementedException();
		}
	}
}

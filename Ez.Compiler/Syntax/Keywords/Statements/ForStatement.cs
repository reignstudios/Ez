using System;
using Ez.Compiler.Parsing;

namespace Ez.Compiler.Syntax
{
	public class ForStatement : Statement
	{
		public ForStatement(Node context) : base(context)
		{
		}

		public override void parse(ref Parser parser)
		{
			parser.readNextToken();
			throw new Exception("TODO: Parse for statements");
		}

		public override void print(int indentation)
		{
			Console.Write("for ");
		}

		public override void resolve()
		{
			throw new NotImplementedException();
		}
	}
}
using System;
using Ez.Compiler.Parsing;

namespace Ez.Compiler.Syntax
{
	public class ForStatement : Statement
	{
		public ForStatement(Node context) : base(context)
		{
		}

		public override void Parse(in string code, ref Parser parser)
		{
			parser.ReadNextToken(code);
			throw new Exception("TODO: Parse for statements");
		}

		public override void Print(int indentation)
		{
			Console.Write("for ");
		}
	}
}
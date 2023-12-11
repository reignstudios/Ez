using System;
using Ez.Compiler.Parsing;

namespace Ez.Compiler.Syntax
{
	public class ReturnStatement : Statement
	{
		public Node expression;

		public ReturnStatement(Node context) : base(context)
		{
		}

		public override void Parse(in string code, ref Parser parser)
		{
			parser.ReadNextToken(code);
			expression = ParseExpression(code, ref parser);
		}

		public override void Print(int indentation)
		{
			Console.Write("return ");
			expression.Print(0);
			Console.WriteLine();
		}
	}
}
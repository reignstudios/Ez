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

		public override void parse(ref Parser parser)
		{
			parser.readNextToken();
			expression = parseExpression(ref parser);
		}

		public override void print(int indentation)
		{
			Console.Write("return ");
			expression.print(0);
			Console.WriteLine();
		}

		public override void resolve()
		{
			throw new NotImplementedException();
		}
	}
}
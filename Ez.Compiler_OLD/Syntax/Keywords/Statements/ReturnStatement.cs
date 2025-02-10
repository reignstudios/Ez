using System;
using Ez.Compiler_OLD.Parsing;

namespace Ez.Compiler_OLD.Syntax
{
	public class ReturnStatement : Statement
	{
		public Node expression;

		// ---

		public ReturnStatement(HasScope context) : base(context)
		{
		}

		// ---

		public override void parse(ref Parser parser)
		{
			parser.readNextToken();
			this.expression = parser.parseExpression(this.context);
		}

		// ---

		public override void print(int indentation)
		{
			Console.Write("return ");
			this.expression.print(0);
			Console.WriteLine();
		}
	}
}
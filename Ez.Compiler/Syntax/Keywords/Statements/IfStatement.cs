using System;
using Ez.Compiler.Parsing;

namespace Ez.Compiler.Syntax
{
	public class IfStatement : Statement, HasScope
	{
		public Node condition;
		public Scope scope { get; private set; }

		// ---

		public IfStatement(HasScope context) : base(context)
		{
			scope = new Scope(this);
		}

		// ---

		public override void parse(ref Parser parser)
		{
			parser.readNextToken();
			while (!parser.isComplete())
			{
				switch (parser.token.kind)
				{
					case TokenKind.BlockStart:
						throw new Exception("TODO: Parse block");

					case TokenKind.BraceStart:
						parser.readNextToken();
						scope.parse(ref parser);
						return;

					default:
						condition = parser.parseExpression(this);
						break;
				}
			}
		}

		// ---

		public override void print(int indentation)
		{
			Console.Write("if ");
			condition.print(0);
			Console.Write(" ");
			scope.print(indentation);
		}
	}
}

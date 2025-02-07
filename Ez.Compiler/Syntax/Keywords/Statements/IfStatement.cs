using System;
using Ez.Compiler_OLD.Parsing;

namespace Ez.Compiler_OLD.Syntax
{
	public class IfStatement : Statement, HasScope
	{
		public Node condition;
		public Scope scope { get; private set; }

		// ---

		public IfStatement(HasScope context) : base(context)
		{
			this.scope = new Scope(this);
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
						this.scope.parse(ref parser);
						return;

					default:
						this.condition = parser.parseExpression(this);
						break;
				}
			}
		}

		// ---

		public override void print(int indentation)
		{
			Console.Write("if ");
			this.condition.print(0);
			Console.Write(" ");
			this.scope.print(indentation);
		}
	}
}

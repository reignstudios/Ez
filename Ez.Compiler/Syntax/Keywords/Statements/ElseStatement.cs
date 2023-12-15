using System;
using Ez.Compiler.Parsing;

namespace Ez.Compiler.Syntax
{
	public class ElseStatement : Statement
	{
		public Node condition;
		public Scope scope;

		public ElseStatement(Node context) : base(context)
		{
			scope = new Scope(this);
		}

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
						condition = parseExpression(ref parser);
						break;
				}
			}
		}

		public override void print(int indentation)
		{
			Console.Write("else ");
			if (condition != null) condition.print(0);
			scope.print(indentation);
		}

		public override void resolve()
		{
			throw new NotImplementedException();
		}
	}
}
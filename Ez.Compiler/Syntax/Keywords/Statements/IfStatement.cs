using System;
using Ez.Compiler.Parsing;

namespace Ez.Compiler.Syntax
{
	public class IfStatement : Statement
	{
		public Node condition;
		public Scope scope;

		public IfStatement(Node context) : base(context)
		{
			scope = new Scope(this);
		}

		public override void Parse(in string code, ref Parser parser)
		{
			parser.ReadNextToken(code);
			while (!parser.IsComplete(code))
			{
				switch (parser.token.kind)
				{
					case TokenKind.BlockStart:
						throw new Exception("TODO: Parse block");

					case TokenKind.BraceStart:
						Console.WriteLine("-------df;alskjdfas;ldkjfasd;lkfjasl;afsjd------------");
						parser.ReadNextToken(code);
						scope.Parse(code, ref parser);
						return;

					default:
						condition = ParseExpression(code, ref parser);
						break;
				}
			}
		}

		public override void Print(int indentation)
		{
			Console.Write("if ");
			condition.Print(0);
			Console.Write(" ");
			scope.Print(indentation);
		}
	}
}

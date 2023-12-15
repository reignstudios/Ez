using System;
using Ez.Compiler.Parsing;

namespace Ez.Compiler.Syntax
{
	public class Operator : Node
	{
		public Token token;
		public Node leftHand;
		public Node rightHand;

		public Operator(Node context, Token token, Node leftHand, Node rightHand) : base(context)
		{
			this.token = token;
			this.leftHand = leftHand;
			this.rightHand = rightHand;
		}

		public override void parse(ref Parser parser)
		{
			parser.readNextToken();
		}

		public override void print(int indentation)
		{
			leftHand.print(indentation);

			switch (token.kind)
			{
				case TokenKind.EqualOperator: Console.Write($" = "); break;
				case TokenKind.NotEqualOperator: Console.Write(" != "); break;

				case TokenKind.PlusOperator: Console.Write(" + "); break;
				case TokenKind.MinusOperator: Console.Write(" - "); break;
				case TokenKind.MultiplyOperator: Console.Write(" * "); break;
				case TokenKind.DivideOperator: Console.Write(" / "); break;

				case TokenKind.PlusEqualOperator: Console.Write(" += "); break;
				case TokenKind.MinusEqualOperator: Console.Write(" -= "); break;
				case TokenKind.MultiplyEqualOperator: Console.Write(" *= "); break;
				case TokenKind.DivideEqualOperator: Console.Write(" /= "); break;

				case TokenKind.LessThanOperator: Console.Write(" < "); break;
				case TokenKind.GreaterThanOperator: Console.Write(" > "); break;

				case TokenKind.LessThanOrEqualOperator: Console.Write(" <= "); break;
				case TokenKind.GreaterThanOrEqualOperator: Console.Write(" >= "); break;
			}

			rightHand.print(0);
		}

		public override void resolve()
		{
			throw new NotImplementedException();
		}
	}
}
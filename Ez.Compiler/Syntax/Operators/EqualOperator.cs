using System;
using Ez.Compiler.Parsing;

namespace Ez.Compiler.Syntax
{
	class EqualOperator : Operator
	{
		public EqualOperator(Node context, Token token, Node leftHand, Node rightHand) : base(context, token, leftHand, rightHand)
		{
		}

		public override void print(int indentation)
		{
			Console.Write($" = ");
		}
	}
}

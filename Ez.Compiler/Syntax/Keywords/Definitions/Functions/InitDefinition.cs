using System;
using Ez.Compiler.Parsing;

namespace Ez.Compiler.Syntax
{
	public class InitDefinition : CallDefinition
	{
		public InitDefinition(Node context, int index, Node me) : base(context, index, me)
		{
		}

		public override void Print(int indentation)
		{
			Console.Write("init ");
			base.Print(indentation);
		}
	}
}

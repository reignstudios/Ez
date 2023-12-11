using System;
using Ez.Compiler.Parsing;

namespace Ez.Compiler.Syntax
{
	public class FuncDefinition : CallDefinition
	{
		public FuncDefinition(Node context, int index) : base(context, index)
		{
		}

		public override void Print(int indentation)
		{
			Console.Write("func ");
			base.Print(indentation);
		}
	}
}

using System;
using Ez.Compiler.Parsing;

namespace Ez.Compiler.Syntax
{
	public class InitDefinition : CallDefinition
	{
		public InitDefinition(Node context, int index) : base(context, index)
		{
		}

		public override void Print(int indentation)
		{
			Console.Write("init ");
			base.Print(indentation);
		}
	}
}

using System;
using Ez.Compiler.Parsing;

namespace Ez.Compiler.Syntax
{
	public class InitDefinition : CallDefinition
	{
		public InitDefinition(Node context, Node me) : base(context, me)
		{
		}

		public override void print(int indentation)
		{
			Console.Write("init");
			base.print(indentation);
		}
	}
}

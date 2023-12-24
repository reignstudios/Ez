using System;
using Ez.Compiler.Parsing;

namespace Ez.Compiler.Syntax
{
	public class FuncDefinition : CallDefinition
	{
		public FuncDefinition(HasScope context, Node me) : base(context, me)
		{
		}

		public override void print(int indentation)
		{
			Console.Write("func");
			base.print(indentation);
		}
	}
}

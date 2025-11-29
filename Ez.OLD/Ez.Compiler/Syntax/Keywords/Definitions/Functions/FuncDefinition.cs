using System;
using Ez.Compiler_OLD.Parsing;

namespace Ez.Compiler_OLD.Syntax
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

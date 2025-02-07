using System;
using Ez.Compiler_OLD.Parsing;

namespace Ez.Compiler_OLD.Syntax
{
	public class InitDefinition : CallDefinition
	{
		public InitDefinition(HasScope context, Node me) : base(context, me)
		{
		}

		public override void print(int indentation)
		{
			Console.Write("init");
			base.print(indentation);
		}
	}
}

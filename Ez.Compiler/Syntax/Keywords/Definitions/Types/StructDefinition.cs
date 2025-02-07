using System;
using Ez.Compiler_OLD.Parsing;

namespace Ez.Compiler_OLD.Syntax
{
	public class StructDefinition : TypeDefinition
	{
		public StructDefinition(HasScope context) : base(context)
		{
		}

		public override void print(int indentation)
		{
			Console.Write($"struct ");
			base.print(indentation);
		}
	}
}
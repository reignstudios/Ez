using System;
using Ez.Compiler.Parsing;

namespace Ez.Compiler.Syntax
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
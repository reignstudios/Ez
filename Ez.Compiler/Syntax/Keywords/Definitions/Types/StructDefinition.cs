using System;
using Ez.Compiler.Parsing;

namespace Ez.Compiler.Syntax
{
	public class StructDefinition : TypeDefinition
	{
		public StructDefinition(Node context, int index) : base(context, index)
		{
		}

		public override void Print(int indentation)
		{
			Console.Write($"struct ");
			base.Print(indentation);
		}
	}
}
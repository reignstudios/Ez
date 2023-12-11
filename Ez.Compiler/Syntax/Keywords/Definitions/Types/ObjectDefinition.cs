using System;
using Ez.Compiler.Parsing;

namespace Ez.Compiler.Syntax
{
	public class ObjectDefinition : TypeDefinition
	{
		public ObjectDefinition(Node context, int index) : base(context, index)
		{
		}

		public override void Print(int indentation)
		{
			Console.Write("object ");
			base.Print(indentation);
		}
	}
}
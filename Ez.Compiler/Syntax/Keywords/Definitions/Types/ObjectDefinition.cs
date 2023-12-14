using System;
using Ez.Compiler.Parsing;

namespace Ez.Compiler.Syntax
{
	public class ObjectDefinition : TypeDefinition
	{
		public ObjectDefinition(Node context) : base(context)
		{
		}

		public override void print(int indentation)
		{
			Console.Write("object ");
			base.print(indentation);
		}
	}
}
using System;
using Ez.Compiler_OLD.Parsing;

namespace Ez.Compiler_OLD.Syntax
{
	public class ObjectDefinition : TypeDefinition
	{
		public ObjectDefinition(HasScope context) : base(context)
		{
		}

		public override void print(int indentation)
		{
			Console.Write("object ");
			base.print(indentation);
		}
	}
}
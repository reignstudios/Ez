using System;
using Ez.Compiler_OLD.Parsing;

namespace Ez.Compiler_OLD.Syntax
{
	public class DefDefinition : BaseDefinition
	{
		public DefDefinition(HasScope context) : base(context)
		{
		}

		// ---

		public override void parse(ref Parser parser)
		{
			parser.readNextToken();
			base.parse(ref parser);
		}

		// ---

		public override void print(int indentation)
		{
			Console.Write("def ");
			base.print(0);
			Console.WriteLine();
		}
	}
}

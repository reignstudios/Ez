using System;
using Ez.Compiler_OLD.Parsing;

namespace Ez.Compiler_OLD.Syntax
{
	public class ForStatement : Statement
	{
		public ForStatement(HasScope context) : base(context)
		{
		}

		// ---

		public override void parse(ref Parser parser)
		{
			parser.readNextToken();
			throw new Exception("TODO: Parse for statements");
		}

		// ---

		public override void print(int indentation)
		{
			Console.Write("for ");
		}
	}
}
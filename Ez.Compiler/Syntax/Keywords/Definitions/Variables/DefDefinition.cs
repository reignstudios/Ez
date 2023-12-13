using System;
using Ez.Compiler.Parsing;

namespace Ez.Compiler.Syntax
{
	public class DefDefinition : BaseDefinition
	{
		public DefDefinition(Node context, int index) : base(context, index)
		{
		}

		public override void Parse(in string code, ref Parser parser)
		{
			parser.ReadNextToken(code);
			base.Parse(code, ref parser);
		}

		public override void Print(int indentation)
		{
			Console.Write("def ");
			base.Print(0);
			Console.WriteLine();
		}
	}
}

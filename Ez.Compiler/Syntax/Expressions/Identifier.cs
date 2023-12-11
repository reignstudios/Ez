using System;
using System.Collections.Generic;
using Ez.Compiler.Parsing;

namespace Ez.Compiler.Syntax
{
	public class Identifier : Node
	{
		public WordPath pathNames;
		public List<Node> pathNodes;

		public bool IsResolved => (pathNodes != null);

		public Identifier(Node context, WordPath pathNames) : base(context)
		{
			this.pathNames = pathNames;
		}

		public override void Parse(in string code, ref Parser parser)
		{
			pathNames = ParseWordPath(code, ref parser);
		}

		public override void Print(int indentation)
		{
			pathNames.Print();
			//Console.WriteLine();
		}
	}
}

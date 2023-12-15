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

		public override void parse(ref Parser parser)
		{
			pathNames = parseWordPath(ref parser);
		}

		public override void print(int indentation)
		{
			pathNames.print();
			//Console.WriteLine();
		}

		public override void resolve()
		{
			throw new NotImplementedException();
		}
	}
}

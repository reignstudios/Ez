using System;
using System.Collections.Generic;
using Ez.Compiler_OLD.Parsing;

namespace Ez.Compiler_OLD.Syntax
{
	public class Identifier : Node
	{
		public WordPath pathNames;
		public List<Node> pathNodes;

		public bool IsResolved => (pathNodes != null);

		// ---

		public Identifier(HasScope context, WordPath pathNames) : base(context)
		{
			this.pathNames = pathNames;
		}

		// ---

		public override void parse(ref Parser parser)
		{
			this.pathNames = parser.parseWordPath();
		}

		// ---

		public override void print(int indentation)
		{
			this.pathNames.print();
			//Console.WriteLine();
		}

		// ---

		public override void resolveExpressions()
		{
		}

		// ---

		public override TypeDefinition getTypeDefinition()
		{
			return null; // TODO: Return variable's type definition.
		}
	}
}

using System.Collections.Generic;

namespace Ez.Compiler.Syntax.Types
{
	// Represents an identifier path.
	public class Identifier : Node
	{
		public int index;

		public Module module;
		public List<Word> pathNames;

		public bool isResolved;
		public List<Node> pathNodes;
	}
}

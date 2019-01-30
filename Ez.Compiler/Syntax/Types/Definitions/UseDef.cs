using System.Collections.Generic;

namespace Ez.Compiler.Syntax.Types.Definitions
{
	// Represents a use definition.
	public class UseDef : Node
	{
		public Module module;
		public List<Word> path;

		public bool isResolved;
		public Module pathModule;
	}
}

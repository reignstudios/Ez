namespace Ez.Compiler.Syntax.Types
{
	// The root Rum node. All node types in Rum syntax must derive from this.
	public class Node
	{
		public Node context;
	}

	// The root Rum alias. All alias types in Rum syntax must derive from this.
	public class Alias
	{
		public Module module;
	}
}

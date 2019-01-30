namespace Ez.Compiler.Syntax.Types
{
	// The kind of type route.
	public enum TypeRoute
	{
		NotMine,
		MaybeNil
		// StaticList,
		// DynamicList
	}

	// Represents a definition attribute.
	public class Attribute : Node
	{
		public Word name;

		public bool isResolved;
		public AttrDef attrDef;

		public Attribute(Node context, Word name)
		{
			this.context = context;
			this.name = name;
		}
	}
}

namespace Ez.Compiler.Syntax.Types
{
	// Represents a type alias.
	public class TypeAlias : Alias
	{
		public Word typeName;

		public bool isResolved;
		public TypeDef typeDef;
	}
}

using Ez.Compiler.Syntax.Types.Definitions;

namespace Ez.Compiler.Syntax.Types.Aliases
{
	// Represents a type alias.
	public class TypeAlias : Alias
	{
		public Word typeName;

		public bool isResolved;
		public TypeDef typeDef;
	}
}

using Ez.Compiler.Syntax.Types.Definitions;

namespace Ez.Compiler.Syntax.Types.Aliases
{
	// Represents a function alias.
	public class FuncAlias : Alias
	{
		public Word funcName;

		public bool isResolved;
		public FuncDef funcDef;
	}
}

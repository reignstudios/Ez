using System.Collections.Generic;
using Ez.Compiler.Syntax.Types.Definitions;

namespace Ez.Compiler.Syntax.Types.Aliases
{
	// Represents a attribute alias.
	public class AttrAlias : Alias
	{
		public Word attrName;

		public bool isResolved;
		public AttrDef attrDef;
	}
}

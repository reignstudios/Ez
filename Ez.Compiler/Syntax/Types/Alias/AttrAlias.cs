using System.Collections.Generic;

namespace Ez.Compiler.Syntax.Types
{
	// Represents a attribute alias.
	public class AttrAlias : Alias
	{
		public Word attrName;

		public bool isResolved;
		public AttrDef attrDef;
	}
}

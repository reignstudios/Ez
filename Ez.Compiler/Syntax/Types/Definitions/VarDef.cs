using System.Collections.Generic;

namespace Ez.Compiler.Syntax.Types
{
	// Represents a variable definition.
	public class VarDef : Node
	{
		public int index; // TODO: rename to `order`?

		// TODO: split these into Def?
		public Module module;
		public Word name;
		public List<Attribute> attributes;
		//public Expression assignment;

		public Word typeName;
		public List<TypeRoute> typeRoute;

		public bool isResolved;
		public TypeDef typeDef;
	}
}

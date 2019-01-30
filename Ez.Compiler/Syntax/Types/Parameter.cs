using System.Collections.Generic;

namespace Ez.Compiler.Syntax.Types
{
	// Represents a function parameter.
	public class Parameter : Node
	{
		// TODO: split these into Def?
		public Module module;

		public Word name;
		public List<Attribute> attributes;

		public Word typeName;
		public List<TypeRoute> typeRoute;
		
		public bool isResolved;
		public TypeDef typeDef;
	}
}

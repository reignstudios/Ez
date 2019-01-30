using System.Collections.Generic;

namespace Ez.Compiler.Syntax.Types
{
	// Represents a type definition.
	public class TypeDef : Node
	{
		// TODO: split these into Def?
		public Module module;
		public Word name;
		public List<Attribute> attributes;

		// TODO: split these into Context?
		public List<UseDef> useDefs;
		public List<VarDef> varDefs;
		public List<TypeDef> typeDefs;
		public List<FuncDef> funcDefs;
		public List<AttrDef> attrDefs;

		public bool isResolved;
		public TypeDef baseDef;
		public TypeName baseName;
	}
}

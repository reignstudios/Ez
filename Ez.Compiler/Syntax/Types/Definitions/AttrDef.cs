using System.Collections.Generic;

namespace Ez.Compiler.Syntax.Types
{
	// Represents an attribute definition.
	public class AttrDef : Node
	{
		// TODO: split these into Def?
		public Module module;

		public Word name;

		// TODO: split these into Context?
		public List<UseDef> useDefs;
		public List<VarDef> varDefs;
		public List<TypeDef> typeDefs;
		public List<FuncDef> funcDefs;
		public List<AttrDef> attrDefs;
	}

	public class NormalAttrDef : AttrDef
	{
		public List<Node> body;
	}

	public class ExternAttrDef : AttrDef
	{
		public Extern externDef;
	}

	public class AliasAttrDef : AttrDef
	{
		public AttrAlias alias;
	}
}

using System.Collections.Generic;

namespace Ez.Compiler.Syntax.Types
{
	// Represents a function definition.
	public class FuncDef : Node
	{
		// TODO: split these into Def?
		public Module module;
		public Word name;
		public List<Attribute> attributes;

		public List<Parameter> parameters;

		// TODO: split these into Context?
		public List<UseDef> useDefs;
		public List<VarDef> varDefs;
		public List<TypeDef> typeDefs;
		public List<FuncDef> funcDefs;
		public List<AttrDef> attrDefs;

		public Word typeName;

		public bool isResolved;
		public TypeDef typeDef;
		public Parameter self;
	}

	public class NormalFuncDef : FuncDef
	{
		public List<Node> body;
	}

	public class ExternFuncDef : FuncDef
	{
		public Extern externDef;
	}

	public class AliasFuncDef : FuncDef
	{
		public FuncAlias alias;
	}
}

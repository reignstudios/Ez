using System.Collections.Generic;

namespace Ez.Compiler.Syntax.Types.Definitions
{
	public abstract class Definition : Node
	{
		public int index; // TODO: rename to `order`?
		public Module module; // TODO: remove later
		public Word name;
		public List<Attribute> attributes;
		//public Expression assignment;

		public Definition(Node context, int index, Module module, Token token) : base(context)
		{
			this.index = index;
			this.module = module;
			this.name = new Word(module, token);
			this.attributes = new List<Attribute>();
		}
	}

	public abstract class Context : Definition
	{
		public List<UseDef> useDefs;
		public List<VarDef> varDefs;
		public List<AttrDef> attrDefs;
		public List<TypeDef> typeDefs;
		public List<FuncDef> funcDefs;

		public Context(Node context, int index, Module module, Token token) : base(context, index, module, token)
		{
			useDefs = new List<UseDef>();
			varDefs = new List<VarDef>();
			attrDefs = new List<AttrDef>();
			typeDefs = new List<TypeDef>();
			funcDefs = new List<FuncDef>();
		}
	}
}

using System.Collections.Generic;
using Ez.Compiler.Syntax.Types.Definitions;

namespace Ez.Compiler.Syntax.Types
{
	public class Module : Node
	{
		public Hash hash;
		public string name;
		public string path; // TODO: replace with Path type
		public string text;

		public List<Node> body;
		public List<Module> reachableModules;

		// TODO: split these into Context?
		public List<UseDef> useDefs;
		public List<VarDef> varDefs;
		public List<AttrDef> attrDefs;
		public List<TypeDef> typeDefs;
		public List<FuncDef> funcDefs;

		public Module(Node context, string name, string path) : base(context)
		{
			hash = new Hash(name);
			this.name = name;
			this.path = path;

			// TODO: split these into new Context()?
			useDefs = new List<UseDef>();
			varDefs = new List<VarDef>();
			attrDefs = new List<AttrDef>();
			typeDefs = new List<TypeDef>();
			funcDefs = new List<FuncDef>();

			Syntax.allModules.Add(this);
		}
	}
}

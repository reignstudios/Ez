using System.Collections.Generic;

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
		public List<TypeDef> typeDefs;
		public List<FuncDef> funcDefs;
		public List<AttrDef> attrDefs;
	}
}

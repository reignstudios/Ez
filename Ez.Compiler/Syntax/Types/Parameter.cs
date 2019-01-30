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

		public Parameter(Node context, Module module)
		{
			this.context = context;
			this.module = module;
			this.name = Syntax.selfWord;
		}

		public Parameter(Node context, Module module, Token token)
		{
			this.context = context;
			this.module = module;
			this.name = new Word(module, token);
		}
	}
}

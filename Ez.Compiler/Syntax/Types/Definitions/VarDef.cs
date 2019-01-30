using System.Collections.Generic;

namespace Ez.Compiler.Syntax.Types.Definitions
{
	// Represents a variable definition.
	public class VarDef : Definition
	{
		public bool isResolved;
		public Word typeName;
		public TypeDef typeDef;
		public List<TypeRoute> typeRoute;

		public VarDef(Node context, int index, Module module, Token token) : base(context, index, module, token)
		{

		}
	}
}

using System.Collections.Generic;
using Ez.Compiler.Syntax.Types.Aliases;

namespace Ez.Compiler.Syntax.Types.Definitions
{
	// Represents a type definition.
	public class TypeDef : Context
	{
		//public TypeDef baseDef;
		//public TypeName baseName;

		public TypeDef(Node context, Module module, Token token) : base(context, int index, module, token)
		{

		}
	}

	public class NormalTypeDef : TypeDef
	{
		public List<Node> body;

		public NormalTypeDef(Node context, Module module, Token token) : base(context, int index, module, token)
		{
			body = new List<Node>();
		}
	}

	public class ExternTypeDef : TypeDef
	{
		public Extern externDef;

		public ExternTypeDef(Node context, Module module, Token token) : base(context, int index, module, token)
		{

		}
	}

	public class AliasTypeDef : TypeDef
	{
		public TypeAlias alias;

		public AliasTypeDef(Node context, Module module, Token token) : base(context, int index, module, token)
		{

		}
	}
}

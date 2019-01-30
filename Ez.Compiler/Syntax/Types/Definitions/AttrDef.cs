using System.Collections.Generic;
using Ez.Compiler.Syntax.Types.Aliases;

namespace Ez.Compiler.Syntax.Types.Definitions
{
	// Represents an attribute definition.
	public abstract class AttrDef : Context
	{
		public AttrDef(Node context, Module module, Token token) : base(context, module, token)
		{
			module.attrDefs.Add(this);
			if (context != module && context is Context)
			{
				((Context)context).attrDefs.Add(this);
			}
		}
	}

	public class NormalAttrDef : AttrDef
	{
		public List<Node> body;

		public NormalAttrDef(Node context, Module module, Token token) : base(context, module, token)
		{
			body = new List<Node>();
		}
	}

	public class ExternAttrDef : AttrDef
	{
		public Extern externDef;

		public ExternAttrDef(Node context, Module module, Token token) : base(context, module, token)
		{

		}
	}

	public class AliasAttrDef : AttrDef
	{
		public AttrAlias alias;

		public AliasAttrDef(Node context, Module module, Token token) : base(context, module, token)
		{

		}
	}
}

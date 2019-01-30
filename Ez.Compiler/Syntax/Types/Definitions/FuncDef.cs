using System.Collections.Generic;
using Ez.Compiler.Syntax.Types.Aliases;

namespace Ez.Compiler.Syntax.Types.Definitions
{
	// Represents a function definition.
	public abstract class FuncDef : Context
	{
		public Parameter self;
		public List<Parameter> parameters;
		
		public Word typeName;
		public TypeDef typeDef;

		public FuncDef(Node context, int index, Module module, Token token) : base(context, module, token)
		{

		}
	}

	public class NormalFuncDef : FuncDef
	{
		public List<Node> body;

		public NormalFuncDef(Node context, int index, Module module, Token token) : base(context, module, token)
		{
			body = new List<Node>();
		}
	}

	public class ExternFuncDef : FuncDef
	{
		public Extern externDef;

		public ExternFuncDef(Node context, int index, Module module, Token token) : base(context, module, token)
		{

		}
	}

	public class AliasFuncDef : FuncDef
	{
		public FuncAlias alias;

		public AliasFuncDef(Node context, int index, Module module, Token token) : base(context, module, token)
		{

		}
	}
}

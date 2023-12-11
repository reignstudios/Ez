using System;
using System.Collections.Generic;
using Ez.Compiler.Parsing;

namespace Ez.Compiler.Syntax
{
	public class FuncCall : Node
	{
		public Node me;

		public WordPath funcPath;
		public FuncDefinition funcDef;

		public List<Node> parameters;

		public bool IsResolved => (funcDef != null);

		public FuncCall(Node context, WordPath funcPath) : base(context)
		{
			this.funcPath = funcPath;
			this.parameters = new List<Node>();
		}

		public override void Parse(in string code, ref Parser parser)
		{
			funcPath = ParseWordPath(code, ref parser);
		}

		public override void Print(int indentation)
		{
			funcPath.Print();
			Console.Write("(");
			var lastIndex = parameters.Count - 1;
			for (int i = 0; i < parameters.Count; ++i)
			{
				parameters[i].Print(0);
				if (i < lastIndex) Console.Write(", ");
			}
			Console.Write(")");
		}
	}
}

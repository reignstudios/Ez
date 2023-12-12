using System;
using System.Collections.Generic;
using Ez.Compiler.Parsing;

namespace Ez.Compiler.Syntax
{
	public class FuncCall : Node
	{
		public Node me;
		public List<Node> arguments;

		public WordPath funcPath;
		public FuncDefinition funcDef;

		public bool IsResolved => (funcDef != null);

		public FuncCall(Node context, Node me, WordPath funcPath) : base(context)
		{
			this.me = me;
			this.arguments = new List<Node>();

			this.funcPath = funcPath;
		}

		public override void Parse(in string code, ref Parser parser)
		{
			parser.ReadNextToken(code);
			//funcPath = ParseWordPath(code, ref parser);
			ParseArguments(code, ref parser);
		}

		public override void Print(int indentation)
		{
			funcPath.Print();
			Console.Write("(");
			var lastIndex = arguments.Count - 1;
			for (int i = 0; i < arguments.Count; ++i)
			{
				arguments[i].Print(0);
				if (i < lastIndex) Console.Write(", ");
			}
			Console.Write(")");
		}

		private void ParseArguments(in string code, ref Parser parser)
		{
			while (!parser.IsComplete(code))
			{
				switch (parser.token.kind)
				{
					case TokenKind.CommaOperator:
						parser.ReadNextToken(code);
						break;

					case TokenKind.ParameterEnd:
						parser.ReadNextToken(code);
						return;

					default:
						var argument = ParseExpression(code, ref parser);
						arguments.Add(argument);
						break;
				}
			}
		}
	}
}

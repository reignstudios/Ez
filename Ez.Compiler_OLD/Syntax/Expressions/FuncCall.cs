using System;
using System.Collections.Generic;
using Ez.Compiler_OLD.Parsing;

namespace Ez.Compiler_OLD.Syntax
{
	public class FuncCall : Node
	{
		public Node me;
		public List<Node> arguments;

		public WordPath funcPath;
		public FuncDefinition funcDef;

		public bool IsResolved => (funcDef != null);

		// ---

		public FuncCall(HasScope context, Node me, WordPath funcPath) : base(context)
		{
			this.me = me;
			this.arguments = new List<Node>();

			this.funcPath = funcPath;
		}

		// ---

		public override void parse(ref Parser parser)
		{
			parser.readNextToken();
			//funcPath = ParseWordPath(code, ref parser);
			parseArguments(ref parser);
		}

		private void parseArguments(ref Parser parser)
		{
			while (!parser.isComplete())
			{
				switch (parser.token.kind)
				{
					case TokenKind.CommaOperator:
						parser.readNextToken();
						break;

					case TokenKind.ParameterEnd:
						parser.readNextToken();
						return;

					default:
						var argument = parser.parseExpression(context);
						this.arguments.Add(argument);
						break;
				}
			}
		}

		// ---

		public override void print(int indentation)
		{
			this.funcPath.print();
			Console.Write("(");
			var lastIndex = this.arguments.Count - 1;
			for (int i = 0; i < this.arguments.Count; ++i)
			{
				this.arguments[i].print(0);
				if (i < lastIndex) Console.Write(", ");
			}
			Console.Write(")");
		}

		// ---

		public override void resolveExpressions()
		{
			Console.Write("---------------------------->>>>");
			this.funcDef = this.context.scope.findFuncDefinition(this.funcPath);
		}

		// ---

		public override TypeDefinition getTypeDefinition()
		{
			return this.funcDef.typeDefinition;
		}
	}
}

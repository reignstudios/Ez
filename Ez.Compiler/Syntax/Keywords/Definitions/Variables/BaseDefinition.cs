using System;
using System.Collections.Generic;
using Ez.Compiler.Parsing;

namespace Ez.Compiler.Syntax
{
	public class BaseDefinition : Definition
	{
		public Word typeName;
		public TypeDefinition typeDef;
		public List<TypeAttribute> typeAttributes;

		public Node assignment;

		public bool IsResolved => (typeDef != null);

		public BaseDefinition(Node context, int index) : base(context, index)
		{
		}

		public override void Parse(in string code, ref Parser parser)
		{
			//parser.ReadNextToken(code);
			SetName(parser.token.GetText(code), parser.token);

			while (!parser.IsComplete(code))
			{
				parser.ReadNextToken(code);
				switch (parser.token.kind)
				{
					case TokenKind.TypeName:
						typeName = new Word(parser.token.GetText(code), parser.token);
						break;

					case TokenKind.EqualOperator:
						parser.ReadNextToken(code);
						assignment = ParseExpression(code, ref parser);
						return;

					default:
						return;
				}
			}
		}

		public override void Print(int indentation)
		{
			Console.Write($"{name}");

			if (typeName.token.kind != TokenKind.Invalid)
			{
				Console.Write($" {typeName}");
			}

			if (assignment != null)
			{
				Console.Write(" = ");
				assignment.Print(0);
				Console.WriteLine();
			}
		}
	}
}

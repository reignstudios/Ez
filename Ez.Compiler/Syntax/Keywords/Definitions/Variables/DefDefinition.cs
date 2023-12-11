using System;
using System.Collections.Generic;
using Ez.Compiler.Parsing;

namespace Ez.Compiler.Syntax
{
	public class DefDefinition : Definition
	{
		public Word typeName;
		public TypeDefinition typeDef;
		public List<TypeAttribute> typeAttributes;

		public bool IsResolved => (typeDef != null);

		public DefDefinition(Node context, int index) : base(context, index)
		{
		}

		public override void Parse(in string code, ref Parser parser)
		{
			parser.ReadNextToken(code);
			SetName(parser.token.GetText(code), parser.token);

			parser.ReadNextToken(code);
			switch (parser.token.kind)
			{
				case TokenKind.TypeName:
					var typeToken = parser.token;
					var typeName = typeToken.GetText(code);
					// TODO
					break;

				case TokenKind.EqualOperator:
					// TODO
					break;

				default:
					// TODO
					break;
			}
		}

		public override void Print(int indentation)
		{
			switch (name.token.kind)
			{
				case TokenKind.TypeName:
					Console.WriteLine($"def {name} {typeName}");
					break;

				case TokenKind.EqualOperator:
					Console.WriteLine($"def {name} = ...");
					break;

				default:
					Console.WriteLine($"def {name}");
					break;
			}
		}
	}
}

using System;
using System.Collections.Generic;
using Ez.Compiler.Parsing;

namespace Ez.Compiler.Syntax
{
	public class BaseDefinition : Definition
	{
		public Word meWord;
		public Word typeName;
		public TypeDefinition typeDefinition;
		public List<TypeMark> typeMarks;

		public Node assignment;

		public bool IsResolved => (typeDefinition != null);

		public BaseDefinition(Node context, int index) : base(context, index)
		{
			typeMarks = new List<TypeMark>();
		}

		public override void Parse(in string code, ref Parser parser)
		{
			ParseName(code, ref parser);
			ParseTypeAndAssignment(code, ref parser);
		}

		public override void Print(int indentation)
		{
			if (meWord.token.kind != TokenKind.Invalid)
			{
				Console.Write("me.");
			}

			Console.Write($"{name}");

			if (typeName.token.kind != TokenKind.Invalid)
			{
				Console.Write($" {typeName}");
			}

			if (assignment != null)
			{
				Console.Write(" = ");
				assignment.Print(0);
			}
		}

		private void ParseName(in string code, ref Parser parser)
		{
			while (!parser.IsComplete(code))
			{
				switch (parser.token.kind)
				{
					case TokenKind.MeKeyword:
						if (meWord.token.kind != TokenKind.Invalid) throw new Exception("Unexpected keyword `me` in base definition");
						meWord = new Word(parser.token.GetText(code), parser.token);
						
						parser.ReadNextToken(code);
						if (parser.token.kind != TokenKind.DotOperator) throw new Exception($"Expected `.` operator after `me` but found: {parser.token.kind}");

						parser.ReadNextToken(code);
						break;

					case TokenKind.Name:
						SetName(parser.token.GetText(code), parser.token);
						return;

					default:
						throw new Exception($"Unexpected syntax token in base definition: {parser.token.kind}");
				}
			}
		}

		private void ParseTypeAndAssignment(in string code, ref Parser parser)
		{
			while (!parser.IsComplete(code))
			{
				parser.ReadNextToken(code);
				switch (parser.token.kind)
				{
					case TokenKind.TypeName:
						if (typeName.token.kind != TokenKind.Invalid) throw new Exception("Unexpected type name in base definition");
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
	}
}

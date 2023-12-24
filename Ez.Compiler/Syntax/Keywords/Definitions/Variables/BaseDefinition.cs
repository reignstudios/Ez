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

		// ---

		public BaseDefinition(HasScope context) : base(context)
		{
			typeMarks = new List<TypeMark>();
		}

		// ---

		public override void parse(ref Parser parser)
		{
			parseName(ref parser);
			parseTypeAndAssignment(ref parser);
		}

		private void parseName(ref Parser parser)
		{
			while (!parser.isComplete())
			{
				switch (parser.token.kind)
				{
					case TokenKind.MeKeyword:
						if (meWord.token.kind != TokenKind.Invalid) throw new Exception("Unexpected keyword `me` in base definition");
						meWord = new Word(parser.getText(), parser.token);

						parser.readNextToken();
						if (parser.token.kind != TokenKind.DotOperator) throw new Exception($"Expected `.` operator after `me` but found: {parser.token.kind}");

						parser.readNextToken();
						break;

					case TokenKind.Name:
						setName(parser.getText(), parser.token);
						return;

					default:
						throw new Exception($"Unexpected syntax token in base definition: {parser.token.kind}");
				}
			}
		}

		private void parseTypeAndAssignment(ref Parser parser)
		{
			while (!parser.isComplete())
			{
				parser.readNextToken();
				switch (parser.token.kind)
				{
					case TokenKind.TypeName:
						if (typeName.token.kind != TokenKind.Invalid) throw new Exception("Unexpected type name in base definition");
						typeName = new Word(parser.getText(), parser.token);
						break;

					case TokenKind.EqualOperator:
						parser.readNextToken();
						assignment = parser.parseExpression(context);
						return;

					default:
						return;
				}
			}
		}

		// ---

		public override void print(int indentation)
		{
			var hasMe = (meWord.token.kind != TokenKind.Invalid);
			var hasType = (typeName.token.kind != TokenKind.Invalid);
			var hasAssignment = (assignment != null);

			// Me
			if (hasMe) Console.Write("me.");

			// Name
			Console.Write($"{name}");

			// Type
			if (hasType) Console.Write($" {typeName}");

			// Assignment
			if (hasAssignment)
			{
				Console.Write(" = ");
				assignment.print(0);
			}
		}

		// ---

		public override void resolveVarDefinitions()
		{
			if (typeName.token.kind == TokenKind.Invalid)
			{
				typeDefinition = context.scope.findTypeDefinition(typeName);
			}
			else if (assignment != null)
			{
				assignment.resolveExpressions();
				typeDefinition = assignment.getTypeDefinition();
			}
			else
			{
				throw new Exception($"Failed to resolve definition `{name}`");
			}
		}
	}
}

using System;
using System.Collections.Generic;
using Ez.Compiler_OLD.Parsing;

namespace Ez.Compiler_OLD.Syntax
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
			this.typeMarks = new List<TypeMark>();
		}

		// ---

		public override void parse(ref Parser parser)
		{
			this.parseName(ref parser);
			this.parseTypeAndAssignment(ref parser);
		}

		private void parseName(ref Parser parser)
		{
			while (!parser.isComplete())
			{
				switch (parser.token.kind)
				{
					case TokenKind.MeKeyword:
						if (this.meWord.token.kind != TokenKind.Invalid) throw new Exception("Unexpected keyword `me` in base definition");
						this.meWord = new Word(parser.getText(), parser.token);

						parser.readNextToken();
						if (parser.token.kind != TokenKind.DotOperator) throw new Exception($"Expected `.` operator after `me` but found: {parser.token.kind}");

						parser.readNextToken();
						break;

					case TokenKind.Name:
						this.setName(parser.getText(), parser.token);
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
						if (this.typeName.token.kind != TokenKind.Invalid) throw new Exception("Unexpected type name in base definition");
						this.typeName = new Word(parser.getText(), parser.token);
						break;

					case TokenKind.EqualOperator:
						parser.readNextToken();
						this.assignment = parser.parseExpression(context);
						return;

					default:
						return;
				}
			}
		}

		// ---

		public override void print(int indentation)
		{
			var hasMe = (this.meWord.token.kind != TokenKind.Invalid);
			var hasType = (this.typeName.token.kind != TokenKind.Invalid);
			var hasAssignment = (this.assignment != null);

			// Me
			if (hasMe) Console.Write("me.");

			// Name
			Console.Write($"{this.name}");

			// Type
			if (hasType) Console.Write($" {this.typeName}");

			// Assignment
			if (hasAssignment)
			{
				Console.Write(" = ");
				this.assignment.print(0);
			}
		}

		// ---

		public override void resolveVarDefinitions()
		{
			if (this.typeName.token.kind == TokenKind.Invalid)
			{
				this.typeDefinition = this.context.scope.findTypeDefinition(this.typeName);
			}
			else if (this.assignment != null)
			{
				this.assignment.resolveExpressions();
				this.typeDefinition = this.assignment.getTypeDefinition();
			}
			else
			{
				throw new Exception($"Failed to resolve definition `{this.name}`");
			}
		}
	}
}

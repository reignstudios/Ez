using System;
using Ez.Compiler_OLD.Parsing;

namespace Ez.Compiler_OLD.Syntax
{
	public enum TypeMark
	{
		NotMine,
		MaybeNil
		// StaticList,
		// DynamicList
	}

	public abstract class TypeDefinition : Definition, HasScope
	{
		//public TypeDef baseDef;
		//public TypeName baseName;

		public Scope scope { get; private set; }

		// ---

		public TypeDefinition(HasScope context) : base(context)
		{
			this.scope = new Scope(this);
		}

		// ---

		public override void parse(ref Parser parser)
		{
			parser.readNextToken();
			if (parser.token.kind != TokenKind.TypeName) throw new Exception($"Expected type name but found: {parser.token.kind}");
			this.setName(parser.getText(), parser.token);

			parser.readNextToken();
			switch (parser.token.kind)
			{
				case TokenKind.BlockStart:
					parser.readNextToken();
					// TODO: Parse indent block.
					break;

				case TokenKind.BraceStart:
					parser.readNextToken();
					this.scope.parse(ref parser);
					break;

				default:
					throw new Exception($"Unexpected syntax token in type definition: {parser.token.kind}");
			}
		}

		public override void print(int indentation)
		{
			Console.Write($"{name} ");
			this.scope.print(indentation);
		}

		// ---

		public override void resolveTypeDefinitions() => this.scope.resolveTypeDefinitions();
		public override void resolveExpressions() => this.scope.resolveAllStatements();
	}
}

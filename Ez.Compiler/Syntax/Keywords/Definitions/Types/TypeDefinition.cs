using System;
using Ez.Compiler.Parsing;

namespace Ez.Compiler.Syntax
{
	public enum TypeAttribute
	{
		NotMine,
		MaybeNil
		// StaticList,
		// DynamicList
	}

	public abstract class TypeDefinition : Definition
	{
		//public TypeDef baseDef;
		//public TypeName baseName;

		public Scope scope { get; private set; }

		public TypeDefinition(Node context, int index) : base(context, index)
		{
			scope = new Scope(this);
		}

		public override void Parse(in string code, ref Parser parser)
		{
			parser.ReadNextToken(code);
			SetName(parser.token.GetText(code), parser.token);

			parser.ReadNextToken(code);
			switch (parser.token.kind)
			{
				case TokenKind.BlockStart:
					parser.ReadNextToken(code);
					// TODO: Parse indent block.
					break;

				case TokenKind.BraceStart:
					parser.ReadNextToken(code);
					scope.Parse(code, ref parser);
					break;

				default:
					throw new Exception($"Unexpected syntax token in type definition: {parser.token.kind}");
			}
		}

		public override void Print(int indentation)
		{
			Console.Write($"{name} ");
			scope.Print(indentation);
		}
	}
}

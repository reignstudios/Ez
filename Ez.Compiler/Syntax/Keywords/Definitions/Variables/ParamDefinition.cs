using System;
using System.Collections.Generic;
using Ez.Compiler.Parsing;

namespace Ez.Compiler.Syntax
{
	public class ParamDefinition : BaseDefinition
	{
		//public Word name;
		////public List<Attribute> attributes;

		//public Word typeName;
		//public TypeDefinition typeDef;
		//public List<TypeAttribute> typeAttributes;

		//public bool IsResolved => (typeDef != null);

		public ParamDefinition(Node context, int index) : base(context, index)
		{
			//typeAttributes = new List<TypeAttribute>();
		}

		//public override void Parse(in string code, ref Parser parser)
		//{
		//	name = new Word(parser.token.GetText(code), parser.token);

		//	parser.ReadNextToken(code);
		//	switch (parser.token.kind)
		//	{
		//		case TokenKind.TypeName:
		//			typeName = new Word(parser.token.GetText(code), parser.token);
		//			parser.ReadNextToken(code);
		//			return;

		//		default:
		//			throw new Exception($"Unexpected syntax token in parameter: {parser.token.kind}");
		//	}
		//}

		//public override void Print(int indentation)
		//{
		//	Console.Write($"{name} {typeName}");
		//}
	}
}

using System;
using System.Collections.Generic;
using Ez.Compiler.Parsing;

namespace Ez.Compiler.Syntax
{
	public abstract class CallDefinition : Definition
	{
		public ParamDefinition self;
		public List<ParamDefinition> parameters;

		public Word typeName;
		public TypeDefinition typeDef;
		public Scope scope { get; private set; }

		public CallDefinition(Node context, int index) : base(context, index)
		{
			parameters = new List<ParamDefinition>();
			scope = new Scope(this);
		}

		public override void Parse(in string code, ref Parser parser)
		{
			parser.ReadNextToken(code);
			SetName(parser.token.GetText(code), parser.token);

			parser.ReadNextToken(code);
			while (!parser.IsComplete(code))
			{
				switch (parser.token.kind)
				{
					case TokenKind.ParameterStart:
						parser.ReadNextToken(code);
						ParseParameters(code, ref parser);
						break;

					case TokenKind.ReturnTypeOpeartor:
						parser.ReadNextToken(code);
						typeName = new Word(parser.token.GetText(code), parser.token);
						parser.ReadNextToken(code);
						break;

					case TokenKind.BlockStart:
						parser.ReadNextToken(code);
						throw new Exception("TODO: Parse block");

					case TokenKind.BraceStart:
						parser.ReadNextToken(code);
						scope.Parse(code, ref parser);
						return;

					default:
						throw new Exception($"Unexpected syntax token in function definition: {parser.token.kind}");
				}
			}
		}

		private void ParseParameters(in string code, ref Parser parser)
		{
			while (!parser.IsComplete(code))
			{
				switch (parser.token.kind)
				{
					case TokenKind.Name:
						var parameter = new ParamDefinition(this);
						parameter.Parse(code, ref parser);
						parameters.Add(parameter);
						break;

					case TokenKind.ParameterEnd:
						parser.ReadNextToken(code);
						return;

					default:
						throw new Exception($"Unexpected syntax token in parameters: {parser.token.kind}");
				}
			}
		}

		public override void Print(int indentation)
		{
			Console.Write($"{name}(");
			foreach (var parameter in parameters) parameter.Print(0);
			Console.Write(") ");

			if (typeName.text != null)
			{
				Console.Write($"-> {typeName} ");
			}

			scope.Print(indentation);
		}
	}
}

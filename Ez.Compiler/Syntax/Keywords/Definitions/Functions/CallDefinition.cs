using System;
using System.Collections.Generic;
using Ez.Compiler.Parsing;

namespace Ez.Compiler.Syntax
{
	public abstract class CallDefinition : Definition
	{
		public Word meWord;
		public Node me;
		public List<ParamDefinition> parameters;

		public Word typeName;
		public TypeDefinition typeDefinition;
		public Scope scope { get; private set; }

		public CallDefinition(Node context, int index, Node me) : base(context, index)
		{
			this.me = me;
			this.parameters = new List<ParamDefinition>();
			this.scope = new Scope(this);
		}

		public override void Parse(in string code, ref Parser parser)
		{
			parser.ReadNextToken(code);
			ParseName(code, ref parser);
			ParseParamsAndBody(code, ref parser);
		}

		private void ParseName(in string code, ref Parser parser)
		{
			while (!parser.IsComplete(code))
			{
				switch (parser.token.kind)
				{
					case TokenKind.MeKeyword:
						if (meWord.token.kind != TokenKind.Invalid) throw new Exception("Unexpected keyword `me` in call definition");
						meWord = new Word(parser.token.GetText(code), parser.token);

						parser.ReadNextToken(code);
						if (parser.token.kind != TokenKind.DotOperator) throw new Exception($"Expected `.` operator after `me` but found: {parser.token.kind}");

						parser.ReadNextToken(code);
						break;

					case TokenKind.Name:
						SetName(parser.token.GetText(code), parser.token);
						parser.ReadNextToken(code);
						return;

					case TokenKind.ParameterStart:
						return;

					default:
						throw new Exception($"Unexpected syntax token in call definition: {parser.token.kind}");

				}
			}
		}

		private void ParseParamsAndBody(in string code, ref Parser parser)
		{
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
					case TokenKind.CommaOperator:
						parser.ReadNextToken(code);
						break;

					case TokenKind.ParameterEnd:
						parser.ReadNextToken(code);
						return;

					default:
						var param = new ParamDefinition(context, parameters.Count);
						param.Parse(code, ref parser);
						parameters.Add(param);
						break;
				}
			}
		}

		public override void Print(int indentation)
		{
			if (meWord.token.kind != TokenKind.Invalid)
			{
				Console.Write(" me.");
			}
			else
			{
				Console.Write(" ");
			}

			if (name.token.kind != TokenKind.Invalid)
			{
				Console.Write(name);
			}
			
			Console.Write("(");
			var paramLastIndex = parameters.Count - 1;
			for (int i = 0; i < parameters.Count; ++i)
			{
				parameters[i].Print(0);

				if (i < paramLastIndex) Console.Write(", ");
			}
			Console.Write(") ");

			if (typeName.token.kind != TokenKind.Invalid)
			{
				Console.Write($"-> {typeName} ");
			}

			scope.Print(indentation);
		}
	}
}

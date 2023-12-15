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

		public CallDefinition(Node context, Node me) : base(context)
		{
			this.me = me;
			this.parameters = new List<ParamDefinition>();
			this.scope = new Scope(this);
		}

		public override void parse(ref Parser parser)
		{
			parser.readNextToken();
			parseName(ref parser);
			parseParamsAndBody(ref parser);
		}

		private void parseName(ref Parser parser)
		{
			while (!parser.isComplete())
			{
				switch (parser.token.kind)
				{
					case TokenKind.MeKeyword:
						if (meWord.token.kind != TokenKind.Invalid) throw new Exception("Unexpected keyword `me` in call definition");
						meWord = new Word(parser.getText(), parser.token);

						parser.readNextToken();
						if (parser.token.kind != TokenKind.DotOperator) throw new Exception($"Expected `.` operator after `me` but found: {parser.token.kind}");

						parser.readNextToken();
						break;

					case TokenKind.Name:
						setName(parser.getText(), parser.token);
						parser.readNextToken();
						return;

					case TokenKind.ParameterStart:
						return;

					default:
						throw new Exception($"Unexpected syntax token in call definition: {parser.token.kind}");

				}
			}
		}

		private void parseParamsAndBody(ref Parser parser)
		{
			while (!parser.isComplete())
			{
				switch (parser.token.kind)
				{
					case TokenKind.ParameterStart:
						parser.readNextToken();
						parseParameters(ref parser);
						break;

					case TokenKind.ReturnTypeOpeartor:
						parser.readNextToken();
						typeName = new Word(parser.getText(), parser.token);
						parser.readNextToken();
						break;

					case TokenKind.BlockStart:
						parser.readNextToken();
						throw new Exception("TODO: Parse block");

					case TokenKind.BraceStart:
						parser.readNextToken();
						scope.parse(ref parser);
						return;

					default:
						throw new Exception($"Unexpected syntax token in function definition: {parser.token.kind}");
				}
			}
		}

		private void parseParameters(ref Parser parser)
		{
			while (!parser.isComplete())
			{
				switch (parser.token.kind)
				{
					case TokenKind.CommaOperator:
						parser.readNextToken();
						break;

					case TokenKind.ParameterEnd:
						parser.readNextToken();
						return;

					default:
						var param = new ParamDefinition(context);
						param.parse(ref parser);
						parameters.Add(param);
						break;
				}
			}
		}

		public override void print(int indentation)
		{
			var hasMe = (meWord.token.kind != TokenKind.Invalid);
			var hasName = (name.token.kind != TokenKind.Invalid);
			var hasType = (typeName.token.kind != TokenKind.Invalid);
			var hasParams = (parameters.Count > 0);

			// Me
			if (hasMe) Console.Write(" me.");

			// Name
			if (hasName)
			{
				if (hasMe) Console.Write(name);
				else Console.Write($" {name}");
			}
			
			// Parameters
			if (hasParams)
			{
				Console.Write("(");
				var paramLastIndex = parameters.Count - 1;
				for (int i = 0; i < parameters.Count; ++i)
				{
					parameters[i].print(0);

					if (i < paramLastIndex) Console.Write(", ");
				}
				Console.Write(") ");
			}
			else
			{
				Console.Write("() ");
			}

			// Return Type
			if (hasType) Console.Write($"-> {typeName} ");

			// Scope
			scope.print(indentation);
		}

		public override void resolve()
		{
			if (typeName.token.kind != TokenKind.Invalid)
			{
				// TODO: Look for explicit type definition.
				throw new NotImplementedException();
			}
			else
			{
				// TODO: Analyse assignment for type definition.
				throw new NotImplementedException();
			}
		}
	}
}

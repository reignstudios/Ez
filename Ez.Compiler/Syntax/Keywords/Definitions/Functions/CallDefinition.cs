using System;
using System.Collections.Generic;
using Ez.Compiler_OLD.Parsing;

namespace Ez.Compiler_OLD.Syntax
{
	public abstract class CallDefinition : Definition, HasScope
	{
		public Word meWord;
		public Node meNode;
		public List<ParamDefinition> parameters;

		public Word typeName;
		public TypeDefinition typeDefinition;

		public Scope scope { get; private set; }

		// ---

		public CallDefinition(HasScope context, Node meNode) : base(context)
		{
			this.meNode = meNode;
			this.parameters = new List<ParamDefinition>();
			this.scope = new Scope(this);
		}

		// ---

		public override void parse(ref Parser parser)
		{
			parser.readNextToken();
			this.parseName(ref parser);
			this.parseParamsAndBody(ref parser);
		}

		private void parseName(ref Parser parser)
		{
			while (!parser.isComplete())
			{
				switch (parser.token.kind)
				{
					case TokenKind.MeKeyword:
						if (this.meWord.token.kind != TokenKind.Invalid) throw new Exception("Unexpected keyword `me` in call definition");
						this.meWord = new Word(parser.getText(), parser.token);

						parser.readNextToken();
						if (parser.token.kind != TokenKind.DotOperator) throw new Exception($"Expected `.` operator after `me` but found: {parser.token.kind}");

						parser.readNextToken();
						break;

					case TokenKind.Name:
						this.setName(parser.getText(), parser.token);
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
						this.parseParameters(ref parser);
						break;

					case TokenKind.ReturnTypeOpeartor:
						parser.readNextToken();
						this.typeName = new Word(parser.getText(), parser.token);
						parser.readNextToken();
						break;

					case TokenKind.BlockStart:
						parser.readNextToken();
						throw new Exception("TODO: Parse block");

					case TokenKind.BraceStart:
						parser.readNextToken();
						this.scope.parse(ref parser);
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
						this.parameters.Add(param);
						break;
				}
			}
		}

		// ---

		public override void print(int indentation)
		{
			var hasMe = (this.meWord.token.kind != TokenKind.Invalid);
			var hasName = (this.name.token.kind != TokenKind.Invalid);
			var hasType = (this.typeName.token.kind != TokenKind.Invalid);
			var hasParams = (this.parameters.Count > 0);

			// Me
			if (hasMe) Console.Write(" me.");

			// Name
			if (hasName)
			{
				if (hasMe) Console.Write(this.name);
				else Console.Write($" {this.name}");
			}
			
			// Parameters
			if (hasParams)
			{
				Console.Write("(");
				var paramLastIndex = this.parameters.Count - 1;
				for (int i = 0; i < this.parameters.Count; ++i)
				{
					this.parameters[i].print(0);

					if (i < paramLastIndex) Console.Write(", ");
				}
				Console.Write(") ");
			}
			else
			{
				Console.Write("() ");
			}

			// Return Type
			if (hasType) Console.Write($"-> {this.typeName} ");

			// Scope
			this.scope.print(indentation);
		}

		// ---

		public override void resolveFuncDefinitions() => this.typeDefinition = this.context.scope.findTypeDefinition(this.typeName);
		public override void resolveExpressions() => this.scope.resolveAllStatements();
	}
}

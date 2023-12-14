using System;
using System.Collections.Generic;
using Ez.Compiler.Parsing;

namespace Ez.Compiler.Syntax
{
	public abstract class Node : CanParse
	{
		public Node context;

		public Node(Node context)
		{
			this.context = context;
		}

		public abstract void parse(ref Parser parser);
		public abstract void print(int indentation);
		//public abstract void Resolve();

		public WordPath parseWordPath(ref Parser parser)
		{
			var path = new WordPath();
			path.words = new List<Word>();

			//Console.Write("... ");
			while (!parser.isComplete())
			{
				switch (parser.token.kind)
				{
					case TokenKind.Name:
					case TokenKind.TypeName:
					case TokenKind.MeKeyword:
						var tokenText = parser.getText();
						path.words.Add(new Word(tokenText, parser.token));

						parser.readNextToken();
						if (parser.token.kind == TokenKind.DotOperator)
						{
							parser.readNextToken();
						}
						else
						{
							return path;
						}
						break;

					default:
						throw new Exception($"Unexpected syntax token in word path: {parser.token.kind}");
				}
			}

			throw new Exception("Unexpected end of word path");
		}

		public Node parseExpression(ref Parser parser)
		{
			Node exprNode;
			WordPath wordPath;
			switch (parser.token.kind)
			{
				case TokenKind.Name:
				case TokenKind.TypeName:
				case TokenKind.MeKeyword:
					wordPath = parseWordPath(ref parser);
					if (parser.token.kind == TokenKind.ParameterStart)
					{
						var funcCall = new FuncCall(context, null, wordPath); // TODO: Parse `me` node.
						funcCall.parse(ref parser);
						exprNode = funcCall;
						//parser.ReadNextToken(code);
					}
					else
					{
						var identifier = new Identifier(context, wordPath);
						exprNode = identifier;
						//parser.ReadNextToken(code);
					}
					break;

				case TokenKind.IntLiteral:
					var intToken = parser.token;
					var intText = parser.getText();
					var intValue = int.Parse(intText);
					parser.readNextToken();
					return new IntLiteral(context, intToken, intValue);

				case TokenKind.NumLiteral:
					var numToken = parser.token;
					var numText = parser.getText();
					var numValue = double.Parse(numText);
					parser.readNextToken();
					return new NumLiteral(context, numToken, numValue);

				case TokenKind.TextLiteral:
					var textToken = parser.token;
					var textValue = parser.getText();
					parser.readNextToken();
					return new TextLiteral(context, textToken, textValue);

				default:
					throw new Exception($"Unexpected syntax token in expression: {parser.token.kind}");
			}

			switch (parser.token.kind)
			{
				case TokenKind.EqualOperator:
				case TokenKind.NotEqualOperator:

				case TokenKind.PlusOperator:
				case TokenKind.MinusOperator:
				case TokenKind.MultiplyOperator:
				case TokenKind.DivideOperator:

				case TokenKind.PlusEqualOperator:
				case TokenKind.MinusEqualOperator: 
				case TokenKind.MultiplyEqualOperator:
				case TokenKind.DivideEqualOperator:

				case TokenKind.LessThanOperator:
				case TokenKind.GreaterThanOperator:

				case TokenKind.LessThanOrEqualOperator:
				case TokenKind.GreaterThanOrEqualOperator:
					return parseOperator(ref parser, exprNode);

				default:
					return exprNode;
			}
		}

		private Node parseOperator(ref Parser parser, Node leftHand)
		{
			var operatorToken = parser.token;

			parser.readNextToken();

			var rightHand = parseExpression(ref parser);

			//parser.ReadNextToken(code);

			return new Operator(context, operatorToken, leftHand, rightHand);
		}
	}
}

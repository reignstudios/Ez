using System;
using System.Collections.Generic;
using Ez.Compiler.Parsing;

namespace Ez.Compiler.Syntax
{
	public abstract class Node : IParsable
	{
		public Node context;

		public Node(Node context)
		{
			this.context = context;
		}

		public abstract void Parse(in string code, ref Parser parser);
		public abstract void Print(int indentation);
		//public abstract void Resolve();

		public WordPath ParseWordPath(in string code, ref Parser parser)
		{
			var path = new WordPath();
			path.words = new List<Word>();

			//Console.Write("... ");
			while (!parser.IsComplete(code))
			{
				switch (parser.token.kind)
				{
					case TokenKind.Name:
					case TokenKind.TypeName:
						var tokenText = parser.token.GetText(code);
						path.words.Add(new Word(tokenText, parser.token));
						Console.Write($"{tokenText}");

						parser.ReadNextToken(code);
						if (parser.token.kind == TokenKind.DotOperator)
						{
							Console.Write('.');
							parser.ReadNextToken(code);
						}
						else
						{
							Console.WriteLine();
							return path;
						}
						break;

					default:
						throw new Exception($"Unexpected syntax token in expression: {parser.token.kind}");
				}
			}

			throw new Exception("Unexpected end of word path");
		}

		public Node ParseExpression(in string code, ref Parser parser)
		{
			Node exprNode;
			WordPath wordPath;
			switch (parser.token.kind)
			{
				case TokenKind.Name:
				case TokenKind.TypeName:
					wordPath = ParseWordPath(code, ref parser);
					if (parser.token.kind == TokenKind.ParameterStart)
					{
						exprNode = new FuncCall(context, wordPath);
						//parser.ReadNextToken(code);
					}
					else
					{
						exprNode = new Identifier(context, wordPath);
						//parser.ReadNextToken(code);
					}
					break;

				case TokenKind.IntLiteral:
					var intToken = parser.token;
					var intValue = int.Parse(intToken.GetText(code));
					parser.ReadNextToken(code);
					return new IntLiteral(context, intToken, intValue);

				case TokenKind.NumLiteral:
					var numToken = parser.token;
					var numValue = double.Parse(numToken.GetText(code));
					parser.ReadNextToken(code);
					return new NumLiteral(context, numToken, numValue);

				case TokenKind.TextLiteral:
					var textToken = parser.token;
					var textValue = textToken.GetText(code);
					parser.ReadNextToken(code);
					return new TextLiteral(context, textToken, textValue);

				default:
					throw new Exception($"Unexpected syntax token in character: {parser.token.kind}");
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
					return ParseOperator(code, ref parser, exprNode);

				default:
					return exprNode;
			}
		}

		private Node ParseOperator(in string code, ref Parser parser, Node leftHand)
		{
			var operatorToken = parser.token;

			parser.ReadNextToken(code);

			var rightHand = ParseExpression(code, ref parser);

			//parser.ReadNextToken(code);

			return new Operator(context, operatorToken, leftHand, rightHand);
		}
	}
}

using System;
using System.Collections.Generic;
using Ez.Compiler_OLD.Syntax;

namespace Ez.Compiler_OLD.Parsing
{
	public struct Parser
	{
		public int index { get; private set; }
		public int line { get; private set; }
		public int lineIndex { get; private set; } // TODO: Index of line start.
		public int lineOffset { get; private set; } // TODO: Offset of index relative to line.

		public Module module { get; private set; }
		public Token token { get; private set; }

		public Parser(Module module)
		{
			this.index = 0;
			this.line = 0;
			this.lineIndex = 0;
			this.lineOffset = 0;

			this.module = module;
			this.token = new Token(TokenKind.Invalid);
		}

		public bool isComplete()
		{
			return (this.index < 0) || (this.index >= this.module.code.Length);
		}

		public string getText()
		{
			return this.token.getText(this.module.code);
		}

		public void readNextToken()
		{
			// Return if invlid index.
			if (this.index < 0 || this.index >= this.module.code.Length)
			{
				return;
			}

			// Skip blank space.
			char charAtIndex = this.module.code[index];
			while (this.index < this.module.code.Length)
			{
				charAtIndex = this.module.code[index];
				if (this.isWhitespaceCharacter(charAtIndex)) this.skipWhitespace();
				else if (this.isCommentCharacter(charAtIndex)) this.skipComment();
				else break;
			}

			// Return if end.
			if (this.isComplete())
			{
				return;
			}

			// Read token.
			if (this.isWordCharacter(charAtIndex))
			{
				this.token = this.readWord();
				return;
			}
			else if (isNumericCharacter(charAtIndex))
			{
				this.token = this.readNumeric();
				return;
			}
			else if (isTextCharacter(charAtIndex))
			{
				this.token = this.readText();
				return;
			}
			else if (isOperatorCharacter(charAtIndex))
			{
				this.token = this.readOperator();
				return;
			}
			else if (isBlockCharacter(charAtIndex))
			{
				this.token = this.readBlock();
				return;
			}

			throw new Exception($"Failed to read next token: '{charAtIndex}' - Line: {line}");
		}

		#region Character Checks
		private bool isWhitespaceCharacter(char character)
		{
			switch (character)
			{
				case ' ':
				case '\t':
				case '\r':
				case '\n': return true;
				default: return false;
			}
		}

		private bool isNewLineCharacter(char character)
		{
			switch (character)
			{
				case '\r':
				case '\n': return true;
				default: return false;
			}
		}

		private bool isCommentCharacter(char character)
		{
			switch (character)
			{
				case '#': return true;
				default: return false;
			}
		}

		private bool isWordCharacter(char character)
		{
			return
				character == '_' ||
				isWordLowerCharacter(character) ||
				isWordUpperCharacter(character);
		}

		private static bool isWordLowerCharacter(char character)
		{
			switch (character)
			{
				case 'a':
				case 'b':
				case 'c':
				case 'd':
				case 'e':
				case 'f':
				case 'g':
				case 'h':
				case 'i':
				case 'j':
				case 'k':
				case 'l':
				case 'm':
				case 'n':
				case 'o':
				case 'p':
				case 'q':
				case 'r':
				case 's':
				case 't':
				case 'u':
				case 'v':
				case 'w':
				case 'x':
				case 'y':
				case 'z': return true;
				default:  return false;
			}
		}

		private static bool isWordUpperCharacter(char character)
		{
			switch (character)
			{
				case 'A':
				case 'B':
				case 'C':
				case 'D':
				case 'E':
				case 'F':
				case 'G':
				case 'H':
				case 'I':
				case 'J':
				case 'K':
				case 'L':
				case 'M':
				case 'N':
				case 'O':
				case 'P':
				case 'Q':
				case 'R':
				case 'S':
				case 'T':
				case 'U':
				case 'V':
				case 'W':
				case 'X':
				case 'Y':
				case 'Z': return true;
				default: return false;
			}
		}

		private static bool isNumericCharacter(char character)
		{
			switch (character)
			{
				case '0':
				case '1':
				case '2':
				case '3':
				case '4':
				case '5':
				case '6':
				case '7':
				case '8':
				case '9': return true;
				default: return false;
			}
		}

		private static bool isTextCharacter(char character)
		{
			switch (character)
			{
				case '"': return true;
				default: return false;
			}
		}

		private static bool isOperatorCharacter(char character)
		{
			switch (character)
			{
				case '=':

				case '*':
				case '-':
				case '+':
				case '/':

				//case '%':
				//case '^':

				case ',':
				case '.':

				case '<':
				case '>':

				case '!':
				case '?': return true;
				default: return false;
			}
		}

		private static bool isBlockCharacter(char character)
		{
			switch (character)
			{
				case '(':
				case ')':
				case '[':
				case ']':
				case '{':
				case '}':
				case ':': return true;
				default: return false;
			}
		}
		#endregion

		#region Reading
		private void skipWhitespace()
		{
			while (!this.isComplete() && isWhitespaceCharacter(this.module.code[this.index]))
			{
				if (isNewLineCharacter(this.module.code[index])) this.line++;
				this.index++;
			}
		}

		private void skipComment()
		{
			while (!this.isComplete() && !isNewLineCharacter(this.module.code[this.index])) this.index++;
			this.index++;
			this.line++;
		}

		private Token readWord()
		{
			var isTypeName = isWordUpperCharacter(this.module.code[this.index]);

			var wordStartIndex = this.index;
			while (!isComplete() && (isWordCharacter(this.module.code[this.index]) || isNumericCharacter(this.module.code[this.index]))) this.index++;
			var wordStopIndex = this.index;

			if (isTypeName)
			{
				return new Token(TokenKind.TypeName, this.line, 0, wordStartIndex, wordStopIndex);
			}
			else
			{
				var word = this.module.code.Substring(wordStartIndex, wordStopIndex - wordStartIndex);
				switch (word)
				{
					case "me": return new Token(TokenKind.MeKeyword, this.line, 0, wordStartIndex, wordStopIndex);

					case "use": return new Token(TokenKind.UseKeyword, this.line, 0, wordStartIndex, wordStopIndex);
					case "def": return new Token(TokenKind.DefKeyword, this.line, 0, wordStartIndex, wordStopIndex);
					case "var": return new Token(TokenKind.VarKeyword, this.line, 0, wordStartIndex, wordStopIndex);
					
					case "init": return new Token(TokenKind.InitKeyword, this.line, 0, wordStartIndex, wordStopIndex);
					case "func": return new Token(TokenKind.FuncKeyword, this.line, 0, wordStartIndex, wordStopIndex);
					
					case "struct": return new Token(TokenKind.StructKeyword, this.line, 0, wordStartIndex, wordStopIndex);
					case "object": return new Token(TokenKind.ObjectKeyword, this.line, 0, wordStartIndex, wordStopIndex);

					case "if": return new Token(TokenKind.IfStatement, this.line, 0, wordStartIndex, wordStopIndex);
					case "else": return new Token(TokenKind.ElseStatement, this.line, 0, wordStartIndex, wordStopIndex);
					case "for": return new Token(TokenKind.ForStatement, this.line, 0, wordStartIndex, wordStopIndex);
					case "return": return new Token(TokenKind.ReturnStatement, this.line, 0, wordStartIndex, wordStopIndex);

					default: return new Token(TokenKind.Name, this.line, 0, wordStartIndex, wordStopIndex);
				}
			}
		}

		private Token readOperator()
		{
			var opStartIndex = this.index;
			while (!this.isComplete() && isOperatorCharacter(this.module.code[this.index])) this.index++;
			var opStopIndex = this.index;

			var op = this.module.code.Substring(opStartIndex, opStopIndex - opStartIndex);
			switch (op)
			{
				case ".": return new Token(TokenKind.DotOperator, this.line, 0, opStartIndex, opStopIndex);
				case ",": return new Token(TokenKind.CommaOperator, this.line, 0, opStartIndex, opStopIndex);

				case "!": return new Token(TokenKind.ExclamationMark, this.line, 0, opStartIndex, opStopIndex);
				case "?": return new Token(TokenKind.QuestionMark, this.line, 0, opStartIndex, opStopIndex);

				case "+": return new Token(TokenKind.PlusOperator, this.line, 0, opStartIndex, opStopIndex);
				case "-": return new Token(TokenKind.MinusOperator, this.line, 0, opStartIndex, opStopIndex);
				case "*": return new Token(TokenKind.MultiplyOperator, this.line, 0, opStartIndex, opStopIndex);
				case "/": return new Token(TokenKind.DivideOperator, this.line, 0, opStartIndex, opStopIndex);

				//case "%": return new Token(TokenKind.ModuloOperator, line, 0, opStartIndex, opStopIndex);
				//case "^": return new Token(TokenKind.PowerOperator, line, 0, opStartIndex, opStopIndex);

				case "=": return new Token(TokenKind.EqualOperator, this.line, 0, opStartIndex, opStopIndex);
				case "!=": return new Token(TokenKind.NotEqualOperator, this.line, 0, opStartIndex, opStopIndex);
				case "+=": return new Token(TokenKind.PlusEqualOperator, this.line, 0, opStartIndex, opStopIndex);
				case "-=": return new Token(TokenKind.MinusEqualOperator, this.line, 0, opStartIndex, opStopIndex);
				case "*=": return new Token(TokenKind.MultiplyEqualOperator, this.line, 0, opStartIndex, opStopIndex);
				case "/=": return new Token(TokenKind.DivideEqualOperator, this.line, 0, opStartIndex, opStopIndex);

				case "<": return new Token(TokenKind.LessThanOperator, this.line, 0, opStartIndex, opStopIndex);
				case ">": return new Token(TokenKind.GreaterThanOperator, this.line, 0, opStartIndex, opStopIndex);

				case "<=": return new Token(TokenKind.LessThanOrEqualOperator, this.line, 0, opStartIndex, opStopIndex);
				case ">=": return new Token(TokenKind.GreaterThanOrEqualOperator, this.line, 0, opStartIndex, opStopIndex);

				case "->": return new Token(TokenKind.ReturnTypeOpeartor, this.line, 0, opStartIndex, opStopIndex);

				default: throw new Exception("Invalid operator character");
			}
		}

		private Token readBlock()
		{
			var blockStartIndex = this.index;
			var charAtIndex = this.module.code[this.index];
			this.index++;
			var blockStopIndex = this.index;

			switch (charAtIndex)
			{
				case '(': return new Token(TokenKind.ParameterStart, this.line, 0, blockStartIndex, blockStopIndex);
				case ')': return new Token(TokenKind.ParameterEnd, this.line, 0, blockStartIndex, blockStopIndex);

				case '[': return new Token(TokenKind.BracketStart, this.line, 0, blockStartIndex, blockStopIndex);
				case ']': return new Token(TokenKind.BracketEnd, this.line, 0, blockStartIndex, blockStopIndex);

				case '{': return new Token(TokenKind.BraceStart, this.line, 0, blockStartIndex, blockStopIndex);
				case '}': return new Token(TokenKind.BraceEnd, this.line, 0, blockStartIndex, blockStopIndex);

				case ':': return new Token(TokenKind.BlockStart, this.line, 0, blockStartIndex, blockStopIndex);

				default: throw new Exception("Invalid block character");
			}
		}

		private Token readNumeric()
		{
			var numStartIndex = this.index;
			while (!this.isComplete() && isNumericCharacter(this.module.code[this.index])) this.index++;
			var numStopIndex = this.index;

			return new Token(TokenKind.IntLiteral, this.line, 0, numStartIndex, numStopIndex);
		}

		private Token readText()
		{
			this.index++; // Starting '"' character.
			var textStartIndex = this.index;
			while (!this.isComplete() && !isTextCharacter(this.module.code[this.index])) this.index++;
			var textStopIndex = this.index;
			this.index++; // Ending '"' character.

			return new Token(TokenKind.TextLiteral, this.line, 0, textStartIndex, textStopIndex);
		}
		#endregion

		// ---

		public Node parseExpression(HasScope context)
		{
			Node exprNode;
			WordPath wordPath;
			switch (this.token.kind)
			{
				case TokenKind.Name:
				case TokenKind.TypeName:
				case TokenKind.MeKeyword:
					wordPath = parseWordPath();
					if (this.token.kind == TokenKind.ParameterStart)
					{
						var funcCall = new FuncCall(context, null, wordPath); // TODO: Parse `me` node.
						funcCall.parse(ref this);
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
					var intToken = this.token;
					var intText = this.getText();
					var intValue = int.Parse(intText);
					this.readNextToken();
					return new IntLiteral(context, intToken, intValue);

				case TokenKind.NumLiteral:
					var numToken = this.token;
					var numText = this.getText();
					var numValue = double.Parse(numText);
					this.readNextToken();
					return new NumLiteral(context, numToken, numValue);

				case TokenKind.TextLiteral:
					var textToken = this.token;
					var textValue = this.getText();
					this.readNextToken();
					return new TextLiteral(context, textToken, textValue);

				default:
					throw new Exception($"Unexpected syntax token in expression: {this.token.kind}");
			}

			switch (this.token.kind)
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
					return this.parseOperator(context, exprNode);

				default:
					return exprNode;
			}
		}

		public WordPath parseWordPath()
		{
			var path = new WordPath();
			path.words = new List<Word>();

			//Console.Write("... ");
			while (!isComplete())
			{
				switch (this.token.kind)
				{
					case TokenKind.Name:
					case TokenKind.TypeName:
					case TokenKind.MeKeyword:
						var tokenText = getText();
						path.words.Add(new Word(tokenText, this.token));

						this.readNextToken();
						if (this.token.kind == TokenKind.DotOperator)
						{
							this.readNextToken();
						}
						else
						{
							return path;
						}
						break;

					default:
						throw new Exception($"Unexpected syntax token in word path: {this.token.kind}");
				}
			}

			throw new Exception("Unexpected end of word path");
		}

		private Node parseOperator(HasScope context, Node leftHand)
		{
			var operatorToken = this.token;

			this.readNextToken();

			var rightHand = this.parseExpression(context);

			//parser.ReadNextToken(code);

			return new Operator(context, operatorToken, leftHand, rightHand);
		}
	}
}

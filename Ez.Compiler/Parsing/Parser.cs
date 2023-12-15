using System;
using Ez.Compiler.Syntax;

namespace Ez.Compiler.Parsing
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
			return (index < 0) || (index >= module.code.Length);
		}

		public string getText()
		{
			return token.getText(module.code);
		}

		public void readNextToken()
		{
			// Return if invlid index.
			if (index < 0 || index >= module.code.Length)
			{
				return;
			}

			// Skip blank space.
			char charAtIndex = module.code[index];
			while (index < module.code.Length)
			{
				charAtIndex = module.code[index];
				if (isWhitespaceCharacter(charAtIndex)) skipWhitespace();
				else if (isCommentCharacter(charAtIndex)) skipComment();
				else break;
			}

			// Return if end.
			if (isComplete())
			{
				return;
			}

			// Read token.
			if (isWordCharacter(charAtIndex))
			{
				token = readWord();
				return;
			}
			else if (isNumericCharacter(charAtIndex))
			{
				token = readNumeric();
				return;
			}
			else if (isTextCharacter(charAtIndex))
			{
				token = readText();
				return;
			}
			else if (isOperatorCharacter(charAtIndex))
			{
				token = readOperator();
				return;
			}
			else if (isBlockCharacter(charAtIndex))
			{
				token = readBlock();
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

		private bool isWordLowerCharacter(char character)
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

		private bool isWordUpperCharacter(char character)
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

		private bool isNumericCharacter(char character)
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

		private bool isTextCharacter(char character)
		{
			switch (character)
			{
				case '"': return true;
				default: return false;
			}
		}

		private bool isOperatorCharacter(char character)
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

		private bool isBlockCharacter(char character)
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
			while (!isComplete() && isWhitespaceCharacter(module.code[index]))
			{
				if (isNewLineCharacter(module.code[index])) line++;
				index++;
			}
		}

		private void skipComment()
		{
			while (!isComplete() && !isNewLineCharacter(module.code[index])) index++;
			index++;
			line++;
		}

		private Token readWord()
		{
			var isTypeName = isWordUpperCharacter(module.code[index]);

			var wordStartIndex = index;
			while (!isComplete() && (isWordCharacter(module.code[index]) || isNumericCharacter(module.code[index]))) index++;
			var wordStopIndex = index;

			if (isTypeName)
			{
				return new Token(TokenKind.TypeName, line, 0, wordStartIndex, wordStopIndex);
			}
			else
			{
				var word = module.code.Substring(wordStartIndex, wordStopIndex - wordStartIndex);
				switch (word)
				{
					case "me": return new Token(TokenKind.MeKeyword, line, 0, wordStartIndex, wordStopIndex);

					case "use": return new Token(TokenKind.UseKeyword, line, 0, wordStartIndex, wordStopIndex);
					case "def": return new Token(TokenKind.DefKeyword, line, 0, wordStartIndex, wordStopIndex);
					case "var": return new Token(TokenKind.VarKeyword, line, 0, wordStartIndex, wordStopIndex);
					
					case "init": return new Token(TokenKind.InitKeyword, line, 0, wordStartIndex, wordStopIndex);
					case "func": return new Token(TokenKind.FuncKeyword, line, 0, wordStartIndex, wordStopIndex);
					
					case "struct": return new Token(TokenKind.StructKeyword, line, 0, wordStartIndex, wordStopIndex);
					case "object": return new Token(TokenKind.ObjectKeyword, line, 0, wordStartIndex, wordStopIndex);

					case "if": return new Token(TokenKind.IfStatement, line, 0, wordStartIndex, wordStopIndex);
					case "else": return new Token(TokenKind.ElseStatement, line, 0, wordStartIndex, wordStopIndex);
					case "for": return new Token(TokenKind.ForStatement, line, 0, wordStartIndex, wordStopIndex);
					case "return": return new Token(TokenKind.ReturnStatement, line, 0, wordStartIndex, wordStopIndex);

					default: return new Token(TokenKind.Name, line, 0, wordStartIndex, wordStopIndex);
				}
			}
		}

		private Token readOperator()
		{
			var opStartIndex = index;
			while (!isComplete() && isOperatorCharacter(module.code[index])) index++;
			var opStopIndex = index;

			var op = module.code.Substring(opStartIndex, opStopIndex - opStartIndex);
			switch (op)
			{
				case ".": return new Token(TokenKind.DotOperator, line, 0, opStartIndex, opStopIndex);
				case ",": return new Token(TokenKind.CommaOperator, line, 0, opStartIndex, opStopIndex);

				case "!": return new Token(TokenKind.ExclamationMark, line, 0, opStartIndex, opStopIndex);
				case "?": return new Token(TokenKind.QuestionMark, line, 0, opStartIndex, opStopIndex);

				case "+": return new Token(TokenKind.PlusOperator, line, 0, opStartIndex, opStopIndex);
				case "-": return new Token(TokenKind.MinusOperator, line, 0, opStartIndex, opStopIndex);
				case "*": return new Token(TokenKind.MultiplyOperator, line, 0, opStartIndex, opStopIndex);
				case "/": return new Token(TokenKind.DivideOperator, line, 0, opStartIndex, opStopIndex);

				//case "%": return new Token(TokenKind.ModuloOperator, line, 0, opStartIndex, opStopIndex);
				//case "^": return new Token(TokenKind.PowerOperator, line, 0, opStartIndex, opStopIndex);

				case "=": return new Token(TokenKind.EqualOperator, line, 0, opStartIndex, opStopIndex);
				case "!=": return new Token(TokenKind.NotEqualOperator, line, 0, opStartIndex, opStopIndex);
				case "+=": return new Token(TokenKind.PlusEqualOperator, line, 0, opStartIndex, opStopIndex);
				case "-=": return new Token(TokenKind.MinusEqualOperator, line, 0, opStartIndex, opStopIndex);
				case "*=": return new Token(TokenKind.MultiplyEqualOperator, line, 0, opStartIndex, opStopIndex);
				case "/=": return new Token(TokenKind.DivideEqualOperator, line, 0, opStartIndex, opStopIndex);

				case "<": return new Token(TokenKind.LessThanOperator, line, 0, opStartIndex, opStopIndex);
				case ">": return new Token(TokenKind.GreaterThanOperator, line, 0, opStartIndex, opStopIndex);

				case "<=": return new Token(TokenKind.LessThanOrEqualOperator, line, 0, opStartIndex, opStopIndex);
				case ">=": return new Token(TokenKind.GreaterThanOrEqualOperator, line, 0, opStartIndex, opStopIndex);

				case "->": return new Token(TokenKind.ReturnTypeOpeartor, line, 0, opStartIndex, opStopIndex);

				default: throw new Exception("Invalid operator character");
			}
		}

		private Token readBlock()
		{
			var blockStartIndex = index;
			var charAtIndex = module.code[index];
			index++;
			var blockStopIndex = index;

			switch (charAtIndex)
			{
				case '(': return new Token(TokenKind.ParameterStart, line, 0, blockStartIndex, blockStopIndex);
				case ')': return new Token(TokenKind.ParameterEnd, line, 0, blockStartIndex, blockStopIndex);

				case '[': return new Token(TokenKind.BracketStart, line, 0, blockStartIndex, blockStopIndex);
				case ']': return new Token(TokenKind.BracketEnd, line, 0, blockStartIndex, blockStopIndex);

				case '{': return new Token(TokenKind.BraceStart, line, 0, blockStartIndex, blockStopIndex);
				case '}': return new Token(TokenKind.BraceEnd, line, 0, blockStartIndex, blockStopIndex);

				case ':': return new Token(TokenKind.BlockStart, line, 0, blockStartIndex, blockStopIndex);

				default: throw new Exception("Invalid block character");
			}
		}

		private Token readNumeric()
		{
			var numStartIndex = index;
			while (!isComplete() && isNumericCharacter(module.code[index])) index++;
			var numStopIndex = index;

			return new Token(TokenKind.IntLiteral, line, 0, numStartIndex, numStopIndex);
		}

		private Token readText()
		{
			index++; // Starting '"' character.
			var textStartIndex = index;
			while (!isComplete() && !isTextCharacter(module.code[index])) index++;
			var textStopIndex = index;
			index++; // Ending '"' character.

			return new Token(TokenKind.TextLiteral, line, 0, textStartIndex, textStopIndex);
		}
		#endregion
	}
}

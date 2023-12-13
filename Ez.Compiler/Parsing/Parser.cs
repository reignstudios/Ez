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

		public Token token { get; private set; }

		public bool IsComplete(in string text)
		{
			return (index < 0) || (index >= text.Length);
		}

		public void ReadNextToken(in string code)
		{
			if (index < 0 || index >= code.Length)
			{
				throw new Exception("Failed to read next token: Invalid index");
			}

			// Skip blank space.
			char charAtIndex = code[index];
			while (index < code.Length)
			{
				charAtIndex = code[index];
				if (IsWhitespaceCharacter(charAtIndex)) SkipWhitespace(code);
				else if (IsCommentCharacter(charAtIndex)) SkipComment(code);
				else break;
			}

			// Read token.
			if (IsWordCharacter(charAtIndex))
			{
				token = ReadWord(code);
				return;
			}
			else if (IsNumericCharacter(charAtIndex))
			{
				token = ReadNumeric(code);
				return;
			}
			else if (IsTextCharacter(charAtIndex))
			{
				token = ReadText(code);
				return;
			}
			else if (IsOperatorCharacter(charAtIndex))
			{
				token = ReadOperator(code);
				return;
			}
			else if (IsBlockCharacter(charAtIndex))
			{
				token = ReadBlock(code);
				return;
			}

			throw new Exception($"Failed to read next token: '{charAtIndex}' : {(int)charAtIndex}");
		}

		#region Character Checks
		private bool IsWhitespaceCharacter(char character)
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

		private bool IsNewLineCharacter(char character)
		{
			switch (character)
			{
				case '\r':
				case '\n': return true;
				default: return false;
			}
		}

		private bool IsCommentCharacter(char character)
		{
			switch (character)
			{
				case '#': return true;
				default: return false;
			}
		}

		private bool IsWordCharacter(char character)
		{
			return IsWordLowerCharacter(character) || IsWordUpperCharacter(character);
		}

		private bool IsWordLowerCharacter(char character)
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

		private bool IsWordUpperCharacter(char character)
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

		private bool IsNumericCharacter(char character)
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

		private bool IsTextCharacter(char character)
		{
			switch (character)
			{
				case '"': return true;
				default: return false;
			}
		}

		private bool IsOperatorCharacter(char character)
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

		private bool IsBlockCharacter(char character)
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
		private void SkipWhitespace(in string code)
		{
			while (IsWhitespaceCharacter(code[index]))
			{
				if (IsNewLineCharacter(code[index])) line++;
				index++;
			}
		}

		private void SkipComment(in string code)
		{
			while (!IsNewLineCharacter(code[index])) index++;
			index++;
			line++;
		}

		private Token ReadWord(in string code)
		{
			var isTypeName = IsWordUpperCharacter(code[index]);

			var wordStartIndex = index;
			while (IsWordCharacter(code[index])) index++;
			var wordStopIndex = index;

			if (isTypeName)
			{
				return new Token(TokenKind.TypeName, line, 0, wordStartIndex, wordStopIndex);
			}
			else
			{
				var word = code.Substring(wordStartIndex, wordStopIndex - wordStartIndex);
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

		private Token ReadOperator(in string code)
		{
			var opStartIndex = index;
			while (IsOperatorCharacter(code[index])) index++;
			var opStopIndex = index;

			var op = code.Substring(opStartIndex, opStopIndex - opStartIndex);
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

		private Token ReadBlock(in string code)
		{
			var blockStartIndex = index;
			var charAtIndex = code[index];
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

		private Token ReadNumeric(in string code)
		{
			var numStartIndex = index;
			while (IsNumericCharacter(code[index])) index++;
			var numStopIndex = index;

			return new Token(TokenKind.IntLiteral, line, 0, numStartIndex, numStopIndex);
		}

		private Token ReadText(in string code)
		{
			index++; // Starting '"' character.
			var textStartIndex = index;
			while (!IsTextCharacter(code[index])) index++;
			var textStopIndex = index;
			index++; // Ending '"' character.

			return new Token(TokenKind.TextLiteral, line, 0, textStartIndex, textStopIndex);
		}
		#endregion
	}
}

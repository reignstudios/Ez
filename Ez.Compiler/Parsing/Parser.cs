namespace Ez;
using System.Linq;

public struct Parser
{
	public Package package;
	public SourceFile source; // !
	public Token token;

	public int index;
	public int line;

	public bool isDone { get; private set; }

	// What the parser is in the middle of. Inside the format marks of a text literal the normal expression
	// parsing runs, and the lexer stops at what cannot be there.
	public enum Context
	{
		Code,
		TextMark,
	}

	public Context context;

	// The module and scope whose contents are being read: where a name written here is looked up from.
	internal Module? lexModule;
	internal CodeScope? lexScope;
	
	public Parser(Package package, SourceFile source)
	{
		this.package = package;
		this.source = source;
		this.token = new Token(source);
		this.line = 1;
	}

	// The tokens of the value of a `$Name` that are still to be given out.
	private System.Collections.Generic.List<Token>? defTokens;
	private int defIndex;

	#region Reading
	public void readNextToken(bool isDefinition = false)
	{
		if (this.defTokens != null)
		{
			this.token = this.defTokens[this.defIndex];
			this.defIndex += 1;
			if (this.defIndex == this.defTokens.Count) this.defTokens = null;
			return;
		}
		// The last token was of the value of a `$Name`: the next one is of this source again.
		if (!ReferenceEquals(this.token.source, this.source)) this.token = new Token(this.source);

		if (string.IsNullOrWhiteSpace(source.text))
		{
			//Console.WriteLine("INFO: Empty source file.");
			this.token.kind = Token.Kind.None;
			this.isDone = true;
			return;
		}

		do
		{
			if (this.isDone || this.index >= source.text.Length)
			{
				this.token.kind = Token.Kind.None;
				this.isDone = true;
				return;
			}

			var currentChar = source.text[this.index];
			if (currentChar == Lexer.Comment) this.skipComment();
			else if (Lexer.inCharacterSet(currentChar, Lexer.NewLineChars))
			{
				if (this.context == Context.TextMark)
					throw new Compiler.Error($"A backtick in this text literal is never closed; write `\\{Lexer.FormatMark}` for the character itself {this.whereText(this.line)}");
				this.readNewLine(currentChar);
			}
			else if (currentChar == Lexer.FormatMark)
			{
				if (this.context != Context.TextMark)
					throw new Compiler.Error($"A backtick is only used inside a text literal, around a value to write into it {this.whereText(this.line)}");
				this.readSingle();
				this.token.kind = Token.Kind.TextMark;
			}
			else if (currentChar == Lexer.DefMark)
			{
				this.readDef();
				return;
			}
			else if (Lexer.inCharacterSet(currentChar, Lexer.WhiteSpaceChars)) this.readWhitespace();
			else if (Lexer.inCharacterSet(currentChar, Lexer.NumberStartChars)) this.readNumberLiteral();
			else if (Lexer.inCharacterSet(currentChar, Lexer.TextLiteralChars)) this.readTextLiteral(currentChar);
			else if (Lexer.inCharacterSet(currentChar, Lexer.OperatorChars)) this.readOperator(currentChar);
			else if (Lexer.inCharacterSet(currentChar, Lexer.LowerCaseWordChars)) this.readLowerCaseWord(isDefinition);
			else if (Lexer.inCharacterSet(currentChar, Lexer.UpperCaseWordChars)) this.readUpperCaseWord();
			else if (Lexer.inCharacterSet(currentChar, Lexer.ScopeChars)) this.readScope(currentChar);
			else throw new Compiler.Error($"Unknown character on line {this.line}: `{this.source.text[this.index]}`");
		}
		while (this.token.kind == Token.Kind.None);
	}

	private Token readNextExpectedToken(Token.Kind kind)
	{
		if (this.token.kind != kind)
		{
			throw new Compiler.Error($"Expected token {kind}: {this.token.toError()}");
		}

		var token = this.token;
		this.readNextToken();
		return token;
	}

	// ---

	private bool incrementIndex()
	{
		this.index++;

		if (this.index >= this.source.text.Length)
		{
			this.isDone = true;
			return false;
		}

		return true;
	}

	// ---

	private void skipWhile(char[] characterSet)
	{
		var currentChar = this.source.text[this.index];
		while (Lexer.inCharacterSet(currentChar, characterSet))
		{
			if (!this.incrementIndex()) { return; }
			currentChar = this.source.text[this.index];
		}
	}

	private void skipUntil(char character)
	{
		var currentChar = this.source.text[this.index];
		while (currentChar != character)
		{
			if (!this.incrementIndex()) { return; }
			currentChar = this.source.text[this.index];
		}
	}

	private void skipUntil(char[] characterSet)
	{
		var currentChar = this.source.text[this.index];
		while (!Lexer.inCharacterSet(currentChar, characterSet))
		{
			if (!this.incrementIndex()) { return; }
			currentChar = this.source.text[this.index];
		}
	}

	private void readWhile(char[] characterSet)
	{
		this.token.line = this.line;
		this.token.index = this.index;
		this.readMoreWhile(characterSet);
	}

	private void readMoreWhile(char[] characterSet)
	{
		var currentChar = this.source.text[this.index];
		while (Lexer.inCharacterSet(currentChar, characterSet))
		{
			if (!this.incrementIndex())
			{
				this.token.last = this.index;
				return;
			}

			currentChar = this.source.text[this.index];
		}

		this.token.last = this.index;
	}

	private void readUntil(char character, bool includeChar = false)
	{
		this.token.line = this.line;
		this.token.index = this.index;

		var currentChar = this.source.text[this.index];
		while (currentChar != character)
		{
			if (!this.incrementIndex())
			{
				this.token.last = this.index;
				return;
			}

			currentChar = this.source.text[this.index];
		}

		if (includeChar) { this.incrementIndex(); }
		this.token.last = this.index;
	}

	private void readUntil(char[] characterSet)
	{
		this.token.line = this.line;
		this.token.index = this.index;

		var currentChar = this.source.text[this.index];
		while (!Lexer.inCharacterSet(currentChar, characterSet))
		{
			if (!this.incrementIndex())
			{
				this.token.last = this.index;
				return;
			}

			currentChar = this.source.text[this.index];
		}

		this.token.last = this.index;
	}

	private void readSingle()
	{
		this.token.line = this.line;
		this.token.index = this.index;
		this.token.last = this.index + 1;

		this.incrementIndex();
	}

	// ---

	private void skipComment()
	{
		this.skipUntil(Lexer.NewLineChars);
		this.token.kind = Token.Kind.None;
	}

	private void readNewLine(char currentChar)
	{
		this.token.kind = Token.Kind.None;

		if (currentChar == '\r')
		{
			this.line++;
			if (this.incrementIndex())
			{
				// Handle Windows line format "\r\n" correctly.
				if (this.source.text[this.index] == '\n')
				{
					this.incrementIndex(); // Skip extra `\n` character.
				}
			}
		}
		else if (currentChar == '\n')
		{
			this.line++;
			this.incrementIndex();
		}
	}

	private void readWhitespace()
	{
		this.token.kind = Token.Kind.None;
		this.skipWhile(Lexer.WhiteSpaceChars);
	}

	private void readOperator(char currentChar)
	{
		var operKind = Token.Kind.None;

		if (currentChar == Lexer.ColonOperator && this.index + 1 < this.source.text.Length && this.source.text[this.index + 1] == Lexer.ColonOperator)
		{
			this.token.kind = Token.Kind.CastOperator;
			this.readSingle();
			var first = this.token.index;
			this.readSingle();
			this.token.index = first;
			return;
		}

		if (currentChar == Lexer.DotOperator && this.index + 2 < this.source.text.Length &&
			this.source.text[this.index + 1] == Lexer.DotOperator && this.source.text[this.index + 2] == Lexer.DotOperator)
		{
			this.token.kind = Token.Kind.VarArgsOperator;
			this.readSingle();
			var first = this.token.index;
			this.readSingle();
			this.readSingle();
			this.token.index = first;
			return;
		}

		// Single-character operators.
		switch (currentChar)
		{
			case Lexer.DotOperator: operKind = Token.Kind.DotOperator; break;
			case Lexer.CommaOperator: operKind = Token.Kind.CommaOperator; break;
			case Lexer.ColonOperator: operKind = Token.Kind.ColonOperator; break;
			case Lexer.AttributeOperator: operKind = Token.Kind.AttributeOperator; break;
			case Lexer.BitOrOperator: operKind = Token.Kind.BitOrOperator; break;
			case Lexer.BitAndOperator: operKind = Token.Kind.BitAndOperator; break;
		}

		if (operKind != Token.Kind.None)
		{
			this.token.kind = operKind;
			this.readSingle();
			return;
		}

		// Multi-character possible operators.
		switch (currentChar)
		{
			case Lexer.EqualOperator: operKind = Token.Kind.EqualOperator; break;
			case Lexer.ExclamationMark: operKind = Token.Kind.ExclamationMark; break;
			case Lexer.QuestionMark: operKind = Token.Kind.QuestionMark; break;

			case Lexer.PlusOperator: operKind = Token.Kind.PlusOperator; break;
			case Lexer.MinusOperator: operKind = Token.Kind.MinusOperator; break;
			case Lexer.MultiplyOperator: operKind = Token.Kind.MultiplyOperator; break;
			case Lexer.DivideOperator: operKind = Token.Kind.DivideOperator; break;
			case Lexer.ModuloOperator: operKind = Token.Kind.ModuloOperator; break;

			case Lexer.LessThanOperator: operKind = Token.Kind.LessThanOperator; break;
			case Lexer.GreaterThanOperator: operKind = Token.Kind.GreaterThanOperator; break;
		}


		this.token.kind = operKind;
		this.readSingle();

		var prevToken = this.token;

		// Check if next character changes the operator.
		var nextChar = this.source.text[this.index];
		if (currentChar == Lexer.ExclamationMark && nextChar == Lexer.QuestionMark)
		{
			this.token.kind = Token.Kind.FailHandlerOperator;
			this.readSingle();
			this.token.index = prevToken.index;
			return;
		}
		if (currentChar == Lexer.QuestionMark && nextChar == Lexer.QuestionMark)
		{
			this.token.kind = Token.Kind.NilHandlerOperator;
			this.readSingle();
			this.token.index = prevToken.index;
			return;
		}
		if (currentChar == Lexer.ExclamationMark && nextChar == Lexer.ExclamationMark)
		{
			this.token.kind = Token.Kind.FaultHandlerOperator;
			this.readSingle();
			this.token.index = prevToken.index;
			return;
		}
		if (nextChar == Lexer.EqualOperator)
		{
			switch (currentChar)
			{
				case Lexer.EqualOperator: operKind = Token.Kind.IsEqualOperator; break;
				case Lexer.ExclamationMark: operKind = Token.Kind.NotEqualOperator; break;

				case Lexer.PlusOperator: operKind = Token.Kind.PlusEqualOperator; break;
				case Lexer.MinusOperator: operKind = Token.Kind.MinusEqualOperator; break;
				case Lexer.MultiplyOperator: operKind = Token.Kind.MultiplyEqualOperator; break;
				case Lexer.DivideOperator: operKind = Token.Kind.DivideEqualOperator; break;
				case Lexer.ModuloOperator: operKind = Token.Kind.ModuloEqualOperator; break;

				case Lexer.LessThanOperator: operKind = Token.Kind.LessThanOrEqualOperator; break;
				case Lexer.GreaterThanOperator: operKind = Token.Kind.GreaterThanOrEqualOperator; break;

				default: throw new Compiler.Error($"Invalid multi-character operator token `{currentChar}`: {this.token.toError()}");
			}

			// Multi-character operator.
			this.token.kind = operKind;
			this.readSingle();
			this.token.index = prevToken.index;
			//throw new Exception(this.token.toError());
			return;
		}

		// Single-character operator after all.
		if (operKind == Token.Kind.None)
		{
			throw new Compiler.Error($"Expected operator token but found `{currentChar}`: {this.token.toError()}");
		}
	}

	private void readScope(char currentChar)
	{
		if (currentChar == '[' && this.index + 1 < this.source.text.Length && this.source.text[this.index + 1] == ']')
		{
			this.token.kind = Token.Kind.ArrayPtr;
			this.index++;
			this.readSingle();
			return;
		}
		switch (currentChar)
		{
			case Lexer.OpenBrace: this.token.kind = Token.Kind.OpenBrace; break;
			case Lexer.CloseBrace: this.token.kind = Token.Kind.CloseBrace; break;

			case Lexer.OpenBracket: this.token.kind = Token.Kind.OpenBracket; break;
			case Lexer.CloseBracket: this.token.kind = Token.Kind.CloseBracket; break;

			case Lexer.OpenParameter: this.token.kind = Token.Kind.OpenParameter; break;
			case Lexer.CloseParameter: this.token.kind = Token.Kind.CloseParameter; break;

			default: throw new Compiler.Error($"Expected scope token but found `{currentChar}`: {this.token.toError()}");
		}

		this.readSingle();
	}

	private void readNumberLiteral()
	{
		this.readWhile(Lexer.NumberChars);

		var hasDecimal = false;

		var currentChar = this.source.text[this.index];
		if (currentChar == Lexer.DotOperator)
		{
			var nextIndex = this.index + 1; // Skip decimal.

			currentChar = this.source.text[nextIndex];
			if (Lexer.inCharacterSet(currentChar, Lexer.NumberStartChars))
			{
				hasDecimal = true;

				this.index = nextIndex; // Update index to after decimal.
				this.readMoreWhile(Lexer.NumberChars);
			}
		}

		var literalText = this.token.toText();
		var culture = System.Globalization.CultureInfo.InvariantCulture;
		if (!hasDecimal)
		{
			if (!ulong.TryParse(literalText, System.Globalization.NumberStyles.None, culture, out var value))
				throw new Compiler.Error($"Integer literal is outside the supported range: {this.token.toError()}");
			this.token.kind = IntegerLiteral.classify(value);
		}
		else
		{
			if (!double.TryParse(literalText, System.Globalization.NumberStyles.AllowDecimalPoint, culture, out var value) || !double.IsFinite(value))
				throw new Compiler.Error($"Failed to parse decimal literal: {this.token.toError()}");
			var single = float.Parse(literalText, culture);
			this.token.kind = float.IsFinite(single) &&
				double.Parse(single.ToString("R", culture), culture) == value ? Token.Kind.Num32 : Token.Kind.Num64;
		}
	}

	private void rejectTextInTextMark()
	{
		if (this.context != Context.TextMark) return;
		throw new Compiler.Error($"A text literal cannot be written between the backticks of another; give it a name first, and write the name there {this.whereText(this.line)}");
	}

	// Continues a formatted text literal after the mark that closes an expression.
	private void readTextPiece()
	{
		var end = this.readTextBody(Lexer.TextMark, true, true);
		this.token.kind = end == Lexer.FormatMark ? Token.Kind.TextPiece : Token.Kind.TextEnd;
	}

	private void readTextLiteral(char currentChar)
	{
		if (currentChar == Lexer.TextMark) this.rejectTextInTextMark();
		this.incrementIndex(); // Skip open quote.

		switch (currentChar)
		{
			case Lexer.CharMark:
				this.readTextBody(Lexer.CharMark, false, true);
				this.token.kind = Token.Kind.CharLiteral;
				break;

			case Lexer.TextMark:
				if (this.readTextBody(Lexer.TextMark, true, true) == Lexer.FormatMark)
				{
					// A formatted text: this is its first piece, and the parser reads on from here.
					this.token.kind = Token.Kind.TextPiece;
					return;
				}
				this.token.kind = Token.Kind.TextLiteral;
				break;
		}

		// Include both quotes.
		this.token.index--;
		this.token.last++;
	}

	// Reads the characters of a literal from the current index. The token covers them, without the mark that ends them,
	// and the index is left after that mark. Returns the mark: `close`, or a format mark when `stopAtFormatMark` is set.
	private char readTextBody(char close, bool stopAtFormatMark, bool hasEscapes)
	{
		this.token.line = this.line;
		this.token.index = this.index;

		while (this.index < this.source.text.Length)
		{
			var currentChar = this.source.text[this.index];
			if (Lexer.inCharacterSet(currentChar, Lexer.NewLineChars)) break;

			if (hasEscapes && currentChar == Lexer.EscapeMark && this.index + 1 < this.source.text.Length)
			{
				// An escaped character is never the end of the literal.
				this.index += 2;
				continue;
			}

			if (currentChar == close || (stopAtFormatMark && currentChar == Lexer.FormatMark))
			{
				this.token.last = this.index;
				this.incrementIndex();
				return currentChar;
			}

			this.index++;
		}

		throw new Compiler.Error($"A literal that opens on line {this.line} is not closed before the end of its line; close it with `{close}` {this.whereText(this.line)}");
	}

	private string whereText(int line)
	{
		return $"(line {line} in '{this.source.name}')";
	}

	// `r"..."` and `p"..."`: called with the prefix letter read and the index on the opening quote.
	private void readPrefixedTextLiteral(char prefix)
	{
		this.rejectTextInTextMark();
		this.incrementIndex(); // Skip open quote.
		if (prefix == Lexer.RawTextPrefix)
		{
			this.readTextBody(Lexer.TextMark, false, false);
			this.token.kind = Token.Kind.RawTextLiteral;
			return;
		}

		this.readTextBody(Lexer.TextMark, false, true);
		this.token.kind = Token.Kind.TextLiteral;
		this.token.index--;
		this.token.last++;
	}

	private void readLowerCaseWord(bool isDefinition = false)
	{
		this.readWhile(Lexer.WordChars);

		// A prefix letter directly before a quote belongs to the text literal that follows.
		if (this.token.length == 1 && this.index < this.source.text.Length && this.source.text[this.index] == Lexer.TextMark)
		{
			var prefix = this.source.text[this.token.index];
			if (prefix == Lexer.RawTextPrefix || prefix == Lexer.PlainTextPrefix)
			{
				this.readPrefixedTextLiteral(prefix);
				return;
			}
		}

		// Any word following a dot can NOT be a keyword.
		if (this.token.kind == Token.Kind.DotOperator)
		{
			this.token.kind = Token.Kind.LowerCaseWord;
			return;
		}

		//var word = this.source.getTokenSpan(this.token);

		// `it` is the node being declared (`var me.body { ... }`); it is `me` to the node's own type.
		if (this.token.isText(Lexer.meKeyword) || this.token.isText("it")) this.token.kind = Token.Kind.MeKeyword;

		else if (isDefinition)
		{
			// If definition, we assume lower-case word to prevent keyword conflict.
			// NOTE: The `me` keyword is excempt from this and can never conflict with names.
			this.token.kind = Token.Kind.LowerCaseWord;
			return;
		}

		else if (this.token.isText(Lexer.usingKeyword)) this.token.kind = Token.Kind.UsingKeyword;
		else if (this.token.isText(Lexer.defKeyword)) this.token.kind = Token.Kind.DefKeyword;
		else if (this.token.isText(Lexer.varKeyword)) this.token.kind = Token.Kind.VarKeyword;
		else if (this.token.isText(Lexer.refKeyword)) this.token.kind = Token.Kind.RefKeyword;
		else if (this.token.isText(Lexer.outKeyword)) this.token.kind = Token.Kind.OutKeyword;
		else if (this.token.isText(Lexer.inKeyword)) this.token.kind = Token.Kind.InKeyword;

		else if (this.token.isText(Lexer.moduleKeyword)) this.token.kind = Token.Kind.ModuleKeyword;
		//else if (this.token.isText(Lexer.regionKeyword)) this.token.kind = Token.Kind.RegionKeyword;

		else if (this.token.isText(Lexer.enumKeyword)) this.token.kind = Token.Kind.EnumKeyword;
		else if (this.token.isText(Lexer.unionKeyword)) this.token.kind = Token.Kind.UnionKeyword;
		else if (this.token.isText(Lexer.structKeyword)) this.token.kind = Token.Kind.StructKeyword;
		else if (this.token.isText(Lexer.objectKeyword)) this.token.kind = Token.Kind.ObjectKeyword;
		else if (this.token.isText(Lexer.memoryKeyword)) this.token.kind = Token.Kind.MemoryKeyword;
		else if (this.token.isText(Lexer.entityKeyword)) this.token.kind = Token.Kind.EntityKeyword;
		else if (this.token.isText(Lexer.errorKeyword)) this.token.kind = Token.Kind.ErrorKeyword;
		else if (this.token.isText(Lexer.aspectKeyword)) this.token.kind = Token.Kind.AspectKeyword;
		else if (this.token.isText(Lexer.pieceKeyword)) this.token.kind = Token.Kind.PieceKeyword;
		else if (this.token.isText(Lexer.tupleKeyword)) this.token.kind = Token.Kind.TupleKeyword;
		else if (this.token.isText(Lexer.traitKeyword)) this.token.kind = Token.Kind.TraitKeyword;

		else if (this.token.isText(Lexer.initKeyword)) this.token.kind = Token.Kind.InitKeyword;
		else if (this.token.isText(Lexer.finiKeyword)) this.token.kind = Token.Kind.FiniKeyword;
		else if (this.token.isText(Lexer.implKeyword)) this.token.kind = Token.Kind.ImplKeyword;
		else if (this.token.isText(Lexer.funcKeyword)) this.token.kind = Token.Kind.FuncKeyword;
		else if (this.token.isText(Lexer.constKeyword)) this.token.kind = Token.Kind.ConstKeyword;
		else if (this.token.isText(Lexer.iterKeyword)) this.token.kind = Token.Kind.IterKeyword;

		//else if (this.token.isText(Lexer.ofKeyword)) this.token.kind = Token.Kind.OfKeyword;

		else if (this.token.isText(Lexer.isKeyword)) this.token.kind = Token.Kind.IsKeyword;
		else if (this.token.isText(Lexer.ifKeyword)) this.token.kind = Token.Kind.IfKeyword;
		else if (this.token.isText(Lexer.elseKeyword)) this.token.kind = Token.Kind.ElseKeyword;
		else if (this.token.isText(Lexer.andKeyword)) this.token.kind = Token.Kind.AndKeyword;
		else if (this.token.isText(Lexer.orKeyword)) this.token.kind = Token.Kind.OrKeyword;

		else if (this.token.isText(Lexer.matchKeyword)) this.token.kind = Token.Kind.MatchKeyword;

		else if (this.token.isText(Lexer.forKeyword)) this.token.kind = Token.Kind.ForKeyword;
		else if (this.token.isText(Lexer.allKeyword)) this.token.kind = Token.Kind.AllKeyword;

		else if (this.token.isText(Lexer.breakKeyword)) this.token.kind = Token.Kind.BreakKeyword;
		else if (this.token.isText(Lexer.continueKeyword)) this.token.kind = Token.Kind.ContinueKeyword;
		else if (this.token.isText(Lexer.returnKeyword)) this.token.kind = Token.Kind.ReturnKeyword;
		else if (this.token.isText(Lexer.yieldKeyword)) this.token.kind = Token.Kind.YieldKeyword;
		else if (this.token.isText(Lexer.fatalKeyword)) this.token.kind = Token.Kind.FatalKeyword;
		else if (this.token.isText(Lexer.failKeyword)) this.token.kind = Token.Kind.FailKeyword;
		else if (this.token.isText(Lexer.faultKeyword)) this.token.kind = Token.Kind.FaultKeyword;

		else if (this.token.isText(Lexer.copyKeyword)) this.token.kind = Token.Kind.CopyKeyword;
		else if (this.token.isText(Lexer.takeKeyword)) this.token.kind = Token.Kind.TakeKeyword;
		//else if (this.token.isText(Lexer.swapKeyword)) this.token.kind = Token.Kind.SwapKeyword;
		else if (this.token.isText(Lexer.freeKeyword)) this.token.kind = Token.Kind.FreeKeyword;

		// TODO: Choose a `null` keyword.
		else if (this.token.isText(Lexer.noneLiteral)) this.token.kind = Token.Kind.NoneLiteral;
		else if (this.token.isText(Lexer.trueLiteral)) this.token.kind = Token.Kind.TrueLiteral;
		else if (this.token.isText(Lexer.falseLiteral)) this.token.kind = Token.Kind.FalseLiteral;

		else this.token.kind = Token.Kind.LowerCaseWord;
	}

	// `$Name`: the value of `Name` from `[Defs]` of a configuration file stands here, as if it were written here.
	// The value is one literal or one name, so what follows is parsed by the ordinary rules.
	private void readDef()
	{
		var text = this.source.text;
		var start = this.index + 1;
		var next = start < text.Length ? text[start] : ' ';

		if (next == '"')
			throw new Compiler.Error($"`$\"...\"` is an ID, looked up in `[IDs]`, which is not built yet {this.whereText(this.line)}");

		var end = start;
		while (end < text.Length && Lexer.inCharacterSet(text[end], Lexer.WordChars)) end += 1;
		var name = text.Substring(start, end - start);

		if (name == "if" || name == "else" || name == "end")
			throw new Compiler.Error($"`${name}` is reserved and not built: a file for one target is chosen with `Claims` in its configuration file {this.whereText(this.line)}");
		if (name.Length == 0 || !Lexer.inCharacterSet(name[0], Lexer.UpperCaseWordChars))
			throw new Compiler.Error($"A `$` is followed by the UpperCase name of a value in `[Defs]` of a configuration file, as in `$MaxPlayers` {this.whereText(this.line)}");

		var value = Defs.find(this.lexModule, name, this.whereText(this.line));

		// The value is read as source of this file, so an error in what it names is reported where the `$Name` is.
		var valueSource = new SourceFile(this.source is SourceFile file ? file.path : "", value.text + " ", this.source.scope);
		var reader = new Parser(this.package, valueSource);
		var tokens = new System.Collections.Generic.List<Token>();
		try
		{
			reader.readNextToken();
			while (reader.token.kind != Token.Kind.None)
			{
				var token = reader.token;
				token.line = this.line;
				tokens.Add(token);
				reader.readNextToken();
			}
		}
		catch (Compiler.Error)
		{
			tokens.Clear();
		}

		if (!Defs.isOneValue(tokens))
			throw new Compiler.Error($"`{name} = {value.text}` in {value.where}: the value of a `$` name is one literal (`8`, `1.5`, `\"text\"`, `true`) or one name (`Int8`, `Ez.Math.Vec3`), which `${name}` then stands for {this.whereText(this.line)}");

		foreach (var word in valueSource.upperWords)
		{
			this.source.upperWords.Add(word);
		}

		this.index = end;
		this.token = tokens[0];
		if (tokens.Count > 1)
		{
			this.defTokens = tokens;
			this.defIndex = 1;
		}
	}

	private void readUpperCaseWord()
	{
		this.readWhile(Lexer.WordChars);
		this.token.kind = Token.Kind.UpperCaseWord;
		this.source.upperWords.Add(this.source.text.Substring(this.token.index, this.token.last - this.token.index));
	}
	#endregion

	#region Parsing
	public Node parseNode(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope, int minimumPrecedence = 0)
	{
		var node = this.parsePostfixNode(ownModule, ownDefine, ownScope);

		while (this.isTokenABinaryOperator() && binaryPrecedence(this.token.kind) >= minimumPrecedence)
		{
			node = this.parseBinaryOperator(ownModule, ownDefine, ownScope, node);
		}

		return node;
	}

	private Node parsePostfixNode(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope)
	{
		var node = this.parseSingleNode(ownModule, ownDefine, ownScope);
		node = this.tryParseBracketNode(ownModule, ownDefine, ownScope, node);
		node = this.tryParseCallNode(ownModule, ownDefine, ownScope, node);

		while (this.token.kind == Token.Kind.DotOperator)
		{
			node = this.parseDotOperator(ownModule, ownDefine, ownScope, node);
			node = this.tryParseBracketNode(ownModule, ownDefine, ownScope, node);
			node = this.tryParseCallNode(ownModule, ownDefine, ownScope, node);
		}

		// `Type::operand` casts the postfix expression that follows it.
		if (this.token.kind == Token.Kind.CastOperator)
		{
			var castToken = this.token;
			if (!isTypeNode(node))
				throw new Compiler.Error($"`::` requires a type on its left, as in `Type::value`: {castToken.toError()}" + Compiler.guide("cast"));
			this.readNextToken();
			var operand = this.parsePostfixNode(ownModule, ownDefine, ownScope);
			return new BinaryOperator(castToken, operand, node);
		}

		return node;
	}

	private static bool isTypeNode(Node node)
	{
		if (node is TypeName) return true;
		return node is DotOperator dot && dot.nodeB is TypeName && isTypeNode(dot.nodeA);
	}

	private Node parseSingleNode(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope)
	{
		switch (this.token.kind)
		{
			//case Token.Kind.OpenBracket: return this.parseBracket(ownModule, ownDefine, ownScope);
			case Token.Kind.OpenParameter: return this.parseParentheses(ownModule, ownDefine, ownScope);

			case Token.Kind.ModuleKeyword: return this.parseModuleKeyword(ownModule, ownDefine, ownScope);
			//case Token.Kind.RegionKeyword: return this.parseRegionKeyword(ownModule, ownDefine, ownScope);

			case Token.Kind.EnumKeyword:
			case Token.Kind.UnionKeyword:
			case Token.Kind.StructKeyword:
			case Token.Kind.ObjectKeyword:
			case Token.Kind.MemoryKeyword:
			case Token.Kind.EntityKeyword:
			case Token.Kind.ErrorKeyword:
			case Token.Kind.AspectKeyword:
			case Token.Kind.PieceKeyword:
			case Token.Kind.TupleKeyword:
			case Token.Kind.TraitKeyword:
				return this.parseTypeKeyword(ownModule, ownDefine, ownScope);

			case Token.Kind.InitKeyword: return this.parseInitKeyword(ownModule, ownDefine, ownScope);
			case Token.Kind.FiniKeyword: return this.parseFiniKeyword(ownModule, ownDefine, ownScope);
			case Token.Kind.ImplKeyword: return this.parseImplKeyword(ownModule, ownDefine, ownScope);
			case Token.Kind.FuncKeyword:
			case Token.Kind.IterKeyword: return this.parseFuncKeyword(ownModule, ownDefine, ownScope);

			case Token.Kind.UsingKeyword: return this.parseUsingKeyword(ownModule, ownDefine, ownScope);
			case Token.Kind.DefKeyword:
			case Token.Kind.VarKeyword:
			case Token.Kind.RefKeyword:
			case Token.Kind.OutKeyword: return this.parseVarKeyword(ownModule, ownDefine, ownScope);
			//case Token.Kind.InKeyword: return this.parseVarKeyword(ownModule, ownDefine, ownScope);

			case Token.Kind.IfKeyword: return this.parseIfAction(ownModule, ownDefine, ownScope);
			case Token.Kind.ElseKeyword: return this.parseElseAction(ownModule, ownDefine, ownScope);

			case Token.Kind.MatchKeyword: return this.parseMatchAction(ownModule, ownDefine, ownScope);

			case Token.Kind.ForKeyword: return this.parseForAction(ownModule, ownDefine, ownScope);
			case Token.Kind.AllKeyword: return this.parseAllAction(ownModule, ownDefine, ownScope);

			case Token.Kind.BreakKeyword: return this.parseBreakAction(ownModule, ownDefine, ownScope);
			case Token.Kind.ContinueKeyword:
				var continueAction = this.parseBreakAction(ownModule, ownDefine, ownScope);
				continueAction.isContinue = true;
				return continueAction;
			case Token.Kind.ReturnKeyword: return this.parseReturnAction(ownModule, ownDefine, ownScope);
			case Token.Kind.YieldKeyword: return this.parseReturnAction(ownModule, ownDefine, ownScope);
			case Token.Kind.FatalKeyword: return this.parseFatalAction(ownModule, ownDefine, ownScope);
			case Token.Kind.FailKeyword: return this.parseFailAction(ownModule, ownDefine, ownScope);
			case Token.Kind.FaultKeyword: return this.parseFaultAction(ownModule, ownDefine, ownScope);

			case Token.Kind.CopyKeyword:
				if (ownDefine is TypeDefine && this.isEmptyParameterListAhead()) return this.parseCopyKeyword(ownModule, ownDefine, ownScope);
				return this.parseCopyAction(ownModule, ownDefine, ownScope);
			case Token.Kind.TakeKeyword: return this.parseTakeAction(ownModule, ownDefine, ownScope);
			//case Token.Kind.SwapKeyword: return this.parseSwapAction(ownModule, ownDefine, ownScope);
			case Token.Kind.FreeKeyword: return this.parseFreeAction(ownModule, ownDefine, ownScope);

			case Token.Kind.LowerCaseWord:
				if (this.isLockStatementAhead(ownDefine)) return this.parseLockAction(ownModule, ownDefine, ownScope);
				if (this.token.isText("step"))
				{
					if (this.isStepPointAhead(ownDefine)) return this.parseStepPoint(ownModule, ownDefine, ownScope);
					if (this.isStepBodyAhead(ownDefine)) return this.parseStepBody(ownModule, ownDefine, ownScope);
				}
				if (this.token.isText("send"))
				{
					if (ownDefine is TypeDefine && this.isEmptyParameterListAhead()) return this.parseSendKeyword(ownModule, ownDefine, ownScope);
					if (this.isSendStatementAhead(ownDefine)) return this.parseSendAction(ownModule, ownDefine, ownScope);
				}
				return this.parseName(ownModule, ownDefine, ownScope);
			case Token.Kind.MeKeyword: return this.parseName(ownModule, ownDefine, ownScope);
			//case Token.Kind.UpperCaseWord: return this.parseTypeName();
			case Token.Kind.UpperCaseWord: return this.parseTypeName();

			case Token.Kind.ConstKeyword:
				var constType = this.tryParseTypeNode()!;
				if (this.token.kind != Token.Kind.CastOperator)
					throw new Compiler.Error($"Expected `::` after a `const` type in an expression: {this.token.toError()}" + Compiler.guide("cast"));
				return constType;

			case Token.Kind.NoneLiteral:

			case Token.Kind.TrueLiteral:
			case Token.Kind.FalseLiteral:

			case Token.Kind.Int8:

			case Token.Kind.UInt8:

			case Token.Kind.Int16:

			case Token.Kind.UInt16:

			case Token.Kind.Int32:

			case Token.Kind.UInt32:

			case Token.Kind.Int64:

			case Token.Kind.UInt64:

			case Token.Kind.Num32:
			case Token.Kind.Num64:

			case Token.Kind.CharLiteral: return this.parseLiteral();
			case Token.Kind.TextLiteral:
			case Token.Kind.RawTextLiteral:
			case Token.Kind.TextPiece: return this.parseTexts(ownModule, ownDefine, ownScope);

			case Token.Kind.ExclamationMark:
			case Token.Kind.MinusOperator: return this.parseUniaryOperator(ownModule, ownDefine, ownScope);

			default:
				throw new Compiler.Error($"Unexpected token - {this.token.kind}: {this.token.toError()}");
		}
	}

	public Node? tryParseOptionalNode(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope)
	{
		switch (this.token.kind)
		{
			case Token.Kind.OpenBrace:
			case Token.Kind.CloseBrace:

			case Token.Kind.OpenBracket:
			case Token.Kind.CloseBracket:

			//case Token.Kind.OpenParameter: // NOTE: Don't exclude open-params as they are allowed to start a Parenthesis.
			case Token.Kind.CloseParameter:

			case Token.Kind.CommaOperator:
			case Token.Kind.ColonOperator:
				return null;

			default:
				return this.parseNode(ownModule, ownDefine, ownScope);
		}
	}

	// ---

	private Node tryParseBracketNode(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope, Node node)
	{
		// Indexing chains: `grid[y][x]`.
		// An empty index, `p[]`, is the value a pointer or `ref` points at.
		while (this.token.kind == Token.Kind.OpenBracket || (this.token.kind == Token.Kind.ArrayPtr && !isTypeNode(node)))
		{
			if (this.token.kind == Token.Kind.ArrayPtr)
			{
				var valueToken = this.token;
				this.readNextToken();
				node = new Bracket(node, valueToken, valueToken, new Node[0]) { isValueOf = true };
				continue;
			}
			node = parseBracket(ownModule, ownDefine, ownScope, node);
		}

		return node;
	}

	private Node tryParseCallNode(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope, Node node)
	{
		if (this.token.kind == Token.Kind.OpenParameter)
		{
			return parseCall(ownModule, ownDefine, ownScope, node);
		}

		return node;
	}

	private Bracket parseBracket(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope, Node node)
	{
		var arguments = this.parseCallArguments(ownModule, ownDefine, ownScope, out var openToken, out var closeToken, Token.Kind.OpenBracket, Token.Kind.CloseBracket);
		return new Bracket(node, openToken, closeToken, arguments);
	}

	private Call parseCall(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope, Node node)
	{
		var arguments = this.parseCallArguments(ownModule, ownDefine, ownScope, out var openToken, out var closeToken, Token.Kind.OpenParameter, Token.Kind.CloseParameter);

		// `me.base(args)` is the base constructor call. `base` is not a member, so it has no other use.
		if (node is DotOperator { nodeA: Name { isMe: true } meName, nodeB: Name baseName } && baseName is not TypeName && baseName.token.isText(Lexer.baseName))
		{
			return new Call(meName, openToken, closeToken, arguments) { isBaseCall = true };
		}
		return new Call(node, openToken, closeToken, arguments);
	}

	// ---

	private Parentheses parseParentheses(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope)
	{
		this.readNextExpectedToken(Token.Kind.OpenParameter);

		var node = this.parseNode(ownModule, ownDefine, ownScope);
		
		this.readNextExpectedToken(Token.Kind.CloseParameter);

		return new Parentheses(node);
	}

	// ---

	private bool isTokenABinaryOperator()
	{
		switch (this.token.kind)
		{
			case Token.Kind.AndKeyword:
			case Token.Kind.OrKeyword:

			case Token.Kind.FailHandlerOperator:
			case Token.Kind.FaultHandlerOperator:
			case Token.Kind.NilHandlerOperator:

			case Token.Kind.EqualOperator:

			case Token.Kind.IsEqualOperator:
			case Token.Kind.NotEqualOperator:

			case Token.Kind.PlusOperator:
			case Token.Kind.MinusOperator:
			case Token.Kind.MultiplyOperator:
			case Token.Kind.DivideOperator:
			case Token.Kind.ModuloOperator:

			case Token.Kind.PlusEqualOperator:
			case Token.Kind.MinusEqualOperator:
			case Token.Kind.MultiplyEqualOperator:
			case Token.Kind.DivideEqualOperator:
			case Token.Kind.ModuloEqualOperator:

			case Token.Kind.BitOrOperator:
			case Token.Kind.BitAndOperator:

			case Token.Kind.LessThanOperator:
			case Token.Kind.GreaterThanOperator:

			case Token.Kind.LessThanOrEqualOperator:
			case Token.Kind.GreaterThanOrEqualOperator:
				return true;
		}

		return false;
	}

	// ---

	private Definition? tryParseDefinition(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope)
	{
		switch (this.token.kind)
		{
			case Token.Kind.EqualOperator: return this.tryParseAssignment(ownModule, ownDefine, ownScope);
			case Token.Kind.OpenBrace: return this.parseLocalScope(ownModule, ownDefine);
		}

		return null;
	}

	private Assignment? tryParseAssignment(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope)
	{
		if (this.token.kind != Token.Kind.EqualOperator) return null;

		var equalToken = this.token;

		this.readNextToken();

		var node = this.parseNode(ownModule, ownDefine, ownScope);
		return new Assignment(equalToken, node);
	}

	private LocalScope parseLocalScope(Module? ownModule, KeyDefine? ownDefine)
	{
		var localScope = new LocalScope();
		var outerModule = this.lexModule;
		var outerScope = this.lexScope;
		this.lexModule = ownModule;
		this.lexScope = localScope;

		localScope.openToken = this.token;
		this.readNextExpectedToken(Token.Kind.OpenBrace);

		while (!this.isDone && this.token.kind != Token.Kind.CloseBrace)
		{
			var node = this.parseNode(ownModule, ownDefine, localScope);
			localScope.addNode(node);
		}

		localScope.closeToken = this.token;
		this.readNextExpectedToken(Token.Kind.CloseBrace);

		this.lexModule = outerModule;
		this.lexScope = outerScope;
		return localScope;
	}

	// ---

	private Definition? tryParseEnumDefinition(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope)
	{
		switch (this.token.kind)
		{
			case Token.Kind.EqualOperator: return this.tryParseAssignment(ownModule, ownDefine, ownScope);
			case Token.Kind.OpenBrace: return this.parseEnumScope(ownModule, ownDefine);
		}

		return null;
	}

	private EnumScope parseEnumScope(Module? ownModule, KeyDefine? ownDefine)
	{
		var enumScope = new EnumScope();

		enumScope.openToken = this.token;
		this.readNextExpectedToken(Token.Kind.OpenBrace);

		while (!this.isDone && this.token.kind != Token.Kind.CloseBrace)
		{
			var enumNameToken = this.token;
			if (enumNameToken.kind != Token.Kind.LowerCaseWord)
			{
				throw new Compiler.Error($"Failed to parse Enum scope: Expected lower-case enum value name - {enumNameToken.toError()}");
			}

			this.readNextToken(true);

			var enumAttributes = this.tryParseAttributes();
			//var enumAssignment = this.tryParseEnumAssignment(ownModule, ownDefine, enumScope);
			var enumField = new EnumValueDefine(ownModule, ownDefine, enumScope, enumNameToken, enumAttributes);

			enumScope.addValueDefine(enumField);
		}

		enumScope.closeToken = this.token;
		this.readNextExpectedToken(Token.Kind.CloseBrace);

		return enumScope;
	}

	//private Assignment? tryParseEnumAssignment(Module? ownModule, KeyDefine? ownDefine, Scope? ownScope)
	//{
	//	if (this.token.kind != Token.Kind.EqualOperator) return null;

	//	var equalToken = this.token;

	//	this.readNextToken();

	//	var literal = this.parseLiteral();
	//	return new Assignment(equalToken, literal);
	//}

	// ---

	private Generic[]? tryParseGenericArgs()
	{
		if (this.token.kind != Token.Kind.LessThanOperator) return null;

		this.readNextToken();

		var generics = new Generic[0];
		while (!this.isDone && this.token.kind != Token.Kind.GreaterThanOperator)
		{
			var parameter = this.parseGeneric();
			generics = generics.Add(new Generic(parameter));
		}

		this.readNextToken();

		return generics;
	}

	private Node parseGeneric()
	{
		var parameter = this.tryParseTypeNode();
		if (parameter == null)
		{
			if (this.token.kind == Token.Kind.DefKeyword)
			{
				this.readNextToken();

				var name = this.readNextExpectedToken(Token.Kind.LowerCaseWord);

				if (this.tryParseTypeNode() is TypeName declaredType)
				{
					parameter = new GenericValueParameter(name, declaredType);
				}
				else throw new Compiler.Error($"Expected value parameter type: {this.token.toError()}");
			}
			else if (this.token.kind == Token.Kind.LowerCaseWord)
			{
				parameter = new Name(this.token);
				this.readNextToken();
			}
			else
			{
				Token? minus = null;
				if (this.token.kind == Token.Kind.MinusOperator)
				{
					minus = this.token;
					this.readNextToken();
				}
				
				switch (this.token.kind)
				{
					case Token.Kind.Int8:
					case Token.Kind.UInt8:
					case Token.Kind.Int16:
					case Token.Kind.UInt16:
					case Token.Kind.Int32:
					case Token.Kind.UInt32:
					case Token.Kind.Int64:
					case Token.Kind.UInt64:
					case Token.Kind.Num32:
					case Token.Kind.Num64:
						break; // These types allowed (with minus).

					case Token.Kind.TextLiteral:
					case Token.Kind.CharLiteral:
					case Token.Kind.TrueLiteral:
					case Token.Kind.FalseLiteral:
						if (minus is Token) throw new Compiler.Error($"Invalid generic compile-time literal: {this.token.toError()}");
						break; // These types allowed (without minus).

					default:
						throw new Compiler.Error($"Expected generic type or compile-time literal: {this.token.toError()}");
				}
					
				
				parameter = this.parseLiteral();

				if (minus is Token sign)
				{
					parameter = parameter is IntegerLiteral integer ? integer.negate(sign) : new UnaryOperator(sign, parameter);
				}
			}
		}

		// A constraint on a type parameter: `<Item Drawable>`. Arguments are separated by `,`.
		if (parameter is TypeName constrained && this.token.kind == Token.Kind.UpperCaseWord)
		{
			constrained.constraintNode = this.tryParseTypeNode();
		}

		if (this.token.kind == Token.Kind.CommaOperator)
		{
			this.readNextToken(); // Skip `,` operator for next parameter.
		}

		return parameter;
	}

	// ---

	private Node[] parseCallArguments(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope, out Token openToken, out Token closeToken, Token.Kind openKind, Token.Kind closeKind)
	{
		openToken = this.readNextExpectedToken(openKind);

		var arguments = new Node[0];
		while (!this.isDone && this.token.kind != closeKind)
		{
			var argument = this.parseNode(ownModule, ownDefine, ownScope);
			arguments = arguments.Add(argument);

			if (this.token.kind == Token.Kind.CommaOperator)
			{
				this.readNextToken(); // Skip `,` operator for next parameter.
			}
		}

		closeToken = this.readNextExpectedToken(closeKind);

		return arguments;
	}

	private ParamDefine[] parseFuncParameters(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope)
	{
		this.readNextExpectedToken(Token.Kind.OpenParameter);

		var parameters = new ParamDefine[0];
		while (!this.isDone && this.token.kind != Token.Kind.CloseParameter)
		{
			if (this.token.kind == Token.Kind.VarArgsOperator)
			{
				if (parameters.Length == 0)
					throw new Compiler.Error($"A named parameter is required before `...`: {this.token.toError()}" + Compiler.guide("variadic"));
				parameters = parameters.Add(this.parseVarArgsParameter(ownModule, ownDefine, ownScope));
				break;
			}

			var parameter = this.parseFuncParameter(ownModule, ownDefine, ownScope, out var inferred);
			if (inferred != null) parameters = parameters.Add(inferred);
			parameters = parameters.Add(parameter);
		}

		this.readNextExpectedToken(Token.Kind.CloseParameter);

		return parameters;
	}

	private VarArgsParamDefine parseVarArgsParameter(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope)
	{
		var operToken = this.readNextExpectedToken(Token.Kind.VarArgsOperator);
		if (this.token.kind != Token.Kind.CloseParameter)
			throw new Compiler.Error($"`...` must be the last parameter: {operToken.toError()}" + Compiler.guide("variadic"));

		return new VarArgsParamDefine(ownModule, ownDefine, ownScope, operToken);
	}

	// ---

	private Token? tryParseParamKeyToken()
	{
		switch (this.token.kind)
		{
			case Token.Kind.DefKeyword:
			case Token.Kind.RefKeyword:
			case Token.Kind.InKeyword:
				var keyToken = this.token;
				this.readNextToken(true);
				return keyToken;
		}

		return null;
	}

	private Token? tryParseReturnKeyToken()
	{
		switch (this.token.kind)
		{
			case Token.Kind.RefKeyword:
			case Token.Kind.OutKeyword:
				var keyToken = this.token;
				this.readNextToken(true);
				return keyToken;
		}

		return null;
	}

	// `inferred` is the type parameter a parameter declares for itself, `shape <T Shape>`. It goes before the
	// parameter, and a call leaves its argument out.
	private ParamDefine parseFuncParameter(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope, out ParamDefine? inferred)
	{
		inferred = null;
		var keyToken = this.tryParseParamKeyToken();

		switch (this.token.kind)
		{
			case Token.Kind.LowerCaseWord:
			case Token.Kind.UpperCaseWord:
				break;

			default:
				throw new Compiler.Error($"Unexpected parameter token: {this.token.toError()}");
		}

		var nameToken = this.token;

		this.readNextToken();

		Node? typeNode;
		if (nameToken.kind == Token.Kind.LowerCaseWord && this.token.kind == Token.Kind.LessThanOperator)
		{
			if (keyToken?.kind == Token.Kind.DefKeyword)
				throw new Compiler.Error($"A `def` parameter cannot declare a type parameter: {this.token.toError()}" + Compiler.guide("def"));
			this.readNextToken();
			var typeToken = this.token;
			if (typeToken.kind != Token.Kind.UpperCaseWord)
				throw new Compiler.Error($"Expected the name of a type parameter, as in `{nameToken.toText()} <T>`: {typeToken.toError()}");
			this.readNextToken();
			Node? inferredConstraint = null;
			if (this.token.kind != Token.Kind.GreaterThanOperator) inferredConstraint = this.tryParseTypeNode();
			this.readNextExpectedToken(Token.Kind.GreaterThanOperator);

			inferred = new ParamDefine(ownModule, ownDefine, ownScope, null, null, typeToken, null, null, null);
			inferred.constraintNode = inferredConstraint;
			inferred.isInferred = true;
			typeNode = new TypeName(typeToken, null, null);
		}
		else typeNode = this.tryParseTypeNode();

		// A type parameter with a constraint: `func show(T Drawable, item T)`.
		Node? constraintNode = null;
		if (nameToken.kind == Token.Kind.UpperCaseWord && keyToken == null && typeNode != null)
		{
			constraintNode = typeNode;
			typeNode = null;
		}

		var typeAttrs = this.tryParseAttributes();
		var typeAssgn = this.tryParseAssignment(ownModule, ownDefine, ownScope);
		var parameter = new ParamDefine(ownModule, ownDefine, ownScope, keyToken, null, nameToken, typeNode, typeAttrs, typeAssgn);
		parameter.constraintNode = constraintNode;

		if (this.token.kind == Token.Kind.CommaOperator)
		{
			this.readNextToken(); // Skip `,` operator for next parameter.
		}

		return parameter;
	}

	// ---

	// The anonymous nodes being parsed, outermost first: `var me.body { var it.chest { ... } }`.
	private TypeDefine? nodeHost;
	private System.Collections.Generic.List<string> nodePath = new();
	// A field of a trait is read twice: where the trait declares it, to check how it is written, and once
	// for each type that takes the trait, as a field of that type.
	private bool isTraitDeclaration; // The first reading: a node's braces are passed over.
	private TypeDefine? traitGiver; // The trait itself: the types of its fields are named in its module.
	private TypeDefine? traitTaker; // The later readings: the type that takes the trait, which is `me` in a node the trait declares.

	private void requireNodeWord(Token meToken, bool isDeclaration)
	{
		var isIt = meToken.isText("it");
		if (isIt && this.nodePath.Count == 0)
			throw new Compiler.Error($"`it` is the node being declared, inside `var me.name {{ ... }}`. There is none here: {meToken.toError()}");
		if (!isIt && isDeclaration && this.nodePath.Count != 0)
			throw new Compiler.Error($"Inside a node, a field or function of the node is declared with `it`. `me` is the `{this.nodeHost!.nameToken.toText()}` the node is part of: {meToken.toError()}");
	}

	private Token? tryParseDefineMeToken(bool needsDot = false)
	{
		var meToken = this.token;
		if (meToken.kind != Token.Kind.MeKeyword) return null;
		this.requireNodeWord(meToken, true);

		this.readNextToken(true);

		if (this.token.kind == Token.Kind.DotOperator)
		{
			this.readNextToken();
		}
		else if (needsDot)
		{
			throw new Compiler.Error($"Expected `{Lexer.DotOperator}` after `me` keyword: {meToken.toError()}");
		}

		return meToken;
	}

	// ---

	private UsingDefine parseUsingKeyword(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope)
	{
		var keyToken = this.token;
		this.readNextToken();

		Node? definition = null;
		if (this.token.kind != Token.Kind.AttributeOperator)
		{
			definition = this.parseNode(ownModule, ownDefine, ownScope);
		}

		var attributes = this.tryParseAttributes();
		var usingDefine = new UsingDefine(ownModule, ownDefine, ownScope, keyToken, definition, attributes);

		return usingDefine;
	}

	// `def me.rightArm = me.body.chest.rightArm`: a second name for a field at a path inside the type.
	private Node parsePathAlias(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope, Token nameToken)
	{
		if (ownDefine is not TypeDefine owner || ownModule == null || ownScope == null)
			throw new Compiler.Error($"`def me.{nameToken.toText()} = ...` names a path inside a type, so it is written in one: {nameToken.toError()}");
		var equal = this.token;
		this.readNextToken();

		var start = this.token;
		var startsHere = start.kind == Token.Kind.MeKeyword && start.isText("it") == (this.nodePath.Count != 0);
		if (!startsHere)
		{
			var word = this.nodePath.Count != 0 ? "it" : "me";
			throw new Compiler.Error($"`def {word}.{nameToken.toText()}` is another name for a field inside this type, so it is followed by a path from `{word}`, as in `= {word}.body.arm`: {equal.toError()}");
		}
		this.readNextToken();

		var path = new System.Collections.Generic.List<Token>();
		while (this.token.kind == Token.Kind.DotOperator)
		{
			this.readNextToken();
			if (this.token.kind != Token.Kind.LowerCaseWord)
				throw new Compiler.Error($"Expected a field name in the path of `{nameToken.toText()}`: {this.token.toError()}");
			path.Add(this.token);
			this.readNextToken();
		}
		if (path.Count == 0)
			throw new Compiler.Error($"`{nameToken.toText()}` would be another name for `{start.toText()}` itself. Name a field inside it: {start.toError()}");

		if (owner.pathAliases == null) owner.pathAliases = new();
		foreach (var alias in owner.pathAliases)
		{
			if (alias.name.isText(nameToken))
				throw new Compiler.Error($"`{nameToken.toText()}` is declared twice ({alias.name.toError()}): {nameToken.toError()}");
		}
		owner.pathAliases.Add(new TypeDefine.PathAlias { name = nameToken, path = path.ToArray() });

		// Nothing is stored for it; an empty block stands where it was written.
		return new ImplBlock(equal, ownModule, ownScope, null, null, this);
	}

	// A field of a trait, parsed again as a field of a type that implements the trait.
	internal Node parseTraitField(Module module, TypeDefine type, CodeScope typeScope, TypeDefine trait)
	{
		this.nodePath = new System.Collections.Generic.List<string>();
		this.nodeHost = null;
		this.traitTaker = type;
		this.traitGiver = trait;
		return this.parseVarKeyword(module, type, typeScope);
	}

	private Node parseVarKeyword(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope)
	{
		if (ownDefine is TypeDefine { keyToken.kind: Token.Kind.TraitKeyword } fieldTrait)
		{
			// A field of a trait is not part of the trait: each type that takes the trait gets the field,
			// parsed from here as one of its own. An empty block stands where it was written.
			var startParser = this;
			this.isTraitDeclaration = true;
			var written = this.parseVarKeyword(ownModule, null, ownScope);
			this.isTraitDeclaration = false;
			if (written is not VarDefine { meToken: not null } field || field.keyToken.kind != Token.Kind.VarKeyword)
				throw new Compiler.Error($"A `trait` declares functions, and fields as `var me.name Type`: {startParser.token.toError()}" + Compiler.guide("trait"));
			foreach (var other in fieldTrait.traitFields)
			{
				if (other.name.isText(field.nameToken))
					throw new Compiler.Error($"`{field.nameToken.toText()}` is declared twice ({other.name.toError()}): {field.nameToken.toError()}");
			}
			fieldTrait.traitFields.Add(new TypeDefine.TraitField { name = field.nameToken, parser = startParser });
			return new ImplBlock(startParser.token, ownModule!, ownScope!, null, null, this);
		}

		var keyToken = this.token;
		this.readNextToken(true);

		var meToken = this.tryParseDefineMeToken();
		var nameToken = this.token;
		if (nameToken.kind != Token.Kind.LowerCaseWord)
		{
			throw new Compiler.Error($"Expected lower-case name after `{keyToken.toText()}` define: {nameToken.toError()}");
		}

		this.readNextToken();

		if (keyToken.kind == Token.Kind.DefKeyword && meToken != null && this.token.kind == Token.Kind.EqualOperator)
			return this.parsePathAlias(ownModule, ownDefine, ownScope, nameToken);

		if (this.token.kind == Token.Kind.BitOrOperator)
			return this.parseFieldGroup(ownModule, ownDefine, ownScope, keyToken, meToken, nameToken);

		Token? arrayToken = null;
		if (this.token.kind == Token.Kind.ArrayPtr)
		{
			arrayToken = this.token;
			this.readNextToken();
		}
		var typeName = this.tryParseTypeNode();
		// `var me.wing as Carrier { ... }`: a node that implements the trait.
		System.Collections.Generic.List<Node>? nodeTraits = null;
		Token? asToken = null;
		if (typeName == null && meToken != null && arrayToken == null && this.token.kind == Token.Kind.LowerCaseWord && this.token.isText("as"))
		{
			asToken = this.token;
			nodeTraits = new System.Collections.Generic.List<Node>();
			do {
				this.readNextToken(true);
				nodeTraits.Add(this.tryParseTypeNode() ?? throw new Compiler.Error($"Expected a trait after `as`: {asToken.Value.toError()}"));
			} while (this.token.kind == Token.Kind.CommaOperator);
			if (this.token.kind != Token.Kind.OpenBrace)
				throw new Compiler.Error($"`as` is followed by the node: `var me.{nameToken.toText()} as SomeTrait {{ ... }}`: {asToken.Value.toError()}");
		}
		var isNode = false;
		if (typeName == null && this.token.kind == Token.Kind.OpenBrace && meToken != null && arrayToken == null)
		{
			typeName = this.parseNodeType(ownModule, ownDefine, ownScope, nameToken, nodeTraits, asToken);
			isNode = true;
		}
		var typeAttrs = this.tryParseAttributes();
		var typeAssgn = this.tryParseAssignment(ownModule, ownDefine, ownScope);
		var varDefine = new VarDefine(ownModule, ownDefine, ownScope, keyToken, meToken, nameToken, typeName, typeAttrs, typeAssgn);
		// The type of a node is one of the taker. Any other type is named where the trait is.
		if (this.traitGiver != null && meToken != null && !isNode)
		{
			varDefine.declaredScope = this.traitGiver.ownScope;
			varDefine.declaredModule = this.traitGiver.ownModule;
		}
		varDefine.flexibleArrayToken = arrayToken;

		return varDefine;
	}

	// `var me.x|y|z T`: fields of one type declared together, which can be read and written in any combination, as `v.zy`.
	// Each is a field as `var me.x T` declares it. The last is returned; the others are added to the type here, in order.
	private Node parseFieldGroup(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope, Token keyToken, Token? meToken, Token firstName)
	{
		var bar = this.token;
		if (keyToken.kind != Token.Kind.VarKeyword || meToken == null || ownDefine is not TypeDefine || ownScope == null)
			throw new Compiler.Error($"Only the fields of a type are declared together, as `var me.x|y|z Type`: {bar.toError()}");

		var names = new System.Collections.Generic.List<Token> { firstName };
		while (this.token.kind == Token.Kind.BitOrOperator)
		{
			this.readNextToken();
			if (this.token.kind != Token.Kind.LowerCaseWord)
				throw new Compiler.Error($"Expected the name of a field after `|`: {this.token.toError()}");
			names.Add(this.token);
			this.readNextToken();
		}
		for (int i = 0; i < names.Count; ++i)
		{
			if (names[i].toText().Length != 1)
				throw new Compiler.Error($"Fields declared together are named by one letter each, so that `value.{names[0].toText()[0]}{names[names.Count - 1].toText()[0]}` names two of them: {names[i].toError()}");
			for (int j = 0; j < i; ++j)
			{
				if (names[j].isText(names[i]))
					throw new Compiler.Error($"`{names[i].toText()}` is declared twice: {names[i].toError()}");
			}
		}

		// The type is read once for each field, so that each has a type node of its own.
		var typeStart = this;
		var group = new System.Collections.Generic.List<VarDefine>();
		for (int i = 0; i < names.Count; ++i)
		{
			var each = typeStart;
			var typeName = each.tryParseTypeNode();
			if (typeName == null)
				throw new Compiler.Error($"Fields declared together have one type, written after them: `var me.{names[0].toText()}|{names[1].toText()} Type`: {bar.toError()}");
			var attributes = each.tryParseAttributes();
			if (each.token.kind == Token.Kind.EqualOperator)
				throw new Compiler.Error($"Fields declared together take no value; assign each in `init`: {each.token.toError()}" + Compiler.guide("init"));

			var field = new VarDefine(ownModule, ownDefine, ownScope, keyToken, meToken, names[i], typeName, attributes, null);
			if (each.traitGiver != null)
			{
				field.declaredScope = each.traitGiver.ownScope;
				field.declaredModule = each.traitGiver.ownModule;
			}
			field.swizzleGroup = group;
			group.Add(field);
			if (i + 1 < names.Count) ownScope.addNode(field);
			else this = each;
		}
		return group[group.Count - 1];
	}

	// `var me.body { ... }`: an anonymous node of the host. It is a type of its own, stored inline in the host,
	// that only this field has.
	private Node parseNodeType(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope, Token nameToken, System.Collections.Generic.List<Node>? traits = null, Token? asToken = null)
	{
		if (this.isTraitDeclaration)
		{
			// A node of a trait is not part of the trait: each type that takes the trait gets the node, read from here as its own.
			this.skipBody("node", nameToken);
			return new TypeName(Token.TypeName("_TraitNode"), null, null);
		}
		if (ownDefine is not TypeDefine owner || ownScope == null)
			throw new Compiler.Error($"A node (`var me.{nameToken.toText()} {{ ... }}`) is declared in a type: {nameToken.toError()}");
		var isNested = owner.nodeHost != null;
		if (!isNested && owner.keyToken.kind is not (Token.Kind.EntityKeyword or Token.Kind.ObjectKeyword or Token.Kind.PieceKeyword))
			throw new Compiler.Error($"A node is part of an `entity`, an `object` or a `piece`, not of a `{owner.keyToken.toText()}`: {nameToken.toError()}" + Compiler.guide("entity"));
		if (owner.name.genericArgs != null)
			throw new Compiler.Error($"A generic type cannot have nodes yet: {nameToken.toError()}");

		var typeToken = Token.TypeName($"{owner.nameToken.toText()}_{nameToken.toText()}");
		typeToken.line = nameToken.line;
		var keyToken = Token.PieceKeyword;
		keyToken.line = nameToken.line;
		var node = new TypeDefine(ownModule, owner, ownScope, keyToken, null, new TypeName(typeToken, null, null), null, null);
		node.nodeHost = isNested ? owner.nodeHost : owner;
		node.nodeParent = owner;
		node.nodeField = nameToken.toText();

		var outerHost = this.nodeHost;
		// In a node that a trait declares, `me` is the type that takes the trait, as in a default body.
		if (this.traitTaker != null) this.nodeHost = outerHost ?? owner;
		else this.nodeHost = node.nodeHost;
		this.nodePath.Add(node.nodeField);
		node.setDefinition(this.parseLocalScope(ownModule, node));
		this.nodePath.RemoveAt(this.nodePath.Count - 1);
		this.nodeHost = outerHost;

		if (traits != null && ownModule != null && node.definition is CodeScope nodeScope)
		{
			foreach (var trait in traits)
			{
				var block = new ImplBlock(asToken!.Value, ownModule, nodeScope, null, trait, this);
				block.selfType = node;
				block.traitGiver = this.traitGiver;
				block.hasNoBody = true;
				ImplBlock.inTypes.Add(block);
				nodeScope.addNode(block);
			}
		}

		ownScope.addNode(node);
		return new TypeName(typeToken, null, null);
	}

	private Module parseModuleKeyword(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope)
	{
		var keyToken = this.token;
		this.readNextToken(true);

		var nameToken = this.token;
		if (nameToken.kind != Token.Kind.UpperCaseWord)
			throw new Compiler.Error($"A module name must be an UpperCase word: {nameToken.toError()}");

		var existingModule = this.source.scope.modules?.FirstOrDefault(m => m.nameToken.isText(nameToken));
		if (existingModule != null)
		{
			throw new Compiler.Error($"Duplicate module definition: {nameToken.toError()}");
		}

		this.readNextToken();

		// `module Name<T, U Trait> { }`: a generic module. Its body is kept as source, and read once for each
		// list of arguments it is named with.
		Generic[]? parameters = null;
		if (this.token.kind == Token.Kind.LessThanOperator)
		{
			var open = this.token;
			parameters = this.tryParseGenericArgs();
			if (parameters == null || parameters.Length == 0)
				throw new Compiler.Error($"A generic module names its type parameters, as in `module {nameToken.toText()}<T> {{ ... }}`: {open.toError()}");
			if (ownDefine is not Module)
				throw new Compiler.Error($"A generic module is declared in a module, not inside a type: {nameToken.toError()}");
		}

		// `module Name Some.Trait { }`: the module takes a trait. The trait says what kind of module it is.
		Node? traitNode = null;
		if (this.token.kind == Token.Kind.UpperCaseWord)
		{
			if (parameters != null)
				throw new Compiler.Error($"A generic module takes no trait: {nameToken.toError()}");
			traitNode = this.tryParseTypeNode();
			if (this.token.kind != Token.Kind.OpenBrace)
				throw new Compiler.Error($"A module that takes a trait is written with a body, as in `module {nameToken.toText()} GPU.Shader {{ ... }}`: {nameToken.toError()}");
		}

		var typeAttrs = this.tryParseAttributes();
		if (typeAttrs != null)
			throw new Compiler.Error($"A module takes no attribute. What kind of module it is, is said by the trait after its name, as in `module {nameToken.toText()} GPU.Shader {{ ... }}`: {nameToken.toError()}");
		var module = new Module(this.package, ownModule, ownDefine, ownScope, keyToken, null, nameToken, typeAttrs);
		module.traitNode = traitNode;
		//var module = (existingModule != null) ? existingModule : new Module(ownModule, ownDefine, scope, keyToken, null, nameToken, typeAttrs);

		if (parameters != null)
		{
			if (this.token.kind != Token.Kind.OpenBrace)
				throw new Compiler.Error($"A generic module is written with a body, as in `module {nameToken.toText()}<T> {{ ... }}`: {nameToken.toError()}");

			module.typeParameters = new GenericDefine[parameters.Length];
			for (int i = 0; i < parameters.Length; ++i)
			{
				if (parameters[i].typeNode is not TypeName parameter || parameter.genericArgs != null || parameter.hasDecorations())
					throw new Compiler.Error($"A parameter of a generic module is a type name, with a trait after it when it has a constraint (`<T>`, `<T Loadable>`): {nameToken.toError()}");
				for (int j = 0; j < i; ++j)
				{
					if (module.typeParameters[j].nameToken.isText(parameter.token))
						throw new Compiler.Error($"`{nameToken.toText()}` names the parameter `{parameter.token.toText()}` twice: {parameter.token.toError()}");
				}
				var define = new GenericDefine(ownModule, module, ownScope, parameter, i);
				define.constraintNode = parameter.constraintNode;
				parameter.constraintNode = null;
				module.typeParameters[i] = define;
			}

			module.templateBody = this;
			this.skipBody("module body", nameToken);

			module.setDefinition(null);
			ModuleBinding.addTemplate(module);
			return module;
		}

		// `module Name = Some.Path`: a second name for a module.
		if (this.token.kind == Token.Kind.EqualOperator)
		{
			this.readNextToken();
			module.aliasNode = this.tryParseTypeNode() ?? throw new Compiler.Error($"`module {nameToken.toText()} = ...` names a module, as in `module {nameToken.toText()} = Some.Path`: {this.token.toError()}");
			if (module.aliasNode.findTail<TypeName>()!.hasDecorations())
				throw new Compiler.Error($"`module {nameToken.toText()} = ...` names a module, written without marks: {nameToken.toError()}");
			module.setDefinition(null);
			ModuleBinding.addAlias(module);
			return module;
		}

		var moduleDefinition = this.tryParseDefinition(module, module, ownScope); // NOTE: Pass `module` instead of `ownModule` so Definition points to new Module NOT it's parent.
		if (moduleDefinition == null) throw new Compiler.Error($"Expected module definition: {nameToken.toError()}");
		module.setDefinition(moduleDefinition);

		return module;
	}

	// Passes over a `{ ... }` body that is read later, from a copy of the parser taken in front of it.
	private void skipBody(string what, Token where)
	{
		int depth = 0;
		do {
			if (this.token.kind == Token.Kind.OpenBrace) depth++;
			if (this.token.kind == Token.Kind.CloseBrace) depth--;
			if (this.token.kind == Token.Kind.TextPiece) this.skipFormattedText();
			else this.readNextToken();
		} while (!this.isDone && depth != 0);

		// The file ends at the brace that closes the body, with no line end after it.
		if (depth == 1 && this.isDone && this.token.kind == Token.Kind.CloseBrace) depth = 0;
		if (depth != 0) throw new Compiler.Error($"Unclosed {what}: {where.toError()}");
	}

	// The rest of a text literal that has values written into it, from its first piece on.
	private void skipFormattedText()
	{
		var line = this.token.line;
		var isEnd = false;
		while (!isEnd)
		{
			this.context = Context.TextMark;
			this.readNextToken();
			while (this.token.kind != Token.Kind.TextMark)
			{
				if (this.token.kind == Token.Kind.None)
					throw new Compiler.Error($"A backtick in this text literal is never closed {this.whereText(line)}");
				this.readNextToken();
			}
			this.context = Context.Code;

			this.readTextPiece();
			isEnd = this.token.kind == Token.Kind.TextEnd;
		}
		this.readNextToken();
	}

	// The body of a generic module, read as the body of `module`: the module one list of arguments makes.
	internal LocalScope parseModuleBody(Module module)
	{
		this.nodeHost = null;
		this.nodePath = new System.Collections.Generic.List<string>();
		return this.parseLocalScope(module, module);
	}

	private TypeDefine parseTypeKeyword(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope)
	{
		var keyToken = this.token;
		//switch (keyToken.kind)
		//{
		//	case Token.Kind.StructKeyword:
		//	case Token.Kind.AspectKeyword:
		//	case Token.Kind.ObjectKeyword:
		//	case Token.Kind.EntityKeyword:
		//	case Token.Kind.TraitKeyword:
		//	case Token.Kind.EnumKeyword: break; // Allow
		//	default: throw new Compiler.Error($"Invalid `type` keyword token: {this.token.toError()}");
		//}

		this.readNextToken(true);

		var name = this.parseTypeName();
		var baseNode = this.tryParseTypeNode();
		var typeAttrs = this.tryParseAttributes();
		var typeDefine = new TypeDefine(ownModule, ownDefine, ownScope, keyToken, null, name, baseNode, typeAttrs);
		var typeDefinition = (keyToken.kind == Token.Kind.EnumKeyword) ?
			this.tryParseEnumDefinition(ownModule, typeDefine, ownScope) :
			this.tryParseTypeDefinition(ownModule, typeDefine, ownScope);
		
		typeDefine.setDefinition(typeDefinition);

		return typeDefine;
	}

	private Definition? tryParseTypeDefinition(Module? ownModule, TypeDefine owner, CodeScope? ownScope)
	{
		if (this.token.kind != Token.Kind.EqualOperator)
			return this.tryParseDefinition(ownModule, owner, ownScope);
		
		var equal = this.token;
		
		this.readNextToken();
		
		var target = this.tryParseTypeNode();
		if (target == null)
			throw new Compiler.Error($"A type alias requires a type name: {equal.toError()}");
		
		return new Assignment(equal, target);
	}

	private ReturnDefine? tryParseFuncReturnDefine(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope, Token funcNameToken)
	{
		var returnKeyToken = this.tryParseReturnKeyToken();
		var typeNode = this.tryParseTypeNode();
		if (returnKeyToken != null && typeNode == null)
		{
			throw new Compiler.Error($"Expected return type after `{returnKeyToken.Value}`: {this.token.toError()}");
		}

		if (typeNode == null) return null;

		return new ReturnDefine(ownModule, ownDefine, ownScope, returnKeyToken, funcNameToken, typeNode);
	}

	private FuncDefine parseInitKeyword(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope)
	{
		var keyToken = this.token;
		if (ownDefine is Module module)
		{
			if (module.entryPoint != null)
				throw new Compiler.Error($"A module can only declare one entry point: {keyToken.toError()}");
			this.readNextToken(true);
			if (this.token.kind != Token.Kind.LowerCaseWord || this.token.toText() != "main")
				throw new Compiler.Error($"The entry point of a program is written `init main()`: {keyToken.toError()}" + Compiler.guide("entryPoint"));
			this.readNextToken(true);
			if (this.token.kind != Token.Kind.OpenParameter || this.parseFuncParameters(ownModule, ownDefine, ownScope).Length != 0)
				throw new Compiler.Error($"The entry point takes no arguments: `init main()`: {keyToken.toError()}" + Compiler.guide("entryPoint"));
			var entry = new FuncDefine(ownModule, ownDefine, ownScope, keyToken, null, this.makeHiddenInvalidToken(), null, null, null);
			if (this.token.kind != Token.Kind.OpenBrace)
				throw new Compiler.Error($"A module entry point requires a body: {keyToken.toError()}");
			entry.setDefinition(this.parseLocalScope(ownModule, entry));
			module.entryPoint = entry;
			return entry;
		}
		this.readNextToken(true);

		var nameToken = this.makeHiddenInvalidToken();
		var isNamed = this.token.kind == Token.Kind.LowerCaseWord;
		if (isNamed)
		{
			nameToken = this.token;
			this.readNextToken(true);
		}
		
		var isDefine = isNamed && this.token.kind == Token.Kind.EqualOperator;
		var parameters = isDefine ? null : this.parseFuncParameters(ownModule, ownDefine, ownScope);
		if (ownDefine is TypeDefine { nodeHost: not null } && (isNamed || parameters == null || parameters.Length != 0))
			throw new Compiler.Error($"A node is set up with its host, so its `init` takes no arguments and has no name: `init() {{ ... }}`: {keyToken.toError()}" + Compiler.guide("init"));
		var typeNode = (ownDefine is TypeDefine ownerTypeDefine)
			? ownerTypeDefine.makeSelfTypeName()
			: throw new Compiler.Error($"Invalid hidden type node define: {this.token.toError()}");
		
		var typeAttrs = this.tryParseAttributes();
		
		Token? returnKeyToken = null;
		if (ownDefine is TypeDefine initOwnerType)
		{
			if (initOwnerType.isOwningHeapType()) returnKeyToken = Token.OutKeyword;
			else if (initOwnerType.keyToken.kind == Token.Kind.EntityKeyword) returnKeyToken = Token.RefKeyword;
		}
		
		var returnDefine = new ReturnDefine(ownModule, ownDefine, ownScope, returnKeyToken, keyToken, typeNode);
		var funcDefine = new FuncDefine(ownModule, ownDefine, ownScope, keyToken, null, nameToken, parameters, returnDefine, typeAttrs);
		var funcDefinition = this.tryParseDefinition(ownModule, funcDefine, ownScope);
		
		funcDefine.isInitializerDefine = isDefine;
		
		if (funcDefinition is Assignment alias && !isNamed)
			throw new Compiler.Error($"An initializer alias requires a name: {alias.equalToken.toError()}");
		
		funcDefine.setDefinition(funcDefine.lowerAlias(funcDefinition));

		return funcDefine;
	}

	private ImplBlock parseImplKeyword(Module? module, KeyDefine? owner, CodeScope? scope)
	{
		var keyword = this.token;
		// Inside a type, `impl as Trait { ... }` implements the trait for that type.
		var selfType = owner as TypeDefine;
		if (module == null || (owner is not Module && selfType == null) || scope == null)
			throw new Compiler.Error($"`impl` requires module scope: {keyword.toError()}" + Compiler.guide("impl"));
		this.readNextToken(true);

		Node? target = null;
		if (selfType == null) target = this.tryParseTypeNode() ?? throw new Compiler.Error($"Expected a type after `impl`: {keyword.toError()}" + Compiler.guide("impl"));
		else if (this.token.kind == Token.Kind.MeKeyword) return this.parseNodeImpl(module, selfType, scope, keyword);
		else if (this.token.kind != Token.Kind.LowerCaseWord || !this.token.isText("as"))
			throw new Compiler.Error($"Inside a type, `impl` is written `impl as SomeTrait {{ ... }}`, or `impl me.node {{ ... }}` for a node of the type. An `impl` of another type goes at module scope: {keyword.toError()}" + Compiler.guide("impl"));

		// `impl Type as Trait { ... }` implements a trait for the type.
		Node? trait = null;
		if (this.token.kind == Token.Kind.LowerCaseWord && this.token.isText("as"))
		{
			var asToken = this.token;
			this.readNextToken(true);
			trait = this.tryParseTypeNode() ?? throw new Compiler.Error($"Expected a trait after `as`: {asToken.toError()}");
		}

		if (this.token.kind != Token.Kind.OpenBrace)
			throw new Compiler.Error($"Expected an `impl` body: {this.token.toError()}" + Compiler.guide("impl"));
		
		var bodyParser = this;
		this.skipBody("`impl` body", keyword);
		
		// The body is parsed later, from this copy: it keeps the node it was written in.
		bodyParser.nodePath = new System.Collections.Generic.List<string>(this.nodePath);
		var block = new ImplBlock(keyword, module, scope, target, trait, bodyParser);
		if (selfType != null)
		{
			block.selfType = selfType;
			ImplBlock.inTypes.Add(block);
		}
		return block;
	}

	// `impl me.body.chest { ... }` inside a type or its `impl`: more fields and functions for a node, which
	// has no name of its own to extend.
	private ImplBlock parseNodeImpl(Module module, TypeDefine selfType, CodeScope scope, Token keyword)
	{
		var ownPath = this.nodePath;
		var startParser = this;
		startParser.nodePath = new System.Collections.Generic.List<string>(ownPath);
		var block = this.parseNodeImplNow(module, selfType, scope, keyword, false);
		if (block != null) return block;

		// The node is not there yet. A trait the type takes may declare it, and those nodes are made when the
		// `impl` blocks are attached: this one is read again then (`ImplBlock.attachPendingNodes`).
		this = startParser;
		this.nodePath = ownPath;
		while (this.token.kind != Token.Kind.OpenBrace && !this.isDone) this.readNextToken();
		if (this.token.kind != Token.Kind.OpenBrace)
			throw new Compiler.Error($"Expected an `impl` body: {this.token.toError()}" + Compiler.guide("impl"));
		this.skipBody("`impl` body", keyword);
		ImplBlock.pendingNodes.Add(new ImplBlock.PendingNode { parser = startParser, module = module, selfType = selfType, scope = scope, keyword = keyword });
		return new ImplBlock(keyword, module, scope, null, null, this);
	}

	// Reads a pending `impl me.node { }` again. False when the node is still not there; with `isFinal` that is the error.
	internal bool parsePendingNodeImpl(Module module, TypeDefine selfType, CodeScope scope, Token keyword, bool isFinal)
	{
		this.nodePath = new System.Collections.Generic.List<string>(this.nodePath);
		return this.parseNodeImplNow(module, selfType, scope, keyword, isFinal) != null;
	}

	// The node that `name` means in `node`: a node declared there, or the node a path name of it
	// (`def me.name = me.path`) leads to. Null when there is none.
	private static TypeDefine? findNodeStep(TypeDefine node, string name, CodeScope scope, int depth)
	{
		if (node.definition is CodeScope { typeDefines: not null } nodeScope)
		{
			foreach (var candidate in nodeScope.typeDefines)
			{
				if (candidate.nodeParent == node && candidate.nodeField == name) return candidate;
			}
		}
		// A node declared earlier in the block this `impl` is written in is not in its type's scope yet.
		if (scope.typeDefines != null)
		{
			foreach (var candidate in scope.typeDefines)
			{
				if (candidate.nodeParent == node && candidate.nodeField == name) return candidate;
			}
		}
		if (node.pathAliases == null || depth > 32) return null;
		foreach (var alias in node.pathAliases)
		{
			if (!alias.name.isText(name)) continue;
			var target = node;
			foreach (var field in alias.path)
			{
				target = findNodeStep(target, field.toText(), scope, depth + 1);
				if (target == null) return null;
			}
			return target;
		}
		return null;
	}

	private ImplBlock? parseNodeImplNow(Module module, TypeDefine selfType, CodeScope scope, Token keyword, bool isFinal)
	{
		var start = this.token;
		this.requireNodeWord(start, false);
		if (!start.isText("it") && selfType.nodeHost != null)
			throw new Compiler.Error($"Inside a node, a deeper node is extended from `it`, as in `impl it.name {{ ... }}`: {start.toError()}");
		this.readNextToken();

		var node = selfType;
		var written = start.toText();
		while (this.token.kind == Token.Kind.DotOperator)
		{
			this.readNextToken();
			var step = this.token;
			if (step.kind != Token.Kind.LowerCaseWord)
				throw new Compiler.Error($"Expected the name of a node after `{written}.`: {step.toError()}");
			var next = findNodeStep(node, step.toText(), scope, 0);
			if (next == null)
			{
				if (!isFinal) return null;
				throw new Compiler.Error($"`{written}.{step.toText()}` is not a node of `{selfType.nameToken.toText()}`. A node is declared as `var {written}.{step.toText()} {{ ... }}` or by a trait the type takes, and a path name (`def`) may lead to one: {step.toError()}");
			}
			node = next;
			written += "." + step.toText();
			this.readNextToken();
		}
		if (node == selfType)
			throw new Compiler.Error($"`impl {written}` names no node. Name one, as in `impl {written}.body {{ ... }}`: {start.toError()}");
		if (this.token.kind != Token.Kind.OpenBrace)
			throw new Compiler.Error($"Expected an `impl` body: {this.token.toError()}" + Compiler.guide("impl"));
		if (node.definition is not CodeScope target)
			throw new Compiler.Error($"`impl` requires a node with a body: {keyword.toError()}" + Compiler.guide("impl"));

		// The body is parsed as the node's own: `it` is the node, `me` its host.
		// Inside a node that a trait declares, `me` stays the type that takes the trait.
		var path = new System.Collections.Generic.List<string>();
		for (var up = node; up != null && up != this.traitTaker && up.nodeHost != null; up = up.nodeParent) path.Insert(0, up.nodeField!);
		var outerHost = this.nodeHost;
		var outerPath = this.nodePath.ToArray();
		this.nodeHost = this.traitTaker ?? node.nodeHost;
		this.nodePath.Clear();
		this.nodePath.AddRange(path);
		var body = this.parseLocalScope(module, node);
		this.nodePath.Clear();
		this.nodePath.AddRange(outerPath);
		this.nodeHost = outerHost;

		foreach (var member in body.nodes)
		{
			if (member is ImplBlock) continue;
			if (member is not VarDefine && member is not FuncDefine && member is not TypeDefine { nodeHost: not null })
				throw new Compiler.Error($"Only fields, nodes and functions are allowed in the `impl` of a node: {keyword.toError()}" + Compiler.guide("impl"));
			((NamedDefine)member).ownScope = target;
			target.addNode(member);
		}
		return new ImplBlock(keyword, module, scope, null, null, this);
	}

	internal LocalScope parseImplBody(Module module, TypeDefine type) => this.parseLocalScope(module, type);

	private FuncDefine parseFiniKeyword(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope)
	{
		var keyword = this.token;
		
		if (ownDefine is not TypeDefine type || (
				!type.isOwningHeapType() &&
				!type.isOwningInlineType() &&
				!type.isEntity() &&
				!type.isAspect()
			) || type.hasAttribute<CAttribute>())
			throw new Compiler.Error($"`fini` requires a non-extern object, memory, entity, aspect, piece, or tuple type: {keyword.toError()}" + Compiler.guide("fini"));
		
		if (type.finalizer != null)
			throw new Compiler.Error($"A type can declare only one `fini`: {keyword.toError()}" + Compiler.guide("fini"));
		
		this.readNextToken(true);
		
		if (this.token.kind != Token.Kind.OpenParameter)
			throw new Compiler.Error($"Expected `()` after `fini`: {this.token.toError()}" + Compiler.guide("fini"));
		
		this.readNextToken(true);
		
		if (this.token.kind != Token.Kind.CloseParameter)
			throw new Compiler.Error($"`fini` takes no parameters: {this.token.toError()}" + Compiler.guide("fini"));
		
		this.readNextToken(true);
		
		var finiAttrs = this.tryParseAttributes();
		var function = new FuncDefine(ownModule, type, ownScope, keyword, Token.MeKeyword, TypeDefine.finiName, null, null, finiAttrs);
		if (this.tryParseDefinition(ownModule, function, ownScope) is not CodeScope body)
			throw new Compiler.Error($"`fini` requires a body: {keyword.toError()}" + Compiler.guide("fini"));
		
		function.setDefinition(body);
		type.finalizer = function;
		
		return function;
	}

	// True when the text after the current token is `()`.
	private bool isEmptyParameterListAhead()
	{
		var text = this.source.text;
		int i = this.index;
		while (i < text.Length && (text[i] == ' ' || text[i] == '\t')) ++i;
		if (i >= text.Length || text[i] != '(') return false;
		++i;
		while (i < text.Length && (text[i] == ' ' || text[i] == '\t')) ++i;
		return i < text.Length && text[i] == ')';
	}

	// `copy() { ... }` in a `piece` or `tuple`: runs on the new record after its fields were copied from the source.
	private FuncDefine parseCopyKeyword(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope)
	{
		var keyword = this.token;

		if (ownDefine is not TypeDefine type || !type.isOwningInlineType() || type.hasAttribute<CAttribute>())
			throw new Compiler.Error($"A `copy` member requires a non-extern `piece` or `tuple` type: {keyword.toError()}" + Compiler.guide("copy"));

		if (type.copier != null)
			throw new Compiler.Error($"A type can declare only one `copy`: {keyword.toError()}" + Compiler.guide("copy"));

		this.readNextToken(true);

		if (this.token.kind != Token.Kind.OpenParameter)
			throw new Compiler.Error($"Expected `()` after `copy`: {this.token.toError()}" + Compiler.guide("copy"));

		this.readNextToken(true);

		if (this.token.kind != Token.Kind.CloseParameter)
			throw new Compiler.Error($"`copy` takes no parameters: the new record is `me`, with its fields already copied: {this.token.toError()}" + Compiler.guide("copy"));

		this.readNextToken(true);

		var copyAttrs = this.tryParseAttributes();
		var funcKeyword = keyword;
		funcKeyword.kind = Token.Kind.FuncKeyword;
		var function = new FuncDefine(ownModule, type, ownScope, funcKeyword, Token.MeKeyword, TypeDefine.copierName, null, null, copyAttrs);
		if (this.tryParseDefinition(ownModule, function, ownScope) is not CodeScope body)
			throw new Compiler.Error($"`copy` requires a body: {keyword.toError()}" + Compiler.guide("copy"));

		function.setDefinition(body);
		type.copier = function;

		return function;
	}

	// `send() { ... }` in a `piece` or `tuple`: runs before a value goes to another thread, after its fields were sent.
	private FuncDefine parseSendKeyword(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope)
	{
		var keyword = this.token;

		if (ownDefine is not TypeDefine type || !type.isOwningInlineType() || type.hasAttribute<CAttribute>())
			throw new Compiler.Error($"A `send` member requires a non-extern `piece` or `tuple` type: {keyword.toError()}" + Compiler.guide("send"));

		if (type.sender != null)
			throw new Compiler.Error($"A type can declare only one `send`: {keyword.toError()}" + Compiler.guide("send"));

		this.readNextToken(true);
		this.readNextToken(true);
		this.readNextToken(true);

		var sendAttrs = this.tryParseAttributes();
		var funcKeyword = keyword;
		funcKeyword.kind = Token.Kind.FuncKeyword;
		var function = new FuncDefine(ownModule, type, ownScope, funcKeyword, Token.MeKeyword, TypeDefine.senderName, null, null, sendAttrs);
		if (this.tryParseDefinition(ownModule, function, ownScope) is not CodeScope body)
			throw new Compiler.Error($"`send` requires a body: {keyword.toError()}" + Compiler.guide("send"));

		function.setDefinition(body);
		type.sender = function;

		return function;
	}

	// `send x`: `send` is a word with this meaning only at the start of a statement in a function, before a name
	// on the same line.
	// `step name` in a function: a part of it that is written elsewhere. `step` is a word like any other
	// where it is not followed by a name on its line, so a variable may still be called `step`.
	private bool isStepPointAhead(KeyDefine? ownDefine)
	{
		if (ownDefine is not FuncDefine) return false;
		var probe = this;
		probe.readNextToken();
		if (probe.token.line != this.token.line || probe.token.kind != Token.Kind.LowerCaseWord) return false;
		probe.readNextToken();
		return probe.token.line != this.token.line || probe.token.kind == Token.Kind.AttributeOperator || probe.token.kind == Token.Kind.CloseBrace;
	}

	// The body of a step: `step me.name { ... }` for an `init`, `step me.function.name { ... }` for a member
	// function (`it` in a node), and `step function.name { ... }` for a function without `me`.
	private bool isStepBodyAhead(KeyDefine? ownDefine)
	{
		if (ownDefine is FuncDefine) return false;
		var probe = this;
		probe.readNextToken();
		if (probe.token.line != this.token.line) return false;
		if (probe.token.kind != Token.Kind.LowerCaseWord && probe.token.kind != Token.Kind.MeKeyword) return false;
		probe.readNextToken();
		return probe.token.kind == Token.Kind.DotOperator;
	}

	private Node parseStepPoint(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope)
	{
		var point = new StepPoint();
		point.keyToken = this.token;
		this.readNextToken();
		point.nameToken = this.token;
		this.readNextToken();
		var isMarked = false;
		while (this.token.kind == Token.Kind.AttributeOperator)
		{
			this.readNextToken();
			if (isMarked || this.token.kind != Token.Kind.LowerCaseWord || !(this.token.isText("required") || this.token.isText("optional")))
				throw new Compiler.Error($"A `step` is marked `@required` or `@optional`, once: {this.token.toError()}" + Compiler.guide("step"));
			point.isRequired = this.token.isText("required");
			isMarked = true;
			this.readNextToken();
		}
		if (!isMarked)
			throw new Compiler.Error($"Say whether the step must be written: `step {point.nameToken.toText()} @optional` or `step {point.nameToken.toText()} @required`: {point.nameToken.toError()}" + Compiler.guide("step"));
		point.module = ownModule;
		point.function = (FuncDefine)ownDefine!;
		point.scope = ownScope!;
		StepPoint.points.Add(point);
		return point;
	}

	private Node parseStepBody(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope)
	{
		var body = new StepPoint.Body();
		body.keyToken = this.token;
		this.readNextToken();
		if (this.token.kind == Token.Kind.MeKeyword)
		{
			var isIt = this.token.isText("it");
			if (ownDefine is not TypeDefine || isIt != (this.nodePath.Count != 0))
				throw new Compiler.Error($"A step of a function with `me` is written in the type, as `step me.name {{ ... }}`, and in a node as `step it.function.name {{ ... }}`: {this.token.toError()}" + Compiler.guide("step"));
			body.meToken = this.token;
			this.readNextToken();
			this.readNextToken(); // The dot.
		}
		if (this.token.kind != Token.Kind.LowerCaseWord)
			throw new Compiler.Error($"Expected the name of a step, as in `step me.setup {{ ... }}`: {this.token.toError()}" + Compiler.guide("step"));
		body.nameToken = this.token;
		this.readNextToken();
		if (this.token.kind == Token.Kind.DotOperator)
		{
			this.readNextToken();
			if (this.token.kind != Token.Kind.LowerCaseWord)
				throw new Compiler.Error($"Expected the name of a step after the function, as in `step me.update.before {{ ... }}`: {this.token.toError()}" + Compiler.guide("step"));
			body.functionToken = body.nameToken;
			body.nameToken = this.token;
			this.readNextToken();
		}
		if (body.meToken == null && body.functionToken == null)
			throw new Compiler.Error($"A step is named with its function: `step me.{body.nameToken.toText()} {{ ... }}` for a step of the `init`, or `step function.{body.nameToken.toText()} {{ ... }}`: {body.nameToken.toError()}" + Compiler.guide("step"));
		if (this.token.kind != Token.Kind.OpenBrace)
			throw new Compiler.Error($"The body of a step is written in braces, as in `step me.setup {{ ... }}`: {this.token.toError()}" + Compiler.guide("step"));
		body.module = ownModule;
		body.type = ownDefine as TypeDefine;
		// The list of nodes being read is shared and changes after this: the body keeps its own, for `it`.
		var kept = this;
		kept.nodePath = new System.Collections.Generic.List<string>(this.nodePath);
		body.parser = kept;
		var start = this;
		this.skipBody("step", body.nameToken);
		StepPoint.bodies.Add(body);
		// An empty block stands where the body was written: its statements become part of the function.
		var block = new ImplBlock(body.keyToken, ownModule!, ownScope!, null, null, start);
		block.isStepBody = true;
		return block;
	}

	// The statements of a step's body, read as statements of `function` in its scope. The parser is at the `{`.
	internal System.Collections.Generic.List<Node> parseStepStatements(Module? module, FuncDefine function, CodeScope scope)
	{
		this.lexModule = module;
		this.lexScope = scope;
		this.readNextExpectedToken(Token.Kind.OpenBrace);
		var statements = new System.Collections.Generic.List<Node>();
		while (!this.isDone && this.token.kind != Token.Kind.CloseBrace)
		{
			statements.Add(this.parseNode(module, function, scope));
		}
		return statements;
	}

	// A step's body does not return from the function it is part of, and does not use its locals.
	internal void checkStepBody(System.Collections.Generic.HashSet<string> locals, Token nameToken)
	{
		int depth = 0;
		var before = Token.Kind.OpenBrace;
		do {
			if (this.token.kind == Token.Kind.OpenBrace) depth++;
			if (this.token.kind == Token.Kind.CloseBrace) depth--;
			if (this.token.kind == Token.Kind.ReturnKeyword)
				throw new Compiler.Error($"A step is a part of its function and cannot return from it: {this.token.toError()}" + Compiler.guide("step"));
			if (this.token.kind == Token.Kind.LowerCaseWord && before != Token.Kind.DotOperator && locals.Contains(this.token.toText()))
				throw new Compiler.Error($"`{this.token.toText()}` is a local of the function the step `{nameToken.toText()}` is part of. A step uses `me` and what the type has, not the locals of its function: {this.token.toError()}" + Compiler.guide("step"));
			before = this.token.kind;
			if (this.token.kind == Token.Kind.TextPiece) this.skipFormattedText();
			else this.readNextToken();
		} while (!this.isDone && depth != 0);
	}

	private bool isSendStatementAhead(KeyDefine? ownDefine)
	{
		if (ownDefine is not FuncDefine) return false;
		var probe = this;
		probe.readNextToken();
		return probe.token.line == this.token.line && (probe.token.kind == Token.Kind.LowerCaseWord || probe.token.kind == Token.Kind.MeKeyword);
	}

	private KeyAction parseSendAction(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope)
	{
		var keyToken = this.token;
		this.readNextToken();
		var node = this.parseNode(ownModule, ownDefine, ownScope);
		return new SendAction(ownModule, ownDefine, ownScope, keyToken, node);
	}

	// A function of a trait that has a body, parsed again as a function of a type that implements the trait.
	// `me` is that type, also when it is a node.
	internal FuncDefine parseDefaultFunction(Module module, TypeDefine type, CodeScope typeScope)
	{
		this.nodePath = new System.Collections.Generic.List<string>();
		this.nodeHost = null;
		return this.parseFuncKeyword(module, type, typeScope);
	}

	// A default body of a kind of shader, read as a function of the module that takes it.
	internal FuncDefine parseModuleDefaultFunction(Module module, CodeScope moduleScope)
	{
		return this.parseFuncKeyword(module, module, moduleScope);
	}

	private FuncDefine parseFuncKeyword(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope)
	{
		var keyToken = this.token;
		var inTrait = ownDefine is TypeDefine { keyToken.kind: Token.Kind.TraitKeyword };
		var startParser = this;
		this.readNextToken(true);

		var meToken = this.tryParseDefineMeToken(false);

		var nameToken = this.token;
		switch (nameToken.kind)
		{
			case Token.Kind.LowerCaseWord:
				this.readNextToken(true);
				break;

			case Token.Kind.PlusOperator:
			case Token.Kind.MinusOperator:
			case Token.Kind.MultiplyOperator:
			case Token.Kind.DivideOperator:
			case Token.Kind.IsEqualOperator: // `func me == (other T) Bool`. `!=` is its opposite.
			case Token.Kind.ArrayPtr: // The index operator: `func me [](index Count) T`.
				this.readNextToken();
				if (this.token.kind == Token.Kind.EqualOperator)
				{
					// The index setter: `func me []=(index Count, in item T)`.
					nameToken.kind = Token.Kind.ArraySet;
					nameToken.last = this.token.last;
					this.readNextToken();
				}
				break;

			default:
				throw new Compiler.Error($"Unexpected token in function definition: {nameToken.toError()}");
		}

		var parameters = this.parseFuncParameters(ownModule, ownDefine, ownScope);
		var returnDefine = this.tryParseFuncReturnDefine(ownModule, ownDefine, ownScope, nameToken);

		if (nameToken.kind == Token.Kind.ArrayPtr)
		{
			if (keyToken.kind != Token.Kind.FuncKeyword || meToken == null || ownDefine is not TypeDefine)
				throw new Compiler.Error($"The index operator is declared as a member function, `func me [](index Count) T`: {nameToken.toError()}");
			if (parameters.Length != 1 || parameters[0].isSpecializationParameter || parameters[0] is VarArgsParamDefine)
				throw new Compiler.Error($"The index operator takes exactly one `Count` parameter: {nameToken.toError()}");
			if (returnDefine == null)
				throw new Compiler.Error($"The index operator requires a return type: {nameToken.toError()}");
		}

		if (nameToken.kind == Token.Kind.IsEqualOperator)
		{
			if (keyToken.kind != Token.Kind.FuncKeyword || meToken == null || ownDefine is not TypeDefine)
				throw new Compiler.Error($"`==` is declared as a member function, `func me == (other T) Bool`: {nameToken.toError()}");
			if (parameters.Length != 1 || parameters[0].isSpecializationParameter || parameters[0] is VarArgsParamDefine || parameters[0].isIn())
				throw new Compiler.Error($"`==` takes exactly one borrowed parameter, the value to compare with: {nameToken.toError()}");
			if (returnDefine == null)
				throw new Compiler.Error($"`==` returns a `Bool`, as in `func me == (other T) Bool`: {nameToken.toError()}");
		}

		if (nameToken.kind == Token.Kind.ArraySet)
		{
			if (keyToken.kind != Token.Kind.FuncKeyword || meToken == null || ownDefine is not TypeDefine)
				throw new Compiler.Error($"The index setter is declared as a member function, `func me []=(index Count, in item T)`: {nameToken.toError()}");
			if (parameters.Length != 2 || parameters[0].isSpecializationParameter || parameters[1].isSpecializationParameter || parameters[1] is VarArgsParamDefine)
				throw new Compiler.Error($"The index setter takes a `Count` index and the value to store: {nameToken.toError()}");
			if (returnDefine != null)
				throw new Compiler.Error($"The index setter has no return type: {nameToken.toError()}");
		}
		
		if (keyToken.kind == Token.Kind.IterKeyword && (returnDefine == null || nameToken.kind != Token.Kind.LowerCaseWord))
			throw new Compiler.Error($"`iter` requires a name and a yield type: {keyToken.toError()}" + Compiler.guide("iter"));
		
		var implicitOperatorReturn =
			returnDefine == null &&
			meToken != null &&
			nameToken.kind != Token.Kind.LowerCaseWord &&
			ownDefine is TypeDefine { keyToken.kind: Token.Kind.StructKeyword };
		if (implicitOperatorReturn)
			returnDefine = new ReturnDefine(ownModule, ownDefine, ownScope, null, nameToken, ((TypeDefine)ownDefine!).makeSelfTypeName());
		
		var funcAttrs = this.tryParseAttributes();
		var funcDefine = new FuncDefine(ownModule, ownDefine, ownScope, keyToken, meToken, nameToken, parameters, returnDefine, funcAttrs);
		// A function inside a node that a trait declares may use what the trait's module sees, as a default body may.
		if (this.traitGiver != null) funcDefine.traitScope = this.traitGiver.ownScope as CodeScope;
		Definition? funcDefinition = null;
		if (inTrait && this.token.kind == Token.Kind.OpenBrace)
		{
			// A default body. It is not part of the trait: each type that implements the trait without writing
			// this function gets the function, parsed from here as one of its own.
			this.skipBody("function body", nameToken);
			funcDefine.defaultBody = startParser;
		}
		else funcDefinition = this.tryParseDefinition(ownModule, funcDefine, ownScope);
		funcDefine.isDeclaration = funcDefinition == null;

		if (ownDefine is TypeDefine { keyToken.kind: Token.Kind.TraitKeyword } trait)
		{
			// A trait lists what an implementing type offers. The functions are written by `impl Type as Trait`.
			// Whether a function is written with `me` depends on what takes the trait, a type or a module, which is known later.
			if (keyToken.kind != Token.Kind.FuncKeyword || (meToken == null && nameToken.kind != Token.Kind.LowerCaseWord) ||
				(nameToken.kind != Token.Kind.LowerCaseWord && nameToken.kind != Token.Kind.IsEqualOperator))
				throw new Compiler.Error($"A `trait` declares member functions only, as `func me.name(...)`: {nameToken.toError()}" + Compiler.guide("trait"));
			if (funcDefinition != null)
				throw new Compiler.Error($"A function of a `trait` is a declaration, or has a default body in braces: {nameToken.toError()}" + Compiler.guide("trait"));
		}
		else if (funcDefinition == null && ownDefine is TypeDefine flagsOwner && flagsOwner.isFlags())
		{
			// A function of a `@flags` enum, which the compiler declares and the lowering writes. See `Flags`.
		}
		else if (funcDefinition == null && !hasCAttribute(funcAttrs) && !hasCAttribute(ownDefine?.attributes))
		{
			throw new Compiler.Error($"The function `{nameToken.toText()}` requires a body: {nameToken.toError()}");
		}
		
		if (implicitOperatorReturn && funcDefinition is CodeScope operatorBody)
			operatorBody.addNode(
				new ReturnAction(
					ownModule,
					funcDefine,
					operatorBody,
					Token.ReturnKeyword,
					new Name(Token.MeKeyword)
				)
			);
		
		if (keyToken.kind == Token.Kind.IterKeyword && funcDefinition is not CodeScope)
			throw new Compiler.Error($"`iter` requires a body: {keyToken.toError()}" + Compiler.guide("iter"));
		
		funcDefine.setDefinition(funcDefine.lowerAlias(funcDefinition));

		return funcDefine;
	}

	// ---

	private static bool hasCAttribute(Attribute[]? attributes)
	{
		if (attributes == null) return false;
		foreach (var attribute in attributes)
		{
			if (attribute is CAttribute) return true;
		}
		return false;
	}

	private Token makeHiddenInvalidToken()
	{
		var hiddenToken = this.token;
		hiddenToken.kind = Token.Kind.None;
		hiddenToken.last = hiddenToken.index;
		return hiddenToken;
	}

	// ---

	private Attribute[]? tryParseAttributes()
	{
		if (this.token.kind != Token.Kind.AttributeOperator)
		{
			return null;
		}

		var attributes = new Attribute[0];

		while (this.token.kind == Token.Kind.AttributeOperator)
		{
			this.readNextToken();
			attributes = attributes.Add(parseAttribute());
		}

		return attributes;
	}

	private Attribute parseAttribute()
	{
		if (this.token.kind == Token.Kind.LowerCaseWord && this.token.isText("autoCast"))
		{
			this.readNextToken();
			if (this.token.kind != Token.Kind.OpenParameter)
				throw new Compiler.Error($"Expected `(` after `@autoCast`: {this.token.toError()}" + Compiler.guide("autoCast"));
			this.readNextToken();
			var target = this.tryParseTypeNode() ?? throw new Compiler.Error($"Expected a type in `@autoCast`: {this.token.toError()}" + Compiler.guide("autoCast"));
			this.readAtrributeStop();
			return new AutoCastAttribute(target);
		}
		if (this.token.kind == Token.Kind.LowerCaseWord && this.token.isText("needs"))
		{
			this.readNextToken();
			if (this.token.kind != Token.Kind.OpenParameter)
				throw new Compiler.Error($"Expected a type after `@needs`, as in `@needs(Context)`: {this.token.toError()}" + Compiler.guide("needs"));
			this.readNextToken();
			var needed = this.tryParseTypeNode() ?? throw new Compiler.Error($"Expected a type in `@needs`: {this.token.toError()}" + Compiler.guide("needs"));
			this.readAtrributeStop();
			return new NeedsAttribute(needed);
		}
		switch (this.token.kind)
		{
			case Token.Kind.LowerCaseWord:
				if (this.token.isText("extern"))
					throw new Compiler.Error($"`@extern` is written `@C`: {this.token.toError()}" + Compiler.guide("C"));
				else if (this.token.isText(Lexer.unsetAttribute)) return parseUnsetAttribute();
				else if (this.token.isText("unsafe"))
				{
					this.readNextToken();
					return new UnsafeAttribute();
				}
				else if (this.token.isText("noFormat"))
				{
					this.readNextToken();
					return new NoFormatAttribute();
				}
				else if (this.token.isText("inline"))
				{
					this.readNextToken();
					return new InlineAttribute();
				}
				else if (this.token.isText("autoInit"))
				{
					this.readNextToken();
					return new AutoInitAttribute();
				}
				else if (this.token.isText("autoCopy"))
				{
					this.readNextToken();
					return new AutoCopyAttribute();
				}
				else if (this.token.isText("toParam"))
				{
					this.readNextToken();
					return new ToParamAttribute();
				}
				else if (this.token.isText("hidden"))
				{
					this.readNextToken();
					return new HiddenAttribute();
				}
				else if (this.token.isText("shared"))
				{
					this.readNextToken();
					return new SharedAttribute();
				}
				else if (this.token.isText("flags"))
				{
					this.readNextToken();
					return new FlagsAttribute();
				}
				else if (this.token.isText("mode"))
				{
					this.readNextToken();
					return new ModeAttribute();
				}
				else if (this.token.isText("sends"))
				{
					this.readNextToken();
					return new SendsAttribute();
				}
				else if (this.token.isText("stays"))
				{
					this.readNextToken();
					return new StaysAttribute();
				}
				else if (this.token.isText("private"))
				{
					this.readNextToken();
					return new PrivateAttribute();
				}
				else if (this.token.isText("public"))
				{
					this.readNextToken();
					return new PublicAttribute();
				}
				else if (this.token.isText(Lexer.integerAttribute)) return parseIntegerAttribute();
				else if (this.token.isText("boolean"))
				{
					this.readNextToken();
					return new BooleanAttribute();
				}
				else if (this.token.isText(Lexer.decimalAttribute))
				{
					this.readNextToken();
					return new DecimalAttribute();
				}
				break;
		}

		// An attribute for one backend is its UpperCase name: `@C("name")` gives the C spelling.
		if (this.token.kind == Token.Kind.UpperCaseWord)
		{
			if (this.token.isText(Lexer.cAttribute)) return parseCAttribute();
			if (this.token.isText(Lexer.glslAttribute))
			{
				this.readAttributeStart();
				var shaderName = new GLSLAttribute(this.parseLiteral());
				this.readAtrributeStop();
				return shaderName;
			}
		}

		throw new Compiler.Error($"Unknown Attribute - {this.token.toError()}"); ;
	}

	private void readAttributeStart()
	{
		this.readNextToken();
		if (this.token.kind != Token.Kind.OpenParameter)
		{
			throw new Compiler.Error($"Expected '{Lexer.OpenParameter}' after Attribute");
		}

		this.readNextToken();
		this.rejectFormattedText("An attribute");
		if (this.token.kind != Token.Kind.TextLiteral)
		{
			throw new Compiler.Error("Expected Text parameter in Attribute");
		}
	}

	private void readAtrributeStop()
	{
		if (this.token.kind != Token.Kind.CloseParameter)
		{
			throw new Compiler.Error($"Expected '{Lexer.CloseParameter}' closing Attribute: {this.token.toError()}");
		}
		else this.readNextToken();
	}

	private CAttribute parseCAttribute()
	{
		this.readAttributeStart();

		var externName = this.parseLiteral();
		var externAttr = new CAttribute(externName);
		if (this.token.kind == Token.Kind.CommaOperator)
		{
			this.readNextToken();
			externAttr.sizeExpression = this.parseNode(null, null, null);
			if (this.token.kind != Token.Kind.CommaOperator)
				throw new Compiler.Error($"Expected extern alignment: {this.token.toError()}");
			this.readNextToken();
			externAttr.alignmentExpression = this.parseNode(null, null, null);
		}

		this.readAtrributeStop();

		return externAttr;
	}

	private IntegerAttribute parseIntegerAttribute()
	{
		this.readNextToken();
		this.readNextExpectedToken(Token.Kind.OpenParameter);
		if (this.token.kind is not (Token.Kind.TrueLiteral or Token.Kind.FalseLiteral))
			throw new Compiler.Error($"Expected a Boolean signedness flag: {this.token.toError()}");
		bool signed = this.token.kind == Token.Kind.TrueLiteral;
		this.readNextToken();
		this.readAtrributeStop();
		return new IntegerAttribute(signed);
	}

	private UnsetAttribute parseUnsetAttribute()
	{
		this.readNextToken();
		return new UnsetAttribute();
	}

	// ---

	private Node parseName(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope)
	{
		switch (this.token.kind)
		{
			case Token.Kind.MeKeyword:
			case Token.Kind.LowerCaseWord:
			case Token.Kind.UpperCaseWord:
				break;

			default:
				throw new Compiler.Error($"Invalid call: {this.token.toError()}");
		}

		var wordToken = this.token;

		this.readNextToken();

		if (wordToken.kind == Token.Kind.MeKeyword)
		{
			this.requireNodeWord(wordToken, false);
			// Inside a node, `me` is the host.
			if (this.nodePath.Count != 0 && !wordToken.isText("it")) return new NodeHost(wordToken, this.nodeHost!, this.nodePath.ToArray());
		}

		return new Name(wordToken);
	}

	// ---

	private Node? tryParseTypeNode()
	{
		if (this.token.kind is not (Token.Kind.UpperCaseWord or Token.Kind.ConstKeyword))
		{
			return null;
		}

		Token[]? qualifiers = null;
		if (this.token.kind == Token.Kind.ConstKeyword)
		{
			qualifiers = [this.token];
			this.readNextToken();
			if (this.token.kind == Token.Kind.ConstKeyword)
			{
				throw new Compiler.Error($"Duplicate `const`: {this.token.toError()}" + Compiler.guide("const"));
			}
		}

		Node typeNode = this.parseTypeName();
		while (this.token.kind == Token.Kind.DotOperator)
		{
			typeNode = this.parseTypeDotOperator(typeNode);
		}

		if (qualifiers != null)
		{
			var typeName = typeNode.findTail<TypeName>();
			typeName!.qualifierTokens = qualifiers;
		}

		return typeNode;
	}

	private TypeName parseTypeName()
	{
		if (this.token.kind != Token.Kind.UpperCaseWord)
		{
			throw new Compiler.Error($"Expected upper-case word: {this.token.toError()}");
		}

		var nameToken = this.token;
		this.readNextToken();

		var genericArgs = this.tryParseGenericArgs();
		var mark = this.tryParseTypeOptionToken();
		var pointers = this.tryParsePointerTokens();
		
		if (this.token.kind is Token.Kind.QuestionMark or Token.Kind.ExclamationMark)
		{
			throw new Compiler.Error($"A type mark must appear once, before pointer marks: {this.token.toError()}");
		}

		var typeName = new TypeName(nameToken, genericArgs, pointers, mark);
		// It may name a generic module, which is made from its arguments before names are resolved.
		if (genericArgs != null)
			ModuleBinding.sites.Add(new ModuleBinding.Site { name = typeName, module = this.lexModule, scope = this.lexScope });
		return typeName;
	}

	private Token? tryParseTypeOptionToken()
	{
		switch (this.token.kind)
		{
			case Token.Kind.QuestionMark:
			case Token.Kind.ExclamationMark:
				var optionToken = this.token;
				this.readNextToken();
				return optionToken;
		}

		return null;
	}

	private Token[]? tryParsePointerTokens()
	{
		Token[]? pointers = null;

		while (this.token.kind is Token.Kind.MultiplyOperator or Token.Kind.ArrayPtr)
		{
			var pointerToken = this.token;
			this.readNextToken();

			pointers = pointers == null ? [pointerToken] : pointers.Add(pointerToken);
		}

		return pointers;
	}

	//private TypeName parseTypeName()
	//{
	//	if (this.token.kind != Token.Kind.UpperCaseWord)
	//	{
	//		throw new Compiler.Error($"Expected upper-case word: {this.token.toError()}");
	//	}

	//	var nameToken = this.token;
	//	this.readNextToken();

	//	var genericArgs = this.tryParseGenericArgs();
	//	var typeMarktoken = this.tryParseTypeMarkToken();

	//	return new TypeName(nameToken, genericArgs, typeMarktoken);
	//}

	//private Token? tryParseTypeMarkToken()
	//{
	//	switch (this.token.kind)
	//	{
	//		case Token.Kind.MultiplyOperator:
	//		case Token.Kind.QuestionMark:
	//		case Token.Kind.ExclamationMark:
	//			var typeMarkToken = this.token;
	//			this.readNextToken();
	//			return typeMarkToken;
	//	}

	//	return null;
	//}

	// ---

	private IfAction parseIfAction(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope)
	{
		var keyToken = this.token;
		this.readNextToken();

		var condition = this.parseNode(ownModule, ownDefine, ownScope);
		var definition = this.parseLocalScope(ownModule, ownDefine);
		var ifAction = new IfAction(ownModule, ownDefine, ownScope, keyToken, condition, definition);
		//if (definition != null) definition.owner = ifAction;

		return ifAction;
	}

	private ElseAction parseElseAction(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope)
	{
		var keyToken = this.token;
		this.readNextToken();

		Node? condition; // Optional condition - will be null when `{` here.
		if (this.token.kind == Token.Kind.OpenBrace) condition = null;
		else condition = this.parseNode(ownModule, ownDefine, ownScope);

		var definition = this.parseLocalScope(ownModule, ownDefine);
		var elseAction = new ElseAction(ownModule, ownDefine, ownScope, keyToken, condition, definition);
		//if (definition != null) definition.owner = elseAction;

		return elseAction;
	}

	private MatchAction parseMatchAction(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope)
	{
		var keyToken = this.token;
		this.readNextToken();

		var value = this.parseNode(ownModule, ownDefine, ownScope);
		this.readNextExpectedToken(Token.Kind.OpenBrace);

		var cases = new MatchCase[0];
		while (!this.isDone && this.token.kind != Token.Kind.CloseBrace)
		{
			// `else { }` is the branch for every other value.
			if (this.token.kind == Token.Kind.ElseKeyword)
			{
				this.readNextToken();
				if (this.token.kind != Token.Kind.OpenBrace)
					throw new Compiler.Error($"Expected `{{` after the `else` of a `match`: {this.token.toError()}");
				var elseCase = new MatchCase(new Node[0], this.parseLocalScope(ownModule, ownDefine));
				elseCase.isElse = true;
				cases = cases.Add(elseCase);
				continue;
			}

			// Values are separated by whitespace, so a binary operator must be parenthesized.
			var values = new Node[0];
			while (!this.isDone && this.token.kind != Token.Kind.OpenBrace)
			{
				if (this.token.kind == Token.Kind.CloseBrace)
					throw new Compiler.Error($"Expected `{{` after a `match` case: {this.token.toError()}");
				this.joinsTexts = false;
				values = values.Add(this.parseNode(ownModule, ownDefine, ownScope, int.MaxValue));
				this.joinsTexts = true;
			}
			if (values.Length == 0) throw new Compiler.Error($"Expected a `match` case value: {this.token.toError()}" + Compiler.guide("match"));

			var definition = this.parseLocalScope(ownModule, ownDefine);
			cases = cases.Add(new MatchCase(values, definition));
		}
		this.readNextExpectedToken(Token.Kind.CloseBrace);

		return new MatchAction(ownModule, ownDefine, ownScope, keyToken, value, cases);
	}

	private ForAction parseForAction(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope)
	{
		var keyToken = this.token;
		this.readNextToken();

		var condition = this.tryParseOptionalNode(ownModule, ownDefine, ownScope);
		var definition = this.parseLocalScope(ownModule, ownDefine);
		var forAction = new ForAction(ownModule, ownDefine, ownScope, keyToken, condition, definition);
		if (condition is BinaryOperator { token.kind: Token.Kind.EqualOperator } assignment)
		{
			var target = assignment.nodeB is DotOperator dot ? dot.nodeB : assignment.nodeB;
			if (assignment.nodeA is not Name { token.kind: Token.Kind.LowerCaseWord } name || target is not Call call)
				throw new Compiler.Error($"Expected `for name = iterator(...)`: {keyToken.toError()}");
			call.isIteratorCall = true;
			forAction.iteratorCall = call;
			forAction.binding = new VarDefine(ownModule, ownDefine, definition, Token.VarKeyword, null,
				name.token, null, null, null) { isCompilerGenerated = true };
			definition.insertNode(forAction.binding);
			forAction.condition = assignment.nodeB;
		}
		//if (definition != null) definition.owner = forAction;

		return forAction;
	}

	private AllAction parseAllAction(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope)
	{
		var keyToken = this.token;
		this.readNextToken();

		var excluded = new System.Collections.Generic.List<Node>();
		var excludedAbove = new System.Collections.Generic.List<Node>();
		var modes = new System.Collections.Generic.List<AllAction.ModeFilter>();
		var parameters = this.parseAllParameters(ownModule, ownDefine, ownScope, excluded, excludedAbove, modes);

		// `by 64` and `by *`: the rows are handed to the workers in pieces.
		var isBy = this.isByClauseAhead();
		var byToken = this.token;
		Node? by = null;
		if (isBy)
		{
			this.readNextToken();
			if (this.token.kind == Token.Kind.MultiplyOperator) this.readNextToken();
			else by = this.tryParseOptionalNode(ownModule, ownDefine, ownScope) ?? throw new Compiler.Error($"Expected a number of rows or `*` after `by`: {byToken.toError()}" + Compiler.guide("by"));
		}

		var definition = this.parseLocalScope(ownModule, ownDefine);
		var allAction = new AllAction(ownModule, ownDefine, ownScope, keyToken, parameters, definition);
		allAction.excluded = excluded.ToArray();
		allAction.excludedAbove = excludedAbove.ToArray();
		allAction.modes = modes.ToArray();
		if (isBy)
		{
			allAction.isBy = true;
			allAction.byToken = byToken;
			allAction.by = by;
		}
		//if (definition != null) definition.owner = allAction;

		return allAction;
	}

	// `Stage.running` or `Stage.running|loading` in an `all` loop: the hosts in those modes. Null when what follows is not one.
	private AllAction.ModeFilter? tryParseAllMode(bool isExcluded)
	{
		// A type, with its modules in front, then `.` and a name in lower case.
		var probe = this;
		if (probe.token.kind != Token.Kind.UpperCaseWord) return null;
		var path = new System.Collections.Generic.List<Token>();
		while (probe.token.kind == Token.Kind.UpperCaseWord)
		{
			path.Add(probe.token);
			probe.readNextToken();
			if (probe.token.kind != Token.Kind.DotOperator) return null;
			probe.readNextToken();
		}
		if (probe.token.kind != Token.Kind.LowerCaseWord) return null;

		var filter = new AllAction.ModeFilter();
		filter.isExcluded = isExcluded;
		filter.token = path[0];
		Node type = new TypeName(path[0], null, null);
		this.readNextToken();
		for (var i = 1; i < path.Count; ++i)
		{
			this.readNextToken(); // `.`
			type = new DotOperator(Token.DotOperator, type, new TypeName(path[i], null, null));
			this.readNextToken();
		}
		filter.type = type;
		this.readNextToken(); // `.`

		var values = new System.Collections.Generic.List<Token>();
		values.Add(this.token);
		this.readNextToken();
		while (this.token.kind == Token.Kind.BitOrOperator)
		{
			var bar = this.token;
			this.readNextToken();
			if (this.token.kind != Token.Kind.LowerCaseWord)
				throw new Compiler.Error($"Expected a value of the enum after `|`, as in `Stage.running|loading`: {bar.toError()}" + Compiler.guide("mode"));
			values.Add(this.token);
			this.readNextToken();
		}
		filter.values = values.ToArray();
		return filter;
	}

	private ParamDefine[] parseAllParameters(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope, System.Collections.Generic.List<Node> excluded, System.Collections.Generic.List<Node> excludedAbove, System.Collections.Generic.List<AllAction.ModeFilter> modes)
	{
		var parameters = new ParamDefine[0];
		while (!this.isDone && this.token.kind != Token.Kind.OpenBrace)
		{
			if (this.isByClauseAhead()) break;
			// `!Life` leaves out the entity types that have the aspect. It binds nothing.
			if (this.token.kind == Token.Kind.ExclamationMark)
			{
				var mark = this.token;
				this.readNextToken();
				// `!up Place`: leaves out the nodes that have a node above with the aspect.
				var isAbove = this.token.kind == Token.Kind.LowerCaseWord && this.token.isText("up");
				if (isAbove) this.readNextToken();
				// `!Stage.cached` leaves out the hosts in that mode.
				var leftMode = isAbove ? null : this.tryParseAllMode(true);
				if (leftMode != null)
				{
					modes.Add(leftMode);
					if (this.token.kind == Token.Kind.CommaOperator) this.readNextToken();
					continue;
				}
				var type = this.tryParseTypeNode() ?? throw new Compiler.Error($"Expected an aspect type after `!` in an `all` loop: {mark.toError()}" + Compiler.guide("all"));
				if (isAbove) excludedAbove.Add(type);
				else excluded.Add(type);
				if (this.token.kind == Token.Kind.CommaOperator) this.readNextToken();
				continue;
			}

			var mode = this.tryParseAllMode(false);
			if (mode != null)
			{
				modes.Add(mode);
				if (this.token.kind == Token.Kind.CommaOperator) this.readNextToken();
				continue;
			}

			// `up parent Place`: the aspect of the nearest node above the one the loop visits.
			var isUp = false;
			if (this.token.kind == Token.Kind.LowerCaseWord && this.token.isText("up"))
			{
				var probe = this;
				probe.readNextToken();
				isUp = probe.token.kind == Token.Kind.LowerCaseWord;
				if (isUp) this.readNextToken();
			}

			var parameter = this.parseFuncParameter(ownModule, ownDefine, ownScope, out var inferred);
			if (inferred != null) throw new Compiler.Error($"An `all` loop cannot declare a type parameter: {inferred.nameToken.toError()}" + Compiler.guide("all"));
			parameter.isUp = isUp;
			// The `?` of `up parent Place?` belongs to the binding the loop makes, not to the parameter.
			if (isUp) parameter.takeOptionalUp();
			parameters = parameters.Add(parameter);
		}

		return parameters;
	}

	private BreakAction parseBreakAction(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope)
	{
		var keyToken = this.token;
		this.readNextToken();

		return new BreakAction(ownModule, ownDefine, ownScope, keyToken);
	}

	private ReturnAction parseReturnAction(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope)
	{
		var keyToken = this.token;
		this.readNextToken();

		// A `return` that produces no value ends at the end of its line: in an iterator, an `init`, and a function without a return type.
		// What follows on the next line is the next statement, not its value.
		var returnsNothing = ownDefine != null && (ownDefine.keyToken.kind == Token.Kind.IterKeyword || ownDefine.keyToken.kind == Token.Kind.InitKeyword ||
			(ownDefine is FuncDefine { keyToken.kind: Token.Kind.FuncKeyword, returnDefine: null }));
		Node? result = null;
		if (!(keyToken.kind == Token.Kind.ReturnKeyword && returnsNothing && this.token.line != keyToken.line))
		{
			result = this.tryParseOptionalNode(ownModule, ownDefine, ownScope);
		}
		return new ReturnAction(ownModule, ownDefine, ownScope, keyToken, result);
	}

	private FatalAction parseFatalAction(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope)
	{
		var keyToken = this.token;
		this.readNextToken();

		this.rejectFormattedText("`fatal`");
		if (this.token.kind != Token.Kind.TextLiteral)
			throw new Compiler.Error($"`fatal` requires a text literal message: {keyToken.toError()}" + Compiler.guide("fatal"));
		var message = this.token;
		this.readNextToken();

		return new FatalAction(ownModule, ownDefine, ownScope, keyToken, message);
	}

	private FailAction parseFailAction(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope)
	{
		var keyToken = this.token;
		this.readNextToken();

		return new FailAction(ownModule, ownDefine, ownScope, keyToken);
	}

	private FaultAction parseFaultAction(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope)
	{
		var keyToken = this.token;
		this.readNextToken();

		var value = this.tryParseOptionalNode(ownModule, ownDefine, ownScope);
		if (value == null) throw new Compiler.Error($"`fault` requires an error value: {keyToken.toError()}" + Compiler.guide("fault"));
		return new FaultAction(ownModule, ownDefine, ownScope, keyToken, value);
	}

	// The right side of `!!`: `name Type { ... }`, `{ ... }` or a path-ending statement.
	private FaultHandler parseFaultHandler(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope, Token operToken, Node nodeA)
	{
		if (this.token.kind == Token.Kind.OpenBrace)
			return new FaultHandler(ownModule, ownDefine, ownScope, operToken, nodeA, null, null, this.parseLocalScope(ownModule, ownDefine));

		if (this.token.kind == Token.Kind.LowerCaseWord)
		{
			var nameToken = this.token;
			this.readNextToken();
			var typeNode = this.tryParseTypeNode();
			if (typeNode == null || this.token.kind != Token.Kind.OpenBrace)
				throw new Compiler.Error($"Expected `!! name ErrorType {{ ... }}`: {nameToken.toError()}");

			var block = this.parseLocalScope(ownModule, ownDefine);
			var binding = new VarDefine(ownModule, ownDefine, block, Token.VarKeyword, null, nameToken, typeNode, null, null) { isFaultBinding = true };
			block.insertNode(binding);
			return new FaultHandler(ownModule, ownDefine, ownScope, operToken, nodeA, binding, null, block);
		}

		var handler = this.parseNode(ownModule, ownDefine, ownScope, binaryPrecedence(operToken.kind) + 1);
		if (!FailHandler.isExit(handler))
			throw new Compiler.Error($"`!!` needs a typed clause, a block, or `return`, `break`, `fail`, `fault` or `fatal`: {operToken.toError()}" + Compiler.guide("handleFault"));
		return new FaultHandler(ownModule, ownDefine, ownScope, operToken, nodeA, null, handler, null);
	}

	// ---

	private CopyAction parseCopyAction(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope)
	{
		var keyToken = this.token;
		this.readNextToken();

		var node = this.parsePostfixNode(ownModule, ownDefine, ownScope);
		return new CopyAction(ownModule, ownDefine, ownScope, keyToken, node);
	}

	private TakeAction parseTakeAction(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope)
	{
		var keyToken = this.token;
		this.readNextToken();

		var node = this.parsePostfixNode(ownModule, ownDefine, ownScope);
		return new TakeAction(ownModule, ownDefine, ownScope, keyToken, node);
	}

	// `lock` is a statement only where a name follows it, inside a function: `lock count {`, `lock n = Stats.count {`.
	// Anywhere else it is an ordinary name.
	// In the header of an `all` loop, `by` starts the clause when a parameter cannot: a parameter named `by`
	// is followed by its type.
	private bool isByClauseAhead()
	{
		if (this.token.kind != Token.Kind.LowerCaseWord || !this.token.isText("by")) return false;
		var probe = this;
		probe.readNextToken();
		return probe.token.kind != Token.Kind.UpperCaseWord && probe.token.kind != Token.Kind.ConstKeyword;
	}

	private bool isLockStatementAhead(KeyDefine? ownDefine)
	{
		if (ownDefine is not FuncDefine || !this.token.isText("lock")) return false;
		var probe = this;
		probe.readNextToken();
		return probe.token.line == this.token.line && (probe.token.kind == Token.Kind.LowerCaseWord || probe.token.kind == Token.Kind.UpperCaseWord);
	}

	// `lock a, b { }` and `lock n = a { }`, where `n` is a short name for `a` inside the block.
	private KeyAction parseLockAction(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope)
	{
		var keyToken = this.token;
		this.readNextToken();

		var targets = new System.Collections.Generic.List<Node>();
		var names = new System.Collections.Generic.List<BinaryOperator>();
		while (!this.isDone && this.token.kind != Token.Kind.OpenBrace)
		{
			var target = this.tryParseOptionalNode(ownModule, ownDefine, ownScope) ?? throw new Compiler.Error($"Expected the `@shared` variable to lock: {keyToken.toError()}" + Compiler.guide("shared"));
			if (target is BinaryOperator { token.kind: Token.Kind.EqualOperator } named)
			{
				if (named.nodeA is not Name { token.kind: Token.Kind.LowerCaseWord }) throw new Compiler.Error($"Expected `lock name = variable`: {keyToken.toError()}");
				names.Add(named);
				target = named.nodeB;
			}
			targets.Add(target);
			if (this.token.kind == Token.Kind.CommaOperator) this.readNextToken();
			else if (this.token.kind != Token.Kind.OpenBrace) throw new Compiler.Error($"Expected `,` or `{{` after a locked variable: {this.token.toError()}");
		}
		if (targets.Count == 0) throw new Compiler.Error($"Expected the `@shared` variable to lock: {keyToken.toError()}" + Compiler.guide("shared"));

		var body = this.parseLocalScope(ownModule, ownDefine);
		// A short name is a `ref` to the variable, declared first in the block.
		for (var i = names.Count - 1; i >= 0; --i)
		{
			var name = (Name)names[i].nodeA;
			body.insertNode(new VarDefine(ownModule, ownDefine, body, Token.RefKeyword, null, name.token, null, null, new Assignment(names[i].token, names[i].nodeB)));
		}
		return new FreeScope(ownModule, ownDefine, ownScope, keyToken, body) { lockTargets = targets.ToArray() };
	}

	private KeyAction parseFreeAction(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope)
	{
		var keyToken = this.token;
		this.readNextToken();

		if (this.token.kind == Token.Kind.OpenBrace)
			return new FreeScope(ownModule, ownDefine, ownScope, keyToken, this.parseLocalScope(ownModule, ownDefine));
		var node = this.parseNode(ownModule, ownDefine, ownScope);
		return new FreeAction(ownModule, ownDefine, ownScope, keyToken, node);
	}

	// ---

	private Node parseUniaryOperator(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope)
	{
		var operToken = this.token;

		this.readNextToken();
		var operandToken = this.token;

		var node = this.parsePostfixNode(ownModule, ownDefine, ownScope);
		if (operToken.kind == Token.Kind.MinusOperator && operandToken.kind != Token.Kind.MinusOperator &&
			node is IntegerLiteral integer) return integer.negate(operToken);
		return new UnaryOperator(operToken, node);
	}

	private DotOperator parseDotOperator(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope, Node nodeA)
	{
		var operToken = this.token;

		this.readNextToken();

		var nodeB = this.parseSingleNode(ownModule, ownDefine, ownScope);
		if (nodeB is TypeName { genericArgs: not null } written) written.pathPrefix = nodeA;
		return new DotOperator(operToken, nodeA, nodeB);
	}

	private static int binaryPrecedence(Token.Kind kind)
	{
		switch (kind)
		{
			case Token.Kind.EqualOperator:
			case Token.Kind.PlusEqualOperator:
			case Token.Kind.MinusEqualOperator:
			case Token.Kind.MultiplyEqualOperator:
			case Token.Kind.DivideEqualOperator:
			case Token.Kind.ModuloEqualOperator:
				return 0;
			case Token.Kind.FailHandlerOperator:
			case Token.Kind.FaultHandlerOperator:
			case Token.Kind.NilHandlerOperator:
				return 1; // Handlers.
			case Token.Kind.OrKeyword:
				return 2;
			case Token.Kind.AndKeyword:
				return 3;
			case Token.Kind.BitOrOperator:
			case Token.Kind.BitAndOperator:
				return 5;
			case Token.Kind.PlusOperator:
			case Token.Kind.MinusOperator:
				return 6;
			case Token.Kind.MultiplyOperator:
			case Token.Kind.DivideOperator:
			case Token.Kind.ModuloOperator:
				return 7;
			default:
				return 4; // Comparisons.
		}
	}

	private static bool isRightAssociative(Token.Kind kind)
	{
		return binaryPrecedence(kind) == 0; // Assignments.
	}

	private Node parseBinaryOperator(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope, Node nodeA)
	{
		var operToken = this.token;

		this.readNextToken();

		if (operToken.kind == Token.Kind.FailHandlerOperator)
		{
			if (this.token.kind == Token.Kind.OpenBrace)
				return new FailHandler(ownModule, ownDefine, ownScope, operToken, nodeA, null, this.parseLocalScope(ownModule, ownDefine));
			var handler = this.parseNode(ownModule, ownDefine, ownScope, binaryPrecedence(operToken.kind) + 1);
			return new FailHandler(ownModule, ownDefine, ownScope, operToken, nodeA, handler, null);
		}

		if (operToken.kind == Token.Kind.FaultHandlerOperator)
			return this.parseFaultHandler(ownModule, ownDefine, ownScope, operToken, nodeA);

		var rightPrecedence = binaryPrecedence(operToken.kind);
		if (!isRightAssociative(operToken.kind)) rightPrecedence++;
		var nodeB = this.parseNode(ownModule, ownDefine, ownScope, rightPrecedence);
		return new BinaryOperator(operToken, nodeA, nodeB);
	}

	private DotOperator parseTypeDotOperator(Node nodeA)
	{
		var operatorToken = this.token;
		if (operatorToken.kind != Token.Kind.DotOperator)
		{
			throw new Compiler.Error($"Invalid type node operator: {this.token.toError()}");
		}

		this.readNextToken();

		var nodeB = this.parseTypeName();
		if (nodeB == null) throw new Compiler.Error($"Invalid statement after type node operator: {this.token.toError()}");

		if (nodeB.genericArgs != null) nodeB.pathPrefix = nodeA;
		return new DotOperator(operatorToken, nodeA, nodeB);
	}

	// ---

	private Literal parseLiteral()
	{
		Literal literal;
		if (this.token.kind == Token.Kind.RawTextLiteral)
		{
			literal = makeTextLiteral(this.token.toText(), false, this.token.line);
		}
		else if (this.token.kind == Token.Kind.TextLiteral && this.token.toText().Contains(Lexer.FormatMark))
		{
			// An escaped format mark is a plain one once the literal is read.
			var written = this.token.toText();
			literal = makeTextLiteral(written.Substring(1, written.Length - 2), true, this.token.line);
		}
		else
		{
			literal = Literal.create(this.token);
		}
		this.readNextToken();
		return literal;
	}

	// The values of a `match` case are separated by whitespace, so two text literals in a row are two values there.
	private bool joinsTexts = true;

	// A text literal, and every text literal written directly after it: `"foo" "bar"` is `"foobar"`, so a long
	// text is written over several lines. Two plain literals become one literal. With a formatted one among them
	// the pieces join the chain a formatted text is.
	private Node parseTexts(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope)
	{
		var text = this.parseText(ownModule, ownDefine, ownScope);
		while (this.joinsTexts && (this.token.kind == Token.Kind.TextLiteral || this.token.kind == Token.Kind.RawTextLiteral || this.token.kind == Token.Kind.TextPiece))
		{
			var next = this.parseText(ownModule, ownDefine, ownScope);
			if (text is TextLiteral first && next is TextLiteral second)
			{
				// Both are spelled as C reads them, in quotes.
				var a = first.token.toText();
				var b = second.token.toText();
				var joined = a.Substring(0, a.Length - 1) + b.Substring(1);
				var token = new Token(new Source(joined)) { kind = Token.Kind.TextLiteral, index = 0, last = joined.Length, line = first.token.line };
				text = new TextLiteral(token);
				continue;
			}

			var plus = text is BinaryOperator { isFormattedText: true } left ? left.token : ((BinaryOperator)next).token;
			text = new BinaryOperator(plus, text, next) { isFormattedText = true };
		}
		return text;
	}

	private Node parseText(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope)
	{
		if (this.token.kind == Token.Kind.TextPiece) return this.parseFormattedText(ownModule, ownDefine, ownScope);
		return this.parseLiteral();
	}

	// "Hello `name`!" is the chain `"Hello " + (name) + "!"`: the pieces are literals, and each expression between
	// two marks is parsed like any other.
	private Node parseFormattedText(Module? ownModule, KeyDefine? ownDefine, CodeScope? ownScope)
	{
		var line = this.token.line;
		// The chain's operators carry the whole literal as their text, so an error shows it, with its line and file.
		var whole = this.token;
		whole.index--;
		whole.kind = Token.Kind.PlusOperator;
		var operands = new System.Collections.Generic.List<Node>();
		// The first piece leads the chain even when it is empty, so the chain starts with a text.
		operands.Add(makeTextLiteral(this.token.toText(), true, line));

		var isEnd = false;
		while (!isEnd)
		{
			this.context = Context.TextMark;
			this.readNextToken();
			if (this.token.kind == Token.Kind.TextMark)
				throw new Compiler.Error($"Nothing is written between two backticks of this text literal; write `\\{Lexer.FormatMark}` for the character itself {this.whereText(line)}");
			if (this.token.kind == Token.Kind.None)
				throw new Compiler.Error($"A backtick in this text literal is never closed {this.whereText(line)}");

			var expression = this.parseNode(ownModule, ownDefine, ownScope);
			if (this.token.kind != Token.Kind.TextMark)
				throw new Compiler.Error($"Expected the closing backtick of a value in a text literal: {this.token.toError()}");
			this.context = Context.Code;
			operands.Add(new Parentheses(expression));

			this.readTextPiece();
			isEnd = this.token.kind == Token.Kind.TextEnd;
			if (this.token.length != 0) operands.Add(makeTextLiteral(this.token.toText(), true, line));
		}
		whole.last = this.index;
		this.readNextToken();

		Node chain = operands[0];
		for (int i = 1; i < operands.Count; ++i)
		{
			chain = new BinaryOperator(whole, chain, operands[i]) { isFormattedText = true };
		}
		return chain;
	}

	// For a place that takes a text literal only.
	private void rejectFormattedText(string place)
	{
		if (this.token.kind != Token.Kind.TextPiece) return;
		throw new Compiler.Error($"{place} takes a text literal as written, and this one has backticks around a value; write it as `r\"...\"` or `p\"...\"` {this.whereText(this.token.line)}");
	}

	// A text literal of the given characters, spelled the way C reads it.
	private static TextLiteral makeTextLiteral(string characters, bool hasEscapes, int line)
	{
		var spelling = new System.Text.StringBuilder();
		spelling.Append(Lexer.TextMark);
		for (int i = 0; i < characters.Length; ++i)
		{
			var character = characters[i];
			if (character != Lexer.EscapeMark)
			{
				spelling.Append(character);
				continue;
			}

			if (!hasEscapes)
			{
				// A raw literal: the mark is a character of the text.
				spelling.Append(Lexer.EscapeMark).Append(Lexer.EscapeMark);
				continue;
			}

			// An escape goes to C as it is, except the format mark, which C does not know.
			++i;
			if (i >= characters.Length) break;
			if (characters[i] != Lexer.FormatMark) spelling.Append(Lexer.EscapeMark);
			spelling.Append(characters[i]);
		}
		spelling.Append(Lexer.TextMark);

		var text = spelling.ToString();
		var token = new Token(new Source(text)) { kind = Token.Kind.TextLiteral, index = 0, last = text.Length, line = line };
		return new TextLiteral(token);
	}
	#endregion
}

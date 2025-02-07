namespace Ez.Compiler;

public struct Token
{
	public enum Kind
	{
		Invalid,

		// Literals
		NoneLiteral,
		TrueLiteral,
		FalseLiteral,

		IntegerLiteral,
		NumberLiteral,

		CharLiteral,
		TextLiteral,

		// Keywords
		MeKeyword,

		DefKeyword,
		VarKeyword,
		TheKeyword,
		TypeKeyword,
		EnumKeyword,
		FuncKeyword,

		InKeyword,
		OutKeyword,

		AsKeyword,
		IsKeyword,
		IfKeyword,
		ElseKeyword,
		ForKeyword,
		AndKeyword,
		OrKeyword,

		ReturnKeyword,
		YieldKeyword,

		// Identifiers
		LowerCaseWord,
		UpperCaseWord,

		// Operators
		DotOperator,
		CommaOpeartor,

		ColonOperator,
		EqualOperator,
		NotEqualOperator,

		GreaterThanOperator,
		GreaterThanOrEqualsOperator,
		LessThanOperator,
		LessThanOrEqualsOperator,

		PlusOperator,
		MinusOperator,
		MultiplyOperator,
		DivideOperator,

		PlusEqualsOperator,
		MinusEqualsOperator,
		MultiplyEqualsOperator,
		DivideEqualsOperator,

		QuestionMark,
		ExclamationMark,

		// Scopes
		OpenBrace, CloseBrace,
		OpenBracket, CloseBracket,
		OpenParameter, CloseParameter,
	}

	public Source source { get; private set; }

	public Kind kind;
	public int index;
	public int last;
	public int line;

	public int length { get => last - index; }

	// ---

	public Token(Source source)
	{
		this.source = source;
	}

	// ---

	public static readonly Kind[] AllWords = { 
		// Keywords
		Kind.MeKeyword,

		Kind.DefKeyword,
		Kind.VarKeyword,
		Kind.TheKeyword,
		Kind.TypeKeyword,
		Kind.EnumKeyword,
		Kind.FuncKeyword,
		//Kind.procKeyword,

		Kind.InKeyword,
		Kind.OutKeyword,

		Kind.AsKeyword,
		Kind.IsKeyword,
		Kind.IfKeyword,
		Kind.ElseKeyword,
		Kind.ForKeyword,
		Kind.AndKeyword,
		Kind.OrKeyword,

		// Identifiers
		Kind.LowerCaseWord,
		Kind.UpperCaseWord,
	};

	public static readonly Kind[] ActionKeywords = {
		Kind.AsKeyword,
		Kind.IsKeyword,
		Kind.IfKeyword,
		Kind.ElseKeyword,
		Kind.ForKeyword,
		Kind.AndKeyword,
		Kind.OrKeyword,
	};

	public static readonly Kind[] IdentifierWords = {
		Kind.LowerCaseWord,
		Kind.UpperCaseWord,
	};

	// ---

	public static readonly Kind[] TypeMarks = {
		Kind.MultiplyOperator,
		Kind.QuestionMark,
		Kind.ExclamationMark,
	};

	// ---

	public static readonly Kind[] ConditionOperators = {
		Kind.EqualOperator,
		Kind.NotEqualOperator,

		Kind.GreaterThanOperator,
		Kind.GreaterThanOrEqualsOperator,
		Kind.LessThanOperator,
		Kind.LessThanOrEqualsOperator,
	};

	public static readonly Kind[] ActionOperators = {
		Kind.EqualOperator,

		Kind.PlusOperator,
		Kind.MinusOperator,
		Kind.MultiplyOperator,
		Kind.DivideOperator,

		Kind.PlusEqualsOperator,
		Kind.MinusEqualsOperator,
		Kind.MultiplyEqualsOperator,
		Kind.DivideEqualsOperator,
	};

	// ---

	public static readonly Kind[] ScopeOperators = {
		Kind.OpenBrace,
		Kind.CloseBrace,

		Kind.OpenBracket,
		Kind.CloseBracket,

		Kind.OpenParameter,
		Kind.CloseParameter,
	};

	// ---

	public bool isKindOf(Kind[] kindSet)
	{
		foreach (var k in kindSet)
		{
			if (k == this.kind)
			{
				return true;
			}
		}
		return false;
	}

	public bool isText(string word)
	{
		if (this.length != word.Length) { return false; }

		var tokenSpan = this.source.text.AsSpan(this.index, this.length);
		for (int i = 0; i < tokenSpan.Length; ++i)
		{
			if (tokenSpan[i] != word[i]) { return false; }
		}

		return true;
	}

	public bool isToken(Token token)
	{
		//if (this.source != token.source) { return false; }
		//if (this.index != token.index) { return false; }
		//if (this.last != token.last) { return false; }
		if (this.length != token.length) { return false; }

		var thisSpan = this.source.text.AsSpan(this.index, this.length);
		var tokenSpan = token.source.text.AsSpan(token.index, token.length);
		for (int i = 0; i < tokenSpan.Length; ++i)
		{
			if (thisSpan[i] != tokenSpan[i]) { return false; }
		}

		return true;
	}

	public string toText()
	{
		return this.source.text.Substring(this.index, this.length);
	}

	public void write()
	{
		var tokenSpan = this.source.text.AsSpan(this.index, this.length);
		foreach (var c in tokenSpan)
		{
			Console.Write(c);
		}
	}
}

// --- --- --- --- --- --- --- --- --- --- --- --- --- --- --- --- --- --- --- --- --- --- --- --- --- --- --- --- --- --- --- --- --- --- --- //

public struct Parser
{
	public SourceFile source; // !
	public Token token;
	public int index;
	public int line;

	public bool isDone { get; private set; }

	// ---

	public Parser(SourceFile source)
	{
		this.source = source;
		this.token = new Token(source);
		this.line = 1;
	}

	// ---

	public static readonly char[] NewLineChars = { '\n', '\r' };
	public static readonly char[] WhiteSpaceChars = { ' ', '\t' };
	public static readonly char[] OperatorChars = { '.', ',', ':', '=', '+', '-', '*', '/', '?', '!' };
	public static readonly char[] ScopeChars = { '{', '}', '[', ']', '(', ')' };
	public static readonly char[] TextLiteralChars = { '\'', '\"' };
	public static readonly char[] NumberStartChars = { '0', '1', '2', '3', '4', '5', '6', '7', '8', '9' };
	public static readonly char[] NumberChars = { '0', '1', '2', '3', '4', '5', '6', '7', '8', '9', '_', '.' };
	public static readonly char[] LowerCaseWordChars = { 'a', 'b', 'c', 'd', 'e', 'f', 'g', 'h', 'i', 'j', 'k', 'l', 'm', 'n', 'o', 'p', 'q', 'r', 's', 't', 'u', 'v', 'w', 'x', 'y', 'z' };
	public static readonly char[] UpperCaseWordChars = { 'A', 'B', 'C', 'D', 'E', 'F', 'G', 'H', 'I', 'J', 'K', 'L', 'M', 'N', 'O', 'P', 'Q', 'R', 'S', 'T', 'U', 'V', 'W', 'X', 'Y', 'Z' };
	public static readonly char[] WordChars = {
		'a', 'b', 'c', 'd', 'e', 'f', 'g', 'h', 'i', 'j', 'k', 'l', 'm', 'n', 'o', 'p', 'q', 'r', 's', 't', 'u', 'v', 'w', 'x', 'y', 'z',
		'A', 'B', 'C', 'D', 'E', 'F', 'G', 'H', 'I', 'J', 'K', 'L', 'M', 'N', 'O', 'P', 'Q', 'R', 'S', 'T', 'U', 'V', 'W', 'X', 'Y', 'Z',
		'0', '1', '2', '3', '4', '5', '6', '7', '8', '9', '_'
	};

	private static bool inCharacterSet(char character, char[] characterSet)
	{
		foreach (var c in characterSet)
		{
			if (c == character)
			{
				return true;
			}
		}
		return false;
	}

	// ---

	public void readNextToken()
	{
		if (string.IsNullOrWhiteSpace(source.text))
		{
			//Console.WriteLine("INFO: Empty source file.");
			this.token.kind = Token.Kind.Invalid;
			this.isDone = true;
			return;
		}

		do
		{
			if (this.isDone || this.index >= source.text.Length)
			{
				this.token.kind = Token.Kind.Invalid;
				this.isDone = true;
				return;
			}

			var currentChar = source.text[this.index];
			if (currentChar == '#') this.skipComment();
			else if (inCharacterSet(currentChar, NewLineChars)) this.readNewLine(currentChar);
			else if (inCharacterSet(currentChar, WhiteSpaceChars)) this.readWhitespace();
			else if (inCharacterSet(currentChar, NumberStartChars)) this.readNumberLiteral();
			else if (inCharacterSet(currentChar, TextLiteralChars)) this.readTextLiteral(currentChar);
			else if (inCharacterSet(currentChar, OperatorChars)) this.readOperator(currentChar);
			else if (inCharacterSet(currentChar, LowerCaseWordChars)) this.readLowerCaseWord();
			else if (inCharacterSet(currentChar, UpperCaseWordChars)) this.readUpperCaseWord();
			else if (inCharacterSet(currentChar, ScopeChars)) this.readScope(currentChar);
			else this.readUnknownCharacter();

		} while (this.token.kind == Token.Kind.Invalid);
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
		while (inCharacterSet(currentChar, characterSet))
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
		while (!inCharacterSet(currentChar, characterSet))
		{
			if (!this.incrementIndex()) { return; }
			currentChar = this.source.text[this.index];
		}
	}

	private void readWhile(char[] characterSet)
	{
		this.token.index = this.index;

		var currentChar = this.source.text[this.index];
		while (inCharacterSet(currentChar, characterSet))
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
		this.token.index = this.index;

		var currentChar = this.source.text[this.index];
		while (!inCharacterSet(currentChar, characterSet))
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
		this.token.index = this.index;
		this.token.last = this.index + 1;

		this.incrementIndex();
	}

	// ---

	private void skipComment()
	{
		this.skipUntil(NewLineChars);
		this.token.kind = Token.Kind.Invalid;
	}

	private void readNewLine(char currentChar)
	{
		this.token.kind = Token.Kind.Invalid;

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
		this.token.kind = Token.Kind.Invalid;
		this.skipWhile(WhiteSpaceChars);
	}

	private void readOperator(char currentChar)
	{
		switch (currentChar)
		{
			case '.': this.token.kind = Token.Kind.DotOperator; break;
			case ',': this.token.kind = Token.Kind.ColonOperator; break;

			case ':': this.token.kind = Token.Kind.ColonOperator; break;
			case '=': this.token.kind = Token.Kind.EqualOperator; break;

			case '+': this.token.kind = Token.Kind.PlusOperator; break;
			case '-': this.token.kind = Token.Kind.MinusOperator; break;
			case '*': this.token.kind = Token.Kind.MultiplyOperator; break;
			case '/': this.token.kind = Token.Kind.DivideOperator; break;

			case '?': this.token.kind = Token.Kind.QuestionMark; break;
			case '!': this.token.kind = Token.Kind.ExclamationMark; break;

			default: this.token.kind = Token.Kind.Invalid; break;
		}

		this.readSingle();
	}

	private void readScope(char currentChar)
	{
		switch (currentChar)
		{
			case '{': this.token.kind = Token.Kind.OpenBrace; break;
			case '}': this.token.kind = Token.Kind.CloseBrace; break;

			case '[': this.token.kind = Token.Kind.OpenBracket; break;
			case ']': this.token.kind = Token.Kind.CloseBracket; break;

			case '(': this.token.kind = Token.Kind.OpenParameter; break;
			case ')': this.token.kind = Token.Kind.CloseParameter; break;

			default: this.token.kind = Token.Kind.Invalid; break;
		}

		this.readSingle();
	}

	private void readNumberLiteral()
	{
		this.readWhile(NumberChars);
		this.token.kind = Token.Kind.NumberLiteral; // TODO: Detect if number literal is Integer or Floating-Point.
	}

	private void readTextLiteral(char currentChar)
	{
		this.incrementIndex(); // Skip open quote.

		switch (currentChar)
		{
			case '\'':
				this.token.kind = Token.Kind.CharLiteral;
				this.readUntil('\'', true);
				break;

			case '\"':
				this.token.kind = Token.Kind.TextLiteral;
				this.readUntil('\"', true);
				break;
		}

		this.token.index--; // Decrement to include open quote (skipped above).
	}

	private void readLowerCaseWord()
	{
		this.readWhile(WordChars);

		//var word = this.source.getTokenSpan(this.token);

		if (this.token.isText("me")) { this.token.kind = Token.Kind.MeKeyword; }

		else if (this.token.isText("def")) { this.token.kind = Token.Kind.DefKeyword; }
		else if (this.token.isText("var")) { this.token.kind = Token.Kind.VarKeyword; }
		else if (this.token.isText("the")) { this.token.kind = Token.Kind.TheKeyword; }
		else if (this.token.isText("type")) { this.token.kind = Token.Kind.TypeKeyword; }
		else if (this.token.isText("enum")) { this.token.kind = Token.Kind.EnumKeyword; }
		else if (this.token.isText("func")) { this.token.kind = Token.Kind.FuncKeyword; }

		else if (this.token.isText("in")) { this.token.kind = Token.Kind.InKeyword; }
		else if (this.token.isText("out")) { this.token.kind = Token.Kind.OutKeyword; }

		else if (this.token.isText("as")) { this.token.kind = Token.Kind.AsKeyword; }
		else if (this.token.isText("is")) { this.token.kind = Token.Kind.IsKeyword; }
		else if (this.token.isText("if")) { this.token.kind = Token.Kind.IfKeyword; }
		else if (this.token.isText("else")) { this.token.kind = Token.Kind.ElseKeyword; }
		else if (this.token.isText("for")) { this.token.kind = Token.Kind.ForKeyword; }
		else if (this.token.isText("and")) { this.token.kind = Token.Kind.AndKeyword; }
		else if (this.token.isText("or")) { this.token.kind = Token.Kind.OrKeyword; }

		else if (this.token.isText("return")) { this.token.kind = Token.Kind.ReturnKeyword; }
		else if (this.token.isText("yield")) { this.token.kind = Token.Kind.YieldKeyword; }

		// TODO: Choose a `null` keyword.
		else if (this.token.isText("nil")) { this.token.kind = Token.Kind.NoneLiteral; }
		else if (this.token.isText("none")) { this.token.kind = Token.Kind.NoneLiteral; }
		else if (this.token.isText("null")) { this.token.kind = Token.Kind.NoneLiteral; }

		// TODO: Should we support both of these options? What about `on`/`off`?
		else if (this.token.isText("yes")) { this.token.kind = Token.Kind.TrueLiteral; }
		else if (this.token.isText("true")) { this.token.kind = Token.Kind.TrueLiteral; }

		else if (this.token.isText("no")) { this.token.kind = Token.Kind.FalseLiteral; }
		else if (this.token.isText("false")) { this.token.kind = Token.Kind.FalseLiteral; }

		else { this.token.kind = Token.Kind.LowerCaseWord; }
	}

	private void readUpperCaseWord()
	{
		this.readWhile(WordChars);
		this.token.kind = Token.Kind.UpperCaseWord;
	}

	private void readUnknownCharacter()
	{
		Console.WriteLine($"ERROR - Unknown character on line {this.line}: `{this.source.text[this.index]}`");
		this.token.kind = Token.Kind.Invalid;
		this.incrementIndex();
	}
}
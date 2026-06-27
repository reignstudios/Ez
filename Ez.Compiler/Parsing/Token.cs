namespace Ez;

using System;

public struct Token
{
	public enum Kind
	{
		None,

		// Literals
		NoneLiteral,
		TrueLiteral,
		FalseLiteral,

		IntLiteral,
		IntegerLiteral,

		NumLiteral,
		NumberLiteral,

		CharLiteral,
		TextLiteral,

		// Keywords
		MeKeyword,

		UseKeyword,
		DefKeyword,
		VarKeyword,
		//ValKeyword,

		ModuleKeyword,
		StructKeyword,
		AspectKeyword,
		ObjectKeyword,
		EntityKeyword,
		TraitKeyword,
		UnionKeyword,
		EnumKeyword,
		
		InitKeyword,
		FuncKeyword,
		//ProcKeyword,
		IterKeyword,
		//MetaKeyword,

		//AsKeyword,
		//OfKeyword,

		InKeyword,
		OutKeyword,

		IsKeyword,
		IfKeyword,
		ElseKeyword,
		ForKeyword,
		AndKeyword,
		OrKeyword,

		BreakKeyword,
		ReturnKeyword,
		YieldKeyword,

		CopyKeyword,
		TakeKeyword,
		SwapKeyword,

		// Identifiers
		LowerCaseWord,
		UpperCaseWord,

		// Operators
		DotOperator,
		CommaOperator,

		ColonOperator,
		EqualOperator,

		BitOrOperator,
		BitAndOperator,

		IsEqualOperator,
		NotEqualOperator,

		LessThanOperator,
		LessThanOrEqualOperator,
		GreaterThanOperator,
		GreaterThanOrEqualOperator,

		PlusOperator,
		MinusOperator,
		MultiplyOperator,
		DivideOperator,

		PlusEqualOperator,
		MinusEqualOperator,
		MultiplyEqualOperator,
		DivideEqualOperator,

		QuestionMark,
		ExclamationMark,

		AttributeOperator,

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

	public Token(Source source, Kind kind)
	{
		this.source = source;
		this.kind = kind;
	}

	// ---

	public bool isKindOf(Kind[] kindSet)
	{
		foreach (var k in kindSet)
		{
			if (k == this.kind) return true;
		}
		return false;
	}

	public bool isToken(Token token)
	{
		if (this.kind != token.kind) return false;
		if (this.index != token.index) return false;
		if (this.last != token.last) return false;
		//if (this.source != token.source) return false; // NOTE: Don't check this because "hidden tokens" use their own Sources.
		return this.isText(token);
	}

	public bool isText(Token token)
	{
		if (this.length != token.length) return false;

		var thisSpan = this.source.text.AsSpan(this.index, this.length);
		var tokenSpan = token.source.text.AsSpan(token.index, token.length);
		for (int i = 0; i < tokenSpan.Length; ++i)
		{
			if (thisSpan[i] != tokenSpan[i]) return false;
		}

		return true;
	}

	public bool isText(string word)
	{
		if (this.length != word.Length) return false;

		var tokenSpan = this.source.text.AsSpan(this.index, this.length);
		for (int i = 0; i < tokenSpan.Length; ++i)
		{
			if (tokenSpan[i] != word[i]) return false;
		}

		return true;
	}

	public string toText()
	{
		return this.source.text.Substring(this.index, this.length);
	}

	public string toError()
	{
		var sourceText = (source is SourceFile sourceFile) ? $" in '{sourceFile.name}'" : "";
		return $"`{toText()}` (line {line}{sourceText})";
	}

	// ---

	public void write()
	{
		var tokenSpan = this.source.text.AsSpan(this.index, this.length);
		foreach (var c in tokenSpan) Console.Write(c);
	}
}
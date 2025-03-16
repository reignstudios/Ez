namespace Ez;

using System;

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

		UseKeyword,
		DefKeyword,
		VarKeyword,
		ModuleKeyword,
		//TypeKeyword,
		StructKeyword,
		AspectKeyword,
		ObjectKeyword,
		TraitKeyword,
		EnumKeyword,
		FuncKeyword,

		AsKeyword,
		OfKeyword,

		InKeyword,
		OutKeyword,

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
		CommaOperator,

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

	// ---

	public static readonly Kind[] AllWords = { 
		// Keywords
		Kind.MeKeyword,

		Kind.DefKeyword,
		Kind.VarKeyword,
		Kind.ModuleKeyword,
		//Kind.TypeKeyword,
		Kind.StructKeyword,
		Kind.AspectKeyword,
		Kind.ObjectKeyword,
		Kind.TraitKeyword,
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
			if (k == this.kind) return true;
		}
		return false;
	}

	public bool isToken(Token token)
	{
		if (this.kind != token.kind) return false;
		if (this.index != token.index) return false;
		if (this.last != token.last) return false;
		if (this.source != token.source) return false;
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

	// ---

	public void write()
	{
		var tokenSpan = this.source.text.AsSpan(this.index, this.length);
		foreach (var c in tokenSpan) Console.Write(c);
	}
}
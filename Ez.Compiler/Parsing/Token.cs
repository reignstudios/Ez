namespace Ez;
using System;
using System.Xml.Linq;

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

		// Misc Keywords
		MeKeyword,

		// Type Keywords
		ModuleKeyword,
		RegionKeyword,

		StructKeyword,
		ObjectKeyword,
		EntityKeyword,
		AspectKeyword,

		PieceKeyword,
		TupleKeyword,
		TraitKeyword,
		UnionKeyword,
		EnumKeyword,

		// Def Keywords
		UseKeyword,
		DefKeyword,
		VarKeyword,
		OutKeyword,
		InKeyword,
		
		// Func Keywords
		InitKeyword,
		//FiniKeyword,
		FuncKeyword,
		ProcKeyword,
		IterKeyword,

		//AsKeyword,
		//OfKeyword,

		// Action Keywords
		IsKeyword,
		IfKeyword,
		ElseKeyword,
		AndKeyword,
		OrKeyword,

		MatchKeyword,

		ForKeyword,
		AllKeyword,

		BreakKeyword,
		ContinueKeyword,
		ReturnKeyword,
		YieldKeyword,

		CopyKeyword,
		TakeKeyword,
		SwapKeyword,
		FreeKeyword,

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
		ModuloOperator,

		PlusEqualOperator,
		MinusEqualOperator,
		MultiplyEqualOperator,
		DivideEqualOperator,
		ModuloEqualOperator,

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

	// ---

	// Literals
	private static readonly Source source_NoneLiteral = new Source(Lexer.noneLiteral);
	private static readonly Source source_TrueLiteral = new Source(Lexer.trueLiteral);
	private static readonly Source source_FalseLiteral = new Source(Lexer.falseLiteral);

	private static readonly Source source_ZeroLiteral = new Source("0");
	private static readonly Source source_OneLiteral = new Source("1");
	private static readonly Source source_TwoLiteral = new Source("2");

	// Type Keywords
	private static readonly Source source_MeKeyword = new Source(Lexer.meKeyword);

	private static readonly Source source_ModuleKeyword = new Source(Lexer.moduleKeyword);
	private static readonly Source source_RegionKeyword = new Source(Lexer.regionKeyword);

	private static readonly Source source_StructKeyword = new Source(Lexer.structKeyword);
	private static readonly Source source_ObjectKeyword = new Source(Lexer.objectKeyword);
	private static readonly Source source_EntityKeyword = new Source(Lexer.entityKeyword);
	private static readonly Source source_AspectKeyword = new Source(Lexer.aspectKeyword);

	private static readonly Source source_PieceKeyword = new Source(Lexer.pieceKeyword);
	private static readonly Source source_TupleKeyword = new Source(Lexer.tupleKeyword);
	private static readonly Source source_TraitKeyword = new Source(Lexer.traitKeyword);
	
	private static readonly Source source_UnionKeyword = new Source(Lexer.unionKeyword);
	private static readonly Source source_EnumKeyword = new Source(Lexer.enumKeyword);

	// Def Keywords
	private static readonly Source source_UseKeyword = new Source(Lexer.useKeyword);
	private static readonly Source source_DefKeyword = new Source(Lexer.defKeyword);
	private static readonly Source source_VarKeyword = new Source(Lexer.varKeyword);
	private static readonly Source source_OutKeyword = new Source(Lexer.outKeyword);
	private static readonly Source source_InKeyword = new Source(Lexer.inKeyword);

	// Func Keywords
	private static readonly Source source_FuncKeyword = new Source(Lexer.funcKeyword);
	private static readonly Source source_ProcKeyword = new Source(Lexer.procKeyword);
	private static readonly Source source_InitKeyword = new Source(Lexer.initKeyword);
	private static readonly Source source_FiniKeyword = new Source(Lexer.finiKeyword);
	private static readonly Source source_IterKeyword = new Source(Lexer.iterKeyword);

	// Action Keywords
	private static readonly Source source_IsKeyword = new Source(Lexer.isKeyword);
	private static readonly Source source_IfKeyword = new Source(Lexer.ifKeyword);
	private static readonly Source source_ElseKeyword = new Source(Lexer.elseKeyword);
	private static readonly Source source_AndKeyword = new Source(Lexer.andKeyword);
	private static readonly Source source_OrKeyword = new Source(Lexer.orKeyword);

	private static readonly Source source_MatchKeyword = new Source(Lexer.matchKeyword);

	private static readonly Source source_ForKeyword = new Source(Lexer.forKeyword);
	private static readonly Source source_AllKeyword = new Source(Lexer.allKeyword);

	private static readonly Source source_BreakKeyword = new Source(Lexer.breakKeyword);
	private static readonly Source source_ContinueKeyword = new Source(Lexer.continueKeyword);
	private static readonly Source source_ReturnKeyword = new Source(Lexer.returnKeyword);
	private static readonly Source source_YieldKeyword = new Source(Lexer.yieldKeyword);

	private static readonly Source source_CopyKeyword = new Source(Lexer.copyKeyword);
	private static readonly Source source_TakeKeyword = new Source(Lexer.takeKeyword);
	private static readonly Source source_SwapKeyword = new Source(Lexer.swapKeyword);
	private static readonly Source source_FreeKeyword = new Source(Lexer.freeKeyword);

	// Operators
	private static readonly Source source_DotOperator = new Source(Lexer.DotOperator.ToString());
	private static readonly Source source_CommaOperator = new Source(Lexer.CommaOperator.ToString());

	private static readonly Source source_ColonOperator = new Source(Lexer.ColonOperator.ToString());
	private static readonly Source source_EqualOperator = new Source(Lexer.EqualOperator.ToString());
	
	private static readonly Source source_BitOrOperator = new Source(Lexer.BitOrOperator.ToString());
	private static readonly Source source_BitAndOperator = new Source(Lexer.BitAndOperator.ToString());
	
	private static readonly Source source_IsEqualOperator = new Source(Lexer.IsEqualOperator);
	private static readonly Source source_NotEqualOperator = new Source(Lexer.NotEqualOperator);
	private static readonly Source source_LessThanOperator = new Source(Lexer.LessThanOperator.ToString());
	private static readonly Source source_LessThanOrEqualOperator = new Source(Lexer.LessThanOrEqualOperator);
	private static readonly Source source_GreaterThanOperator = new Source(Lexer.GreaterThanOperator.ToString());
	private static readonly Source source_GreaterThanOrEqualOperator = new Source(Lexer.GreaterThanOrEqualOperator);
	
	private static readonly Source source_PlusOperator = new Source(Lexer.PlusOperator.ToString());
	private static readonly Source source_MinusOperator = new Source(Lexer.MinusOperator.ToString());
	private static readonly Source source_MultiplyOperator = new Source(Lexer.MultiplyOperator.ToString());
	private static readonly Source source_DivideOperator = new Source(Lexer.DivideOperator.ToString());
	private static readonly Source source_ModuloOperator = new Source(Lexer.ModuloOperator.ToString());
	
	private static readonly Source source_PlusEqualOperator = new Source(Lexer.PlusEqualOperator);
	private static readonly Source source_MinusEqualOperator = new Source(Lexer.MinusEqualOperator);
	private static readonly Source source_MultiplyEqualOperator = new Source(Lexer.MultiplyEqualOperator);
	private static readonly Source source_DivideEqualOperator = new Source(Lexer.DivideEqualOperator);
	private static readonly Source source_ModuloEqualOperator = new Source(Lexer.ModuloEqualOperator);
	
	private static readonly Source source_QuestionMark = new Source(Lexer.QuestionMark.ToString());
	private static readonly Source source_ExclamationMark = new Source(Lexer.ExclamationMark.ToString());

	// Scopes
	private static readonly Source source_OpenBrace = new Source(Lexer.OpenBrace.ToString());
	private static readonly Source source_CloseBrace = new Source(Lexer.CloseBrace.ToString());
	private static readonly Source source_OpenBracket = new Source(Lexer.OpenBracket.ToString());
	private static readonly Source source_CloseBracket = new Source(Lexer.CloseBracket.ToString());
	private static readonly Source source_OpenParameter = new Source(Lexer.OpenParameter.ToString());
	private static readonly Source source_CloseParameter = new Source(Lexer.CloseParameter.ToString());

	// Ez Library
	private static readonly Source source_Ez = new Source("Ez");

	private static readonly Source source_Ez_Pointer = new Source("Pointer");

	private static readonly Source source_Ez_Bool = new Source("Bool");
	private static readonly Source source_Ez_Count = new Source("Count");
	private static readonly Source source_Ez_Unit = new Source("Unit");
	private static readonly Source source_Ez_Byte = new Source("Byte");
	private static readonly Source source_Ez_Int = new Source("Int");
	private static readonly Source source_Ez_Integer = new Source("Integer");

	private static readonly Source source_Ez_Num = new Source("Num");
	private static readonly Source source_Ez_Number = new Source("Number");

	private static readonly Source source_Ez_Char = new Source("Char");
	private static readonly Source source_Ez_Text = new Source("Text");

	private static readonly Source source_Ez_IO = new Source("IO");
	private static readonly Source source_Ez_IO_write = new Source("write");
	private static readonly Source source_Ez_IO_print = new Source("print");

	// C Library
	private static readonly Source source_C = new Source("C");
	private static readonly Source source_C_sizeof = new Source("sizeof");

	private static readonly Source source_C_void = new Source("void");
	private static readonly Source source_C_char = new Source("char");
	private static readonly Source source_C_int = new Source("int");
	private static readonly Source source_C_long = new Source("long");
	private static readonly Source source_C_float = new Source("float");
	private static readonly Source source_C_double = new Source("double");

	private static readonly Source source_C_Lib = new Source("Lib");
	private static readonly Source source_C_Lib_malloc = new Source("malloc");
	private static readonly Source source_C_Lib_realloc = new Source("realloc");
	private static readonly Source source_C_Lib_free = new Source("free");

	private static readonly Source source_C_Lib_size_t = new Source("size_t");

	// Literals
	public static Token NoneLiteral(int line) => new Token(source_NoneLiteral) { kind = Kind.NoneLiteral, last = source_NoneLiteral.text.Length, line = line };
	public static Token TrueLiteral(int line) => new Token(source_TrueLiteral) { kind = Kind.TrueLiteral, last = source_TrueLiteral.text.Length, line = line };
	public static Token FalseLiteral(int line) => new Token(source_FalseLiteral) { kind = Kind.FalseLiteral, last = source_FalseLiteral.text.Length, line = line };

	public static Token ZeroLiteral(int line) => new Token(source_ZeroLiteral) { kind = Kind.IntLiteral, last = source_ZeroLiteral.text.Length, line = line };
	public static Token OneLiteral(int line) => new Token(source_OneLiteral) { kind = Kind.IntLiteral, last = source_OneLiteral.text.Length, line = line };
	public static Token TwoLiteral(int line) => new Token(source_TwoLiteral) { kind = Kind.IntLiteral, last = source_TwoLiteral.text.Length, line = line };

	// Type Keywords
	public static Token MeKeyword(int line) => new Token(source_MeKeyword) { kind = Kind.MeKeyword, last = source_MeKeyword.text.Length, line = line };

	public static Token ModuleKeyword(int line) => new Token(source_ModuleKeyword) { kind = Kind.ModuleKeyword, last = source_ModuleKeyword.text.Length, line = line };
	public static Token RegionKeyword(int line) => new Token(source_RegionKeyword) { kind = Kind.RegionKeyword, last = source_RegionKeyword.text.Length, line = line };
	public static Token StructKeyword(int line) => new Token(source_StructKeyword) { kind = Kind.StructKeyword, last = source_StructKeyword.text.Length, line = line };
	public static Token ObjectKeyword(int line) => new Token(source_ObjectKeyword) { kind = Kind.ObjectKeyword, last = source_ObjectKeyword.text.Length, line = line };
	public static Token EntityKeyword(int line) => new Token(source_EntityKeyword) { kind = Kind.EntityKeyword, last = source_EntityKeyword.text.Length, line = line };
	public static Token AspectKeyword(int line) => new Token(source_AspectKeyword) { kind = Kind.AspectKeyword, last = source_AspectKeyword.text.Length, line = line };

	public static Token PieceKeyword(int line) => new Token(source_PieceKeyword) { kind = Kind.PieceKeyword, last = source_PieceKeyword.text.Length, line = line };
	public static Token TupleKeyword(int line) => new Token(source_TupleKeyword) { kind = Kind.TupleKeyword, last = source_TupleKeyword.text.Length, line = line };
	public static Token TraitKeyword(int line) => new Token(source_TraitKeyword) { kind = Kind.TraitKeyword, last = source_TraitKeyword.text.Length, line = line };

	public static Token UnionKeyword(int line) => new Token(source_UnionKeyword) { kind = Kind.UnionKeyword, last = source_UnionKeyword.text.Length, line = line };
	public static Token EnumKeyword(int line) => new Token(source_EnumKeyword) { kind = Kind.EnumKeyword, last = source_EnumKeyword.text.Length, line = line };

	// Def Keywords
	public static Token UseKeyword(int line) => new Token(source_UseKeyword) { kind = Kind.UseKeyword, last = source_UseKeyword.text.Length, line = line };
	public static Token DefKeyword(int line) => new Token(source_DefKeyword) { kind = Kind.DefKeyword, last = source_DefKeyword.text.Length, line = line };
	public static Token VarKeyword(int line) => new Token(source_VarKeyword) { kind = Kind.VarKeyword, last = source_VarKeyword.text.Length, line = line };
	public static Token OutKeyword(int line) => new Token(source_OutKeyword) { kind = Kind.OutKeyword, last = source_OutKeyword.text.Length, line = line };
	public static Token InKeyword(int line) => new Token(source_InKeyword) { kind = Kind.InKeyword, last = source_InKeyword.text.Length, line = line };

	// Func Keywords
	public static Token InitKeyword(int line) => new Token(source_InitKeyword) { kind = Kind.InitKeyword, last = source_InitKeyword.text.Length, line = line };
	//public static Token FiniKeyword(int line) => new Token(finiSource) { kind = Kind.FiniKeyword, last = source_FiniKeyword.text.Length, line = line };
	public static Token FuncKeyword(int line) => new Token(source_FuncKeyword) { kind = Kind.FuncKeyword, last = source_FuncKeyword.text.Length, line = line };
	public static Token ProcKeyword(int line) => new Token(source_ProcKeyword) { kind = Kind.ProcKeyword, last = source_ProcKeyword.text.Length, line = line };
	public static Token IterKeyword(int line) => new Token(source_IterKeyword) { kind = Kind.IterKeyword, last = source_IterKeyword.text.Length, line = line };

	// Action Keywords
	public static Token IsKeyword(int line) => new Token(source_IsKeyword) { kind = Kind.IsKeyword, last = source_IsKeyword.text.Length, line = line };
	public static Token IfKeyword(int line) => new Token(source_IfKeyword) { kind = Kind.IfKeyword, last = source_IfKeyword.text.Length, line = line };
	public static Token ElseKeyword(int line) => new Token(source_ElseKeyword) { kind = Kind.ElseKeyword, last = source_ElseKeyword.text.Length, line = line };
	public static Token AndKeyword(int line) => new Token(source_AndKeyword) { kind = Kind.AndKeyword, last = source_AndKeyword.text.Length, line = line };
	public static Token OrKeyword(int line) => new Token(source_OrKeyword) { kind = Kind.OrKeyword, last = source_OrKeyword.text.Length, line = line };

	public static Token MatchKeyword(int line) => new Token(source_MatchKeyword) { kind = Kind.MatchKeyword, last = source_MatchKeyword.text.Length, line = line };

	public static Token ForKeyword(int line) => new Token(source_ForKeyword) { kind = Kind.ForKeyword, last = source_ForKeyword.text.Length, line = line };
	public static Token AllKeyword(int line) => new Token(source_AllKeyword) { kind = Kind.AllKeyword, last = source_AllKeyword.text.Length, line = line };

	public static Token BreakKeyword(int line) => new Token(source_BreakKeyword) { kind = Kind.BreakKeyword, last = source_BreakKeyword.text.Length, line = line };
	public static Token ContinueKeyword(int line) => new Token(source_ContinueKeyword) { kind = Kind.ContinueKeyword, last = source_ContinueKeyword.text.Length, line = line };
	public static Token ReturnKeyword(int line) => new Token(source_ReturnKeyword) { kind = Kind.ReturnKeyword, last = source_ReturnKeyword.text.Length, line = line };
	public static Token YieldKeyword(int line) => new Token(source_YieldKeyword) { kind = Kind.YieldKeyword, last = source_YieldKeyword.text.Length, line = line };

	public static Token CopyKeyword(int line) => new Token(source_CopyKeyword) { kind = Kind.CopyKeyword, last = source_CopyKeyword.text.Length, line = line };
	public static Token TakeKeyword(int line) => new Token(source_TakeKeyword) { kind = Kind.TakeKeyword, last = source_TakeKeyword.text.Length, line = line };
	public static Token SwapKeyword(int line) => new Token(source_SwapKeyword) { kind = Kind.SwapKeyword, last = source_SwapKeyword.text.Length, line = line };
	public static Token FreeKeyword(int line) => new Token(source_FreeKeyword) { kind = Kind.FreeKeyword, last = source_FreeKeyword.text.Length, line = line };

	// Operators
	public static Token DotOperator(int line) => new Token(source_DotOperator) { kind = Kind.DotOperator, last = source_DotOperator.text.Length, line = line };
	public static Token CommaOperator(int line) => new Token(source_CommaOperator) { kind = Kind.CommaOperator, last = source_CommaOperator.text.Length, line = line };

	public static Token ColonOperator(int line) => new Token(source_ColonOperator) { kind = Kind.ColonOperator, last = source_ColonOperator.text.Length, line = line };
	public static Token EqualOperator(int line) => new Token(source_EqualOperator) { kind = Kind.EqualOperator, last = source_EqualOperator.text.Length, line = line };
	
	public static Token BitOrOperator(int line) => new Token(source_BitOrOperator) { kind = Kind.BitOrOperator, last = source_BitOrOperator.text.Length, line = line };
	public static Token BitAndOperator(int line) => new Token(source_BitAndOperator) { kind = Kind.BitAndOperator, last = source_BitAndOperator.text.Length, line = line };
	
	public static Token IsEqualOperator(int line) => new Token(source_IsEqualOperator) { kind = Kind.IsEqualOperator, last = source_IsEqualOperator.text.Length, line = line };
	public static Token NotEqualOperator(int line) => new Token(source_NotEqualOperator) { kind = Kind.NotEqualOperator, last = source_NotEqualOperator.text.Length, line = line };
	public static Token LessThanOperator(int line) => new Token(source_LessThanOperator) { kind = Kind.LessThanOperator, last = source_LessThanOperator.text.Length, line = line };
	public static Token LessThanOrEqualOperator(int line) => new Token(source_LessThanOrEqualOperator) { kind = Kind.LessThanOrEqualOperator, last = source_LessThanOrEqualOperator.text.Length, line = line };
	public static Token GreaterThanOperator(int line) => new Token(source_GreaterThanOperator) { kind = Kind.GreaterThanOperator, last = source_GreaterThanOperator.text.Length, line = line };
	public static Token GreaterThanOrEqualOperator(int line) => new Token(source_GreaterThanOrEqualOperator) { kind = Kind.GreaterThanOrEqualOperator, last = source_GreaterThanOrEqualOperator.text.Length, line = line };
	
	public static Token PlusOperator(int line) => new Token(source_PlusOperator) { kind = Kind.PlusOperator, last = source_PlusOperator.text.Length, line = line };
	public static Token MinusOperator(int line) => new Token(source_MinusOperator) { kind = Kind.MinusOperator, last = source_MinusOperator.text.Length, line = line };
	public static Token MultiplyOperator(int line) => new Token(source_MultiplyOperator) { kind = Kind.MultiplyOperator, last = source_MultiplyOperator.text.Length, line = line };
	public static Token DivideOperator(int line) => new Token(source_DivideOperator) { kind = Kind.DivideOperator, last = source_DivideOperator.text.Length, line = line };
	public static Token ModuloOperator(int line) => new Token(source_ModuloOperator) { kind = Kind.ModuloOperator, last = source_ModuloOperator.text.Length, line = line };
	
	public static Token PlusEqualOperator(int line) => new Token(source_PlusEqualOperator) { kind = Kind.PlusEqualOperator, last = source_PlusEqualOperator.text.Length, line = line };
	public static Token MinusEqualOperator(int line) => new Token(source_MinusEqualOperator) { kind = Kind.MinusEqualOperator, last = source_MinusEqualOperator.text.Length, line = line };
	public static Token MultiplyEqualOperator(int line) => new Token(source_MultiplyEqualOperator) { kind = Kind.MultiplyEqualOperator, last = source_MultiplyEqualOperator.text.Length, line = line };
	public static Token DivideEqualOperator(int line) => new Token(source_DivideEqualOperator) { kind = Kind.DivideEqualOperator, last = source_DivideEqualOperator.text.Length, line = line };
	public static Token ModuloEqualOperator(int line) => new Token(source_ModuloEqualOperator) { kind = Kind.ModuloEqualOperator, last = source_ModuloEqualOperator.text.Length, line = line };
	
	public static Token QuestionMark(int line) => new Token(source_QuestionMark) { kind = Kind.QuestionMark, last = source_QuestionMark.text.Length, line = line };
	public static Token ExclamationMark(int line) => new Token(source_ExclamationMark) { kind = Kind.ExclamationMark, last = source_ExclamationMark.text.Length, line = line };

	// Scopes
	public static Token OpenBrace(int line) => new Token(source_OpenBrace) { kind = Kind.OpenBrace, last = source_OpenBrace.text.Length, line = line };
	public static Token CloseBrace(int line) => new Token(source_CloseBrace) { kind = Kind.CloseBrace, last = source_CloseBrace.text.Length, line = line };
	public static Token OpenBracket(int line) => new Token(source_OpenBracket) { kind = Kind.OpenBracket, last = source_OpenBracket.text.Length, line = line };
	public static Token CloseBracket(int line) => new Token(source_CloseBracket) { kind = Kind.CloseBracket, last = source_CloseBracket.text.Length, line = line };
	public static Token OpenParameter(int line) => new Token(source_OpenParameter) { kind = Kind.OpenParameter, last = source_OpenParameter.text.Length, line = line };
	public static Token CloseParameter(int line) => new Token(source_CloseParameter) {kind = Kind.CloseParameter, last = source_CloseParameter.text.Length, line = line };

	// Ez Library
	public static Token Ez(int line) => new Token(source_Ez) { kind = Kind.UpperCaseWord, last = source_Ez.text.Length, line = line };

	public static Token Ez_Pointer(int line) => new Token(source_Ez_Pointer) { kind = Kind.UpperCaseWord, last = source_Ez_Pointer.text.Length, line = line };

	public static Token Ez_Bool(int line) => new Token(source_Ez_Bool) { kind = Kind.UpperCaseWord, last = source_Ez_Bool.text.Length, line = line };
	public static Token Ez_Count(int line) => new Token(source_Ez_Count) { kind = Kind.UpperCaseWord, last = source_Ez_Count.text.Length, line = line };
	public static Token Ez_Unit(int line) => new Token(source_Ez_Unit) { kind = Kind.UpperCaseWord, last = source_Ez_Unit.text.Length, line = line };
	public static Token Ez_Byte(int line) => new Token(source_Ez_Byte) { kind = Kind.UpperCaseWord, last = source_Ez_Byte.text.Length, line = line };
	public static Token Ez_Int(int line) => new Token(source_Ez_Int) { kind = Kind.UpperCaseWord, last = source_Ez_Int.text.Length, line = line };
	public static Token Ez_Integer(int line) => new Token(source_Ez_Integer) { kind = Kind.UpperCaseWord, last = source_Ez_Integer.text.Length, line = line };

	public static Token Ez_Num(int line) => new Token(source_Ez_Num) { kind = Kind.UpperCaseWord, last = source_Ez_Num.text.Length, line = line };
	public static Token Ez_Number(int line) => new Token(source_Ez_Number) { kind = Kind.UpperCaseWord, last = source_Ez_Number.text.Length, line = line };
	
	public static Token Ez_Char(int line) => new Token(source_Ez_Char) { kind = Kind.UpperCaseWord, last = source_Ez_Char.text.Length, line = line };
	public static Token Ez_Text(int line) => new Token(source_Ez_Text) { kind = Kind.UpperCaseWord, last = source_Ez_Text.text.Length, line = line };
	
	public static Token Ez_IO(int line) => new Token(source_Ez_IO) { kind = Kind.UpperCaseWord, last = source_Ez_IO.text.Length, line = line };
	public static Token Ez_IO_write(int line) => new Token(source_Ez_IO_write) { kind = Kind.LowerCaseWord, last = source_Ez_IO_write.text.Length, line = line };
	public static Token Ez_IO_print(int line) => new Token(source_Ez_IO_print) { kind = Kind.LowerCaseWord, last = source_Ez_IO_print.text.Length, line = line };

	// C Library
	public static Token C(int line) => new Token(source_C) { kind = Kind.UpperCaseWord, last = source_C.text.Length, line = line };
	public static Token C_sizeof(int line) => new Token(source_C_sizeof) { kind = Kind.LowerCaseWord, last = source_C_sizeof.text.Length, line = line };

	public static Token C_void(int line) => new Token(source_C_void) { kind = Kind.LowerCaseWord, last = source_C_void.text.Length, line = line };
	public static Token C_char(int line) => new Token(source_C_char) { kind = Kind.LowerCaseWord, last = source_C_char.text.Length, line = line };
	public static Token C_int(int line) => new Token(source_C_int) { kind = Kind.LowerCaseWord, last = source_C_int.text.Length, line = line };
	public static Token C_long(int line) => new Token(source_C_long) { kind = Kind.LowerCaseWord, last = source_C_long.text.Length, line = line };
	public static Token C_float(int line) => new Token(source_C_float) { kind = Kind.LowerCaseWord, last = source_C_float.text.Length, line = line };
	public static Token C_double(int line) => new Token(source_C_double) { kind = Kind.LowerCaseWord, last = source_C_double.text.Length, line = line };

	public static Token C_Lib(int line) => new Token(source_C_Lib) { kind = Kind.UpperCaseWord, last = source_C_Lib.text.Length, line = line };
	public static Token C_Lib_malloc(int line) => new Token(source_C_Lib_malloc) { kind = Kind.LowerCaseWord, last = source_C_Lib_malloc.text.Length, line = line };
	public static Token C_Lib_realloc(int line) => new Token(source_C_Lib_realloc) { kind = Kind.LowerCaseWord, last = source_C_Lib_realloc.text.Length, line = line };
	public static Token C_Lib_free(int line) => new Token(source_C_Lib_free) { kind = Kind.LowerCaseWord, last = source_C_Lib_free.text.Length, line = line };
	
	public static Token C_Lib_size_t(int line) => new Token(source_C_Lib_size_t) {kind = Kind.LowerCaseWord, last = source_C_Lib_size_t.text.Length, line = line };

	// Names
	public static Token Name(string name, int line)
	{
		var nameSource = new Source(name);
		return new Token(nameSource) { kind = Kind.LowerCaseWord, last = nameSource.text.Length, line = line };
	}

	public static Token TypeName(string name, int line)
	{
		var nameSource = new Source(name);
		return new Token(nameSource) { kind = Kind.UpperCaseWord, last = nameSource.text.Length, line = line };
	}

	public static Token IntLiteral(string lit, int line) { var litSource = new Source(lit); return new Token(litSource) { kind = Kind.IntLiteral, last = litSource.text.Length, line = line }; }
	public static Token IntegerLiteral(string lit, int line) { var litSource = new Source(lit); return new Token(litSource) { kind = Kind.IntegerLiteral, last = litSource.text.Length, line = line }; }

	public static Token NumLiteral(string lit, int line) { var litSource = new Source(lit); return new Token(litSource) { kind = Kind.NumLiteral, last = litSource.text.Length, line = line }; }
	public static Token NumberLiteral(string lit, int line) { var litSource = new Source(lit); return new Token(litSource) { kind = Kind.NumberLiteral, last = litSource.text.Length, line = line }; }

	public static Token TextLiteral(string lit, int line) { var litSource = new Source(lit); return new Token(litSource) { kind = Kind.TextLiteral, last = litSource.text.Length, line = line }; }
}
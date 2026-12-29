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

		Int8,
		UInt8,
		Int16,
		UInt16,
		Int32,
		UInt32,
		Int64,
		UInt64,
		Num32,
		Num64,

		CharLiteral,
		TextLiteral,
		RawTextLiteral, // `r"..."`: the characters between the quotes, taken as written.

		// A formatted text literal, "Hello `name`!", comes in pieces with an expression between each two.
		TextPiece, // Characters that end at a format mark: an expression follows.
		TextEnd, // Characters that end at the closing quote.
		TextMark, // The format mark that closes an expression.

		// Misc Keywords
		MeKeyword,

		// Type Keywords
		ModuleKeyword,
		RegionKeyword,

		EnumKeyword,
		UnionKeyword,
		StructKeyword,
		ObjectKeyword,
		MemoryKeyword,
		EntityKeyword,
		ErrorKeyword,
		AspectKeyword,
		PieceKeyword,
		TupleKeyword,
		TraitKeyword,

		// Def Keywords
		UsingKeyword,
		DefKeyword,
		VarKeyword,
		RefKeyword,
		OutKeyword,
		InKeyword,
		
		// Func Keywords
		InitKeyword,
		FiniKeyword,
		ImplKeyword,
		//FiniKeyword,
		FuncKeyword,
		IterKeyword,
		ConstKeyword,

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
		FatalKeyword,
		FailKeyword,
		FaultKeyword,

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
		VarArgsOperator,

		ColonOperator,
		CastOperator,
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

		ArrayPtr,
		ArraySet, // `[]=`, the name of an index setter.

		FailHandlerOperator,
		NilHandlerOperator,
		FaultHandlerOperator,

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

	// The token the last message named, on this thread: an error takes it as its place (`Compiler.Error.place`).
	[ThreadStatic] internal static Token? lastShown;

	public string toError()
	{
		lastShown = this;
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

	private const int noLine = -1; // Tokens with this line value are generated.
	internal bool isGenerated() => this.line == noLine;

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

	private static readonly Source source_ConstKeyword = new Source(Lexer.constKeyword);


	// Def Keywords
	private static readonly Source source_UsingKeyword = new Source(Lexer.usingKeyword);
	private static readonly Source source_DefKeyword = new Source(Lexer.defKeyword);
	private static readonly Source source_VarKeyword = new Source(Lexer.varKeyword);
	private static readonly Source source_RefKeyword = new Source(Lexer.refKeyword);
	private static readonly Source source_OutKeyword = new Source(Lexer.outKeyword);
	private static readonly Source source_InKeyword = new Source(Lexer.inKeyword);

	// Func Keywords
	private static readonly Source source_InitKeyword = new Source(Lexer.initKeyword);
	private static readonly Source source_FiniKeyword = new Source(Lexer.finiKeyword);
	private static readonly Source source_FuncKeyword = new Source(Lexer.funcKeyword);
	private static readonly Source source_IterKeyword = new Source(Lexer.iterKeyword);
	private static readonly Source source_ImplKeyword = new Source(Lexer.implKeyword);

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
	private static readonly Source source_CastOperator = new Source(Lexer.CastOperator);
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

	private static readonly Source source_ArrayPointer = new Source(Lexer.ArrayPointer.ToString());

	private static readonly Source source_QuestionMark = new Source(Lexer.QuestionMark.ToString());
	private static readonly Source source_ExclamationMark = new Source(Lexer.ExclamationMark.ToString());

	// Scopes
	private static readonly Source source_OpenBrace = new Source(Lexer.OpenBrace.ToString());
	private static readonly Source source_CloseBrace = new Source(Lexer.CloseBrace.ToString());
	private static readonly Source source_OpenBracket = new Source(Lexer.OpenBracket.ToString());
	private static readonly Source source_CloseBracket = new Source(Lexer.CloseBracket.ToString());
	private static readonly Source source_OpenParameter = new Source(Lexer.OpenParameter.ToString());
	private static readonly Source source_CloseParameter = new Source(Lexer.CloseParameter.ToString());

	// Ez Special
	internal static readonly Source source_memSize = new Source("memSize"); // Should be `byteCount`?
	internal static readonly Source source_memAlignment = new Source("memAlignment"); // Should be `byteAlign` or `memAlign`?

	// Ez Library
	internal static readonly Source source_Ez = new Source("Ez");

	internal static readonly Source source_Ez_RAM = new Source("RAM");
	internal static readonly Source source_Ez_RAM_alignof = new Source("alignof");
	internal static readonly Source source_Ez_RAM_freeFlex = new Source("freeFlex");
	internal static readonly Source source_Ez_RAM_allocFlex = new Source("allocFlex");
	internal static readonly Source source_Ez_RAM_reallocFlex = new Source("reallocFlex");
	internal static readonly Source source_Ez_RAM_allocFixed = new Source("allocFixed");

	//internal static readonly Source source_Ez_Math = new Source("Math");

	internal static readonly Source source_Ez_Bool = new Source("Bool");
	internal static readonly Source source_Ez_Unit = new Source("Unit");
	internal static readonly Source source_Ez_Count = new Source("Count");

	internal static readonly Source source_Ez_Byte = new Source("Byte");
	internal static readonly Source source_Ez_Index = new Source("Index");

	internal static readonly Source source_Ez_Int = new Source("Int");
	internal static readonly Source source_Ez_Int8 = new Source("Int8");
	internal static readonly Source source_Ez_Int16 = new Source("Int16");
	internal static readonly Source source_Ez_Int32 = new Source("Int32");
	internal static readonly Source source_Ez_Int64 = new Source("Int64");

	internal static readonly Source source_Ez_UInt = new Source("UInt");
	internal static readonly Source source_Ez_UInt8 = new Source("UInt8");
	internal static readonly Source source_Ez_UInt16 = new Source("UInt16");
	internal static readonly Source source_Ez_UInt32 = new Source("UInt32");
	internal static readonly Source source_Ez_UInt64 = new Source("UInt64");

	internal static readonly Source source_Ez_Num = new Source("Num");
	internal static readonly Source source_Ez_Num32 = new Source("Num32");
	internal static readonly Source source_Ez_Num64 = new Source("Num64");

	internal static readonly Source source_Ez_Integer = new Source("Integer");
	internal static readonly Source source_Ez_Number = new Source("Number");

	internal static readonly Source source_Ez_Char = new Source("Char");
	internal static readonly Source source_Ez_Text = new Source("Text");

	internal static readonly Source source_Ez_IO = new Source("IO");

	internal static readonly Source source_Ez_Memory = new Source("MemoryBase");
	internal static readonly Source source_Ez_Object = new Source("ObjectBase");
	internal static readonly Source source_Ez_Entity = new Source("EntityBase");
	internal static readonly Source source_Ez_Error = new Source("ErrorBase");
	internal static readonly Source source_Ez_ObjectTrait = new Source("Object");
	internal static readonly Source source_Ez_EntityTrait = new Source("Entity");
	internal static readonly Source source_Ez_EqualTrait = new Source("Equal");

	// C Library
	internal static readonly Source source_C = new Source("C");
	internal static readonly Source source_C_sizeof = new Source("sizeof");

	internal static readonly Source source_C_Void = new Source("Void");
	internal static readonly Source source_C_Char = new Source("Char");
	internal static readonly Source source_C_Size = new Source("Size");
	internal static readonly Source source_C_Int = new Source("Int");
	internal static readonly Source source_C_Long = new Source("Long");
	internal static readonly Source source_C_Float = new Source("Float");
	internal static readonly Source source_C_Double = new Source("Double");

	internal static readonly Source source_C_Lib = new Source("Lib");

	// Literals
	public static Token NoneLiteral => new Token(source_NoneLiteral) { kind = Kind.NoneLiteral, last = source_NoneLiteral.text.Length, line = noLine };
	public static Token TrueLiteral => new Token(source_TrueLiteral) { kind = Kind.TrueLiteral, last = source_TrueLiteral.text.Length, line = noLine };
	public static Token FalseLiteral => new Token(source_FalseLiteral) { kind = Kind.FalseLiteral, last = source_FalseLiteral.text.Length, line = noLine };

	public static Token ZeroLiteral => new Token(source_ZeroLiteral) { kind = Kind.Int32, last = source_ZeroLiteral.text.Length, line = noLine };
	public static Token OneLiteral => new Token(source_OneLiteral) { kind = Kind.Int32, last = source_OneLiteral.text.Length, line = noLine };
	public static Token TwoLiteral => new Token(source_TwoLiteral) { kind = Kind.Int32, last = source_TwoLiteral.text.Length, line = noLine };

	// Type Keywords
	public static Token MeKeyword => new Token(source_MeKeyword) { kind = Kind.MeKeyword, last = source_MeKeyword.text.Length, line = noLine };

	public static Token ModuleKeyword => new Token(source_ModuleKeyword) { kind = Kind.ModuleKeyword, last = source_ModuleKeyword.text.Length, line = noLine };
	public static Token RegionKeyword => new Token(source_RegionKeyword) { kind = Kind.RegionKeyword, last = source_RegionKeyword.text.Length, line = noLine };
	public static Token StructKeyword => new Token(source_StructKeyword) { kind = Kind.StructKeyword, last = source_StructKeyword.text.Length, line = noLine };
	public static Token ObjectKeyword => new Token(source_ObjectKeyword) { kind = Kind.ObjectKeyword, last = source_ObjectKeyword.text.Length, line = noLine };
	public static Token EntityKeyword => new Token(source_EntityKeyword) { kind = Kind.EntityKeyword, last = source_EntityKeyword.text.Length, line = noLine };
	public static Token AspectKeyword => new Token(source_AspectKeyword) { kind = Kind.AspectKeyword, last = source_AspectKeyword.text.Length, line = noLine };

	public static Token PieceKeyword => new Token(source_PieceKeyword) { kind = Kind.PieceKeyword, last = source_PieceKeyword.text.Length, line = noLine };
	public static Token TupleKeyword => new Token(source_TupleKeyword) { kind = Kind.TupleKeyword, last = source_TupleKeyword.text.Length, line = noLine };
	public static Token TraitKeyword => new Token(source_TraitKeyword) { kind = Kind.TraitKeyword, last = source_TraitKeyword.text.Length, line = noLine };

	public static Token UnionKeyword => new Token(source_UnionKeyword) { kind = Kind.UnionKeyword, last = source_UnionKeyword.text.Length, line = noLine };
	public static Token EnumKeyword => new Token(source_EnumKeyword) { kind = Kind.EnumKeyword, last = source_EnumKeyword.text.Length, line = noLine };

	public static Token ConstKeyword => new Token(source_ConstKeyword) { kind = Kind.ConstKeyword, last = source_ConstKeyword.text.Length, line = noLine };


	// Def Keywords
	public static Token UsingKeyword => new Token(source_UsingKeyword) { kind = Kind.UsingKeyword, last = source_UsingKeyword.text.Length, line = noLine };
	public static Token DefKeyword => new Token(source_DefKeyword) { kind = Kind.DefKeyword, last = source_DefKeyword.text.Length, line = noLine };
	public static Token VarKeyword => new Token(source_VarKeyword) { kind = Kind.VarKeyword, last = source_VarKeyword.text.Length, line = noLine };
	public static Token RefKeyword => new Token(source_RefKeyword) { kind = Kind.RefKeyword, last = source_RefKeyword.text.Length, line = noLine };
	public static Token OutKeyword => new Token(source_OutKeyword) { kind = Kind.OutKeyword, last = source_OutKeyword.text.Length, line = noLine };
	public static Token InKeyword => new Token(source_InKeyword) { kind = Kind.InKeyword, last = source_InKeyword.text.Length, line = noLine };

	// Func Keywords
	public static Token InitKeyword => new Token(source_InitKeyword) { kind = Kind.InitKeyword, last = source_InitKeyword.text.Length, line = noLine };
	public static Token FiniKeyword => new Token(source_FiniKeyword) { kind = Kind.FiniKeyword, last = source_FiniKeyword.text.Length, line = noLine };
	public static Token FuncKeyword => new Token(source_FuncKeyword) { kind = Kind.FuncKeyword, last = source_FuncKeyword.text.Length, line = noLine };
	public static Token IterKeyword => new Token(source_IterKeyword) { kind = Kind.IterKeyword, last = source_IterKeyword.text.Length, line = noLine };
	public static Token ImplKeyword => new Token(source_ImplKeyword) { kind = Kind.ImplKeyword, last = source_ImplKeyword.text.Length, line = noLine };

	// Action Keywords
	public static Token IsKeyword => new Token(source_IsKeyword) { kind = Kind.IsKeyword, last = source_IsKeyword.text.Length, line = noLine };
	public static Token IfKeyword => new Token(source_IfKeyword) { kind = Kind.IfKeyword, last = source_IfKeyword.text.Length, line = noLine };
	public static Token ElseKeyword => new Token(source_ElseKeyword) { kind = Kind.ElseKeyword, last = source_ElseKeyword.text.Length, line = noLine };
	public static Token AndKeyword => new Token(source_AndKeyword) { kind = Kind.AndKeyword, last = source_AndKeyword.text.Length, line = noLine };
	public static Token OrKeyword => new Token(source_OrKeyword) { kind = Kind.OrKeyword, last = source_OrKeyword.text.Length, line = noLine };

	public static Token MatchKeyword => new Token(source_MatchKeyword) { kind = Kind.MatchKeyword, last = source_MatchKeyword.text.Length, line = noLine };

	public static Token ForKeyword => new Token(source_ForKeyword) { kind = Kind.ForKeyword, last = source_ForKeyword.text.Length, line = noLine };
	public static Token AllKeyword => new Token(source_AllKeyword) { kind = Kind.AllKeyword, last = source_AllKeyword.text.Length, line = noLine };

	public static Token BreakKeyword => new Token(source_BreakKeyword) { kind = Kind.BreakKeyword, last = source_BreakKeyword.text.Length, line = noLine };
	public static Token ContinueKeyword => new Token(source_ContinueKeyword) { kind = Kind.ContinueKeyword, last = source_ContinueKeyword.text.Length, line = noLine };
	public static Token ReturnKeyword => new Token(source_ReturnKeyword) { kind = Kind.ReturnKeyword, last = source_ReturnKeyword.text.Length, line = noLine };
	public static Token YieldKeyword => new Token(source_YieldKeyword) { kind = Kind.YieldKeyword, last = source_YieldKeyword.text.Length, line = noLine };

	public static Token CopyKeyword => new Token(source_CopyKeyword) { kind = Kind.CopyKeyword, last = source_CopyKeyword.text.Length, line = noLine };
	public static Token TakeKeyword => new Token(source_TakeKeyword) { kind = Kind.TakeKeyword, last = source_TakeKeyword.text.Length, line = noLine };
	public static Token SwapKeyword => new Token(source_SwapKeyword) { kind = Kind.SwapKeyword, last = source_SwapKeyword.text.Length, line = noLine };
	public static Token FreeKeyword => new Token(source_FreeKeyword) { kind = Kind.FreeKeyword, last = source_FreeKeyword.text.Length, line = noLine };

	// Operators
	public static Token DotOperator => new Token(source_DotOperator) { kind = Kind.DotOperator, last = source_DotOperator.text.Length, line = noLine };
	public static Token CommaOperator => new Token(source_CommaOperator) { kind = Kind.CommaOperator, last = source_CommaOperator.text.Length, line = noLine };

	public static Token ColonOperator => new Token(source_ColonOperator) { kind = Kind.ColonOperator, last = source_ColonOperator.text.Length, line = noLine };
	public static Token CastOperator => new Token(source_CastOperator) { kind = Kind.CastOperator, last = source_CastOperator.text.Length, line = noLine };
	public static Token EqualOperator => new Token(source_EqualOperator) { kind = Kind.EqualOperator, last = source_EqualOperator.text.Length, line = noLine };
	
	public static Token BitOrOperator => new Token(source_BitOrOperator) { kind = Kind.BitOrOperator, last = source_BitOrOperator.text.Length, line = noLine };
	public static Token BitAndOperator => new Token(source_BitAndOperator) { kind = Kind.BitAndOperator, last = source_BitAndOperator.text.Length, line = noLine };
	
	public static Token IsEqualOperator => new Token(source_IsEqualOperator) { kind = Kind.IsEqualOperator, last = source_IsEqualOperator.text.Length, line = noLine };
	public static Token NotEqualOperator => new Token(source_NotEqualOperator) { kind = Kind.NotEqualOperator, last = source_NotEqualOperator.text.Length, line = noLine };
	public static Token LessThanOperator => new Token(source_LessThanOperator) { kind = Kind.LessThanOperator, last = source_LessThanOperator.text.Length, line = noLine };
	public static Token LessThanOrEqualOperator => new Token(source_LessThanOrEqualOperator) { kind = Kind.LessThanOrEqualOperator, last = source_LessThanOrEqualOperator.text.Length, line = noLine };
	public static Token GreaterThanOperator => new Token(source_GreaterThanOperator) { kind = Kind.GreaterThanOperator, last = source_GreaterThanOperator.text.Length, line = noLine };
	public static Token GreaterThanOrEqualOperator => new Token(source_GreaterThanOrEqualOperator) { kind = Kind.GreaterThanOrEqualOperator, last = source_GreaterThanOrEqualOperator.text.Length, line = noLine };
	
	public static Token PlusOperator => new Token(source_PlusOperator) { kind = Kind.PlusOperator, last = source_PlusOperator.text.Length, line = noLine };
	public static Token MinusOperator => new Token(source_MinusOperator) { kind = Kind.MinusOperator, last = source_MinusOperator.text.Length, line = noLine };
	public static Token MultiplyOperator => new Token(source_MultiplyOperator) { kind = Kind.MultiplyOperator, last = source_MultiplyOperator.text.Length, line = noLine };
	public static Token DivideOperator => new Token(source_DivideOperator) { kind = Kind.DivideOperator, last = source_DivideOperator.text.Length, line = noLine };
	public static Token ModuloOperator => new Token(source_ModuloOperator) { kind = Kind.ModuloOperator, last = source_ModuloOperator.text.Length, line = noLine };
	
	public static Token PlusEqualOperator => new Token(source_PlusEqualOperator) { kind = Kind.PlusEqualOperator, last = source_PlusEqualOperator.text.Length, line = noLine };
	public static Token MinusEqualOperator => new Token(source_MinusEqualOperator) { kind = Kind.MinusEqualOperator, last = source_MinusEqualOperator.text.Length, line = noLine };
	public static Token MultiplyEqualOperator => new Token(source_MultiplyEqualOperator) { kind = Kind.MultiplyEqualOperator, last = source_MultiplyEqualOperator.text.Length, line = noLine };
	public static Token DivideEqualOperator => new Token(source_DivideEqualOperator) { kind = Kind.DivideEqualOperator, last = source_DivideEqualOperator.text.Length, line = noLine };
	public static Token ModuloEqualOperator => new Token(source_ModuloEqualOperator) { kind = Kind.ModuloEqualOperator, last = source_ModuloEqualOperator.text.Length, line = noLine };

	public static Token ArrayPointer => new Token(source_ArrayPointer) { kind = Kind.ArrayPtr, last = source_ArrayPointer.text.Length, line = noLine };

	public static Token QuestionMark => new Token(source_QuestionMark) { kind = Kind.QuestionMark, last = source_QuestionMark.text.Length, line = noLine };
	public static Token ExclamationMark => new Token(source_ExclamationMark) { kind = Kind.ExclamationMark, last = source_ExclamationMark.text.Length, line = noLine };

	// Scopes
	public static Token OpenBrace => new Token(source_OpenBrace) { kind = Kind.OpenBrace, last = source_OpenBrace.text.Length, line = noLine };
	public static Token CloseBrace => new Token(source_CloseBrace) { kind = Kind.CloseBrace, last = source_CloseBrace.text.Length, line = noLine };
	public static Token OpenBracket => new Token(source_OpenBracket) { kind = Kind.OpenBracket, last = source_OpenBracket.text.Length, line = noLine };
	public static Token CloseBracket => new Token(source_CloseBracket) { kind = Kind.CloseBracket, last = source_CloseBracket.text.Length, line = noLine };
	public static Token OpenParameter => new Token(source_OpenParameter) { kind = Kind.OpenParameter, last = source_OpenParameter.text.Length, line = noLine };
	public static Token CloseParameter => new Token(source_CloseParameter) {kind = Kind.CloseParameter, last = source_CloseParameter.text.Length, line = noLine };

	// Ez Library
	public static Token Ez => new Token(source_Ez) { kind = Kind.UpperCaseWord, last = source_Ez.text.Length, line = noLine };
	public static Token Ez_RAM => new Token(source_Ez_RAM) { kind = Kind.UpperCaseWord, last = source_Ez_RAM.text.Length, line = noLine };
	public static Token Ez_RAM_alignof     => new Token(source_Ez_RAM_alignof    ) { kind = Kind.UpperCaseWord, last = source_Ez_RAM_alignof    .text.Length, line = noLine };
	public static Token Ez_RAM_freeFlex    => new Token(source_Ez_RAM_freeFlex   ) { kind = Kind.UpperCaseWord, last = source_Ez_RAM_freeFlex   .text.Length, line = noLine };
	public static Token Ez_RAM_allocFlex   => new Token(source_Ez_RAM_allocFlex  ) { kind = Kind.UpperCaseWord, last = source_Ez_RAM_allocFlex  .text.Length, line = noLine };
	public static Token Ez_RAM_reallocFlex => new Token(source_Ez_RAM_reallocFlex) { kind = Kind.UpperCaseWord, last = source_Ez_RAM_reallocFlex.text.Length, line = noLine };
	public static Token Ez_RAM_allocFixed  => new Token(source_Ez_RAM_allocFixed ) { kind = Kind.UpperCaseWord, last = source_Ez_RAM_allocFixed .text.Length, line = noLine };

	public static Token Ez_Bool => new Token(source_Ez_Bool) { kind = Kind.UpperCaseWord, last = source_Ez_Bool.text.Length, line = noLine };
	public static Token Ez_Count => new Token(source_Ez_Count) { kind = Kind.UpperCaseWord, last = source_Ez_Count.text.Length, line = noLine };
	public static Token Ez_Unit => new Token(source_Ez_Unit) { kind = Kind.UpperCaseWord, last = source_Ez_Unit.text.Length, line = noLine };
	public static Token Ez_Byte => new Token(source_Ez_Byte) { kind = Kind.UpperCaseWord, last = source_Ez_Byte.text.Length, line = noLine };
	public static Token Ez_Int => new Token(source_Ez_Int) { kind = Kind.UpperCaseWord, last = source_Ez_Int.text.Length, line = noLine };
	public static Token Ez_Integer => new Token(source_Ez_Integer) { kind = Kind.UpperCaseWord, last = source_Ez_Integer.text.Length, line = noLine };

	public static Token Ez_Num => new Token(source_Ez_Num) { kind = Kind.UpperCaseWord, last = source_Ez_Num.text.Length, line = noLine };
	public static Token Ez_Number => new Token(source_Ez_Number) { kind = Kind.UpperCaseWord, last = source_Ez_Number.text.Length, line = noLine };
	
	public static Token Ez_Char => new Token(source_Ez_Char) { kind = Kind.UpperCaseWord, last = source_Ez_Char.text.Length, line = noLine };
	public static Token Ez_Text => new Token(source_Ez_Text) { kind = Kind.UpperCaseWord, last = source_Ez_Text.text.Length, line = noLine };
	
	public static Token Ez_IO => new Token(source_Ez_IO) { kind = Kind.UpperCaseWord, last = source_Ez_IO.text.Length, line = noLine };

	// C Library
	public static Token C => new Token(source_C) { kind = Kind.UpperCaseWord, last = source_C.text.Length, line = noLine };
	public static Token C_sizeof => new Token(source_C_sizeof) { kind = Kind.LowerCaseWord, last = source_C_sizeof.text.Length, line = noLine };

	public static Token C_Void => new Token(source_C_Void) { kind = Kind.LowerCaseWord, last = source_C_Void.text.Length, line = noLine };
	public static Token C_Char => new Token(source_C_Char) { kind = Kind.LowerCaseWord, last = source_C_Char.text.Length, line = noLine };
	public static Token C_Size => new Token(source_C_Size) {kind = Kind.LowerCaseWord, last = source_C_Size.text.Length, line = noLine };
	public static Token C_Int => new Token(source_C_Int) { kind = Kind.LowerCaseWord, last = source_C_Int.text.Length, line = noLine };
	public static Token C_Long => new Token(source_C_Long) { kind = Kind.LowerCaseWord, last = source_C_Long.text.Length, line = noLine };
	public static Token C_Float => new Token(source_C_Float) { kind = Kind.LowerCaseWord, last = source_C_Float.text.Length, line = noLine };
	public static Token C_Double => new Token(source_C_Double) { kind = Kind.LowerCaseWord, last = source_C_Double.text.Length, line = noLine };

	public static Token C_Lib => new Token(source_C_Lib) { kind = Kind.UpperCaseWord, last = source_C_Lib.text.Length, line = noLine };

	// Dynamic Generation
	public static Token Name(Source source) => new Token(source) { kind = Kind.LowerCaseWord, last = source.text.Length, line = noLine };
	public static Token TypeName(Source source) => new Token(source) { kind = Kind.UpperCaseWord, last = source.text.Length, line = noLine };
	public static Token IntLiteral(Source source) => new Token(source) { kind = Kind.Int32, last = source.text.Length, line = noLine };
	public static Token IntegerLiteral(Source source) => new Token(source) { kind = Kind.Int64, last = source.text.Length, line = noLine };
	public static Token NumLiteral(Source source) => new Token(source) { kind = Kind.Num32, last = source.text.Length, line = noLine };
	public static Token NumberLiteral(Source source) => new Token(source) { kind = Kind.Num64, last = source.text.Length, line = noLine };
	public static Token TextLiteral(Source source) => new Token(source) { kind = Kind.TextLiteral, last = source.text.Length, line = noLine };

	public static Token Name(string name) => Name(new Source(name));
	public static Token TypeName(string name) => TypeName(new Source(name));
	public static Token IntLiteral(string lit) => IntLiteral(new Source(lit));
	public static Token IntegerLiteral(string lit) => IntegerLiteral(new Source(lit));
	public static Token NumLiteral(string lit) => NumLiteral(new Source(lit));
	public static Token NumberLiteral(string lit) => NumberLiteral(new Source(lit));
	public static Token TextLiteral(string lit) => TextLiteral(new Source(lit));
}

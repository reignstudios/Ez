using System;
using System.Collections.Generic;

namespace Ez.Compiler.Syntax.Types
{
	// The kind of syntax token.
	public enum TokenKind
	{
		Invalid,

		Name,
		TypeName,

		AttrKeyword,
		TypeKeyword,
		FuncKeyword,
		VarKeyword,
		UseKeyword,

		ExternBuiltin,

		IntLiteral,
		NumLiteral,
		TextLiteral,

		ExclamationMark,
		QuestionMark,

		DotOperator,
		EqualOperator,
		AssignOperator,

		ParameterStart,
		ParameterEnd,

		BodyStart,
		BodyEnd,

		Comma
	}

	// Holds details about a syntax token.
	public struct Token
	{
		TokenKind kind;
		int line;
		ArraySegment<int> slice;

		static HashSet<TokenKind> KeywordsToken = new HashSet<TokenKind>
		{
			TokenKind.AttrKeyword,
			TokenKind.TypeKeyword,
			TokenKind.FuncKeyword,
			TokenKind.VarKeyword,
			TokenKind.UseKeyword
		};

		static HashSet<TokenKind> LiteralsToken = new HashSet<TokenKind>
		{
			TokenKind.IntLiteral,
			TokenKind.NumLiteral,
			TokenKind.TextLiteral
		};

		static HashSet<TokenKind> ParametersToken = new HashSet<TokenKind>
		{
			TokenKind.ParameterStart,
			TokenKind.ParameterEnd
		};

		static HashSet<TokenKind> BracketsToken = new HashSet<TokenKind>
		{
			TokenKind.BodyStart,
			TokenKind.BodyEnd
		};
	}
}

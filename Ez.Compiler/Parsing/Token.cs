using System.Collections.Generic;

namespace Ez.Compiler_OLD.Parsing
{
	public enum TokenKind
	{
		Invalid,

		Name,
		TypeName,

		MeKeyword,

		UseKeyword,
		DefKeyword,
		VarKeyword,

		InitKeyword,
		FuncKeyword,

		StructKeyword,
		ObjectKeyword,

		ExternKeyword,

		IfStatement,
		ElseStatement,
		ForStatement,
		ReturnStatement,

		IntLiteral,
		NumLiteral,
		TextLiteral,

		ExclamationMark,
		QuestionMark,

		DotOperator,
		CommaOperator,

		EqualOperator,
		NotEqualOperator,

		PlusOperator,
		MinusOperator,
		MultiplyOperator,
		DivideOperator,

		PlusEqualOperator,
		MinusEqualOperator,
		MultiplyEqualOperator,
		DivideEqualOperator,

		LessThanOperator,
		GreaterThanOperator,

		LessThanOrEqualOperator,
		GreaterThanOrEqualOperator,

		ReturnTypeOpeartor,

		ParameterStart,
		ParameterEnd,
		BracketStart,
		BracketEnd,
		BraceStart,
		BraceEnd,
		BlockStart,
	}

	public struct Token
	{
		public int line;
		public int lineOffset;
		public int textStartIndex;
		public int textStopIndex;
		public TokenKind kind;

		public Token(TokenKind kind)
		{
			this.line = -1;
			this.lineOffset = -1;
			this.textStartIndex = -1;
			this.textStopIndex = -1;
			this.kind = kind;
		}

		public Token(TokenKind kind, int line, int lineOffset, int textStartIndex, int textStopIndex)
		{
			this.line = line;
			this.lineOffset = lineOffset;
			this.textStartIndex = textStartIndex;
			this.textStopIndex = textStopIndex;
			this.kind = kind;
		}

		static HashSet<TokenKind> keywordsToken = new HashSet<TokenKind>
		{
			TokenKind.StructKeyword,
			TokenKind.FuncKeyword,
			TokenKind.UseKeyword,
			TokenKind.DefKeyword,
			TokenKind.VarKeyword,
		};

		static HashSet<TokenKind> literalsToken = new HashSet<TokenKind>
		{
			TokenKind.IntLiteral,
			TokenKind.NumLiteral,
			TokenKind.TextLiteral
		};

		static HashSet<TokenKind> parametersToken = new HashSet<TokenKind>
		{
			TokenKind.ParameterStart,
			TokenKind.ParameterEnd
		};

		static HashSet<TokenKind> bracketsToken = new HashSet<TokenKind>
		{
			TokenKind.BraceStart,
			TokenKind.BraceEnd
		};

		public string getText(in string text)
		{
			return text.Substring(this.textStartIndex, this.textStopIndex - this.textStartIndex);
		}
	}
}

namespace Ez;

public static class Lexer
{
	// Comment
	public const char Comment = '#';

	// Literals
	public const string noneLiteral = "nil"; // Alternatives might be `none`/`NONE` or `null`/`NULL`
	public const string trueLiteral = "true"; // Alternatives might be `yes`/`YES` or `TRUE`
	public const string falseLiteral = "false"; // Alternatives might be `no`/`NO` or `FALSE`

	// Type Keywords
	public const string meKeyword = "me";

	public const string moduleKeyword = "module";
	public const string regionKeyword = "region";

	public const string structKeyword = "struct";
	public const string objectKeyword = "object";
	public const string memoryKeyword = "memory";
	public const string entityKeyword = "entity";
	public const string errorKeyword = "error";
	public const string aspectKeyword = "aspect";

	public const string pieceKeyword = "piece";
	public const string tupleKeyword = "tuple";
	public const string traitKeyword = "trait";

	public const string unionKeyword = "union";
	public const string enumKeyword = "enum";

	public const string constKeyword = "const";


	// Def Keywords
	public const string usingKeyword = "using";
	public const string defKeyword = "def";
	public const string varKeyword = "var";
	public const string refKeyword = "ref";
	public const string outKeyword = "out";
	public const string inKeyword = "in";

	// Func Keywords
	public const string initKeyword = "init";
	public const string finiKeyword = "fini";
	public const string funcKeyword = "func";
	public const string iterKeyword = "iter";
	public const string implKeyword = "impl";

	// Action Keywords
	public const string isKeyword = "is";
	public const string ifKeyword = "if";
	public const string elseKeyword = "else";
	public const string andKeyword = "and";
	public const string orKeyword = "or";

	public const string matchKeyword = "match";

	public const string forKeyword = "for";
	public const string allKeyword = "all";

	public const string breakKeyword = "break";
	public const string continueKeyword = "continue";
	public const string baseName = "base"; // `me.base(args)`; not a keyword, but no member may take the name.
	public const string returnKeyword = "return";
	public const string yieldKeyword = "yield";
	public const string fatalKeyword = "fatal";
	public const string failKeyword = "fail";
	public const string faultKeyword = "fault";

	public const string copyKeyword = "copy";
	public const string takeKeyword = "take";
	public const string swapKeyword = "swap";
	public const string freeKeyword = "free";

	// Attributes
	public const string cAttribute = "C";
	public const string glslAttribute = "GLSL";
	public const string unsetAttribute = "unset";
	public const string integerAttribute = "integer";
	public const string decimalAttribute = "decimal";

	// Operators
	public const char DotOperator = '.';
	public const char CommaOperator = ',';
	public const string VarArgsOperator = "...";
	public const char ColonOperator = ':';
	public const string CastOperator = "::";
	public const char EqualOperator = '=';
	public const char BitOrOperator = '|';
	public const char BitAndOperator = '&';

	public const char PlusOperator = '+';
	public const char MinusOperator = '-';
	public const char MultiplyOperator = '*';
	public const char DivideOperator = '/';
	public const char ModuloOperator = '%';

	public const char LessThanOperator = '<';
	public const char GreaterThanOperator = '>';

	public const string IsEqualOperator = "==";
	public const string NotEqualOperator = "!=";
	public const string LessThanOrEqualOperator = "<=";
	public const string GreaterThanOrEqualOperator = ">=";

	public const string PlusEqualOperator = "+=";
	public const string MinusEqualOperator = "-=";
	public const string MultiplyEqualOperator = "*=";
	public const string DivideEqualOperator = "/=";
	public const string ModuloEqualOperator = "%=";

	public const string ArrayPointer = "[]";
	public const string FailHandlerOperator = "!?";
	public const string FaultHandlerOperator = "!!";

	public const char QuestionMark = '?';
	public const char ExclamationMark = '!';
	public const char AttributeOperator = '@';

	// Brackets
	public const char OpenBrace = '{';
	public const char CloseBrace = '}';

	public const char OpenBracket = '[';
	public const char CloseBracket = ']';

	public const char OpenParameter = '(';
	public const char CloseParameter = ')';

	public const char CharMark = '\'';
	public const char TextMark = '\"';
	public const char EscapeMark = '\\';
	public const char FormatMark = '`';

	// Directly before a text literal: `r"..."` is taken as written, `p"..."` keeps its escapes but has no format marks.
	public const char RawTextPrefix = 'r';
	public const char PlainTextPrefix = 'p';

	// Parser Helpers
	public static readonly char[] NewLineChars = { '\n', '\r' };
	public static readonly char[] WhiteSpaceChars = { ' ', '\t' };
	public const char DefMark = '$'; // `$Name`: a value from `[Defs]` of a configuration file.
	public static readonly char[] OperatorChars = { '.', ',', ':', '=', '+', '-', '*', '%', '/', '|', '&', '?', '!', '<', '>', '@' };
	public static readonly char[] ScopeChars = { '{', '}', '[', ']', '(', ')' };
	public static readonly char[] TextLiteralChars = { '\'', '\"' };
	public static readonly char[] NumberStartChars = { '0', '1', '2', '3', '4', '5', '6', '7', '8', '9' };
	public static readonly char[] NumberChars = { '0', '1', '2', '3', '4', '5', '6', '7', '8', '9', '_' }; //, '.' 
	public static readonly char[] LowerCaseWordChars = { 'a', 'b', 'c', 'd', 'e', 'f', 'g', 'h', 'i', 'j', 'k', 'l', 'm', 'n', 'o', 'p', 'q', 'r', 's', 't', 'u', 'v', 'w', 'x', 'y', 'z' };
	public static readonly char[] UpperCaseWordChars = { 'A', 'B', 'C', 'D', 'E', 'F', 'G', 'H', 'I', 'J', 'K', 'L', 'M', 'N', 'O', 'P', 'Q', 'R', 'S', 'T', 'U', 'V', 'W', 'X', 'Y', 'Z' };
	public static readonly char[] WordChars = {
		'a', 'b', 'c', 'd', 'e', 'f', 'g', 'h', 'i', 'j', 'k', 'l', 'm', 'n', 'o', 'p', 'q', 'r', 's', 't', 'u', 'v', 'w', 'x', 'y', 'z',
		'A', 'B', 'C', 'D', 'E', 'F', 'G', 'H', 'I', 'J', 'K', 'L', 'M', 'N', 'O', 'P', 'Q', 'R', 'S', 'T', 'U', 'V', 'W', 'X', 'Y', 'Z',
		'0', '1', '2', '3', '4', '5', '6', '7', '8', '9', '_'
	};

	internal static bool inCharacterSet(char character, char[] characterSet)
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
}

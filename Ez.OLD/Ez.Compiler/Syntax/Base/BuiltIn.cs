using Ez.Compiler_OLD.Parsing;

namespace Ez.Compiler_OLD.Syntax
{
	public static class BuiltIn
	{
		// Word used for self keyword.
		public static Word meWord = new Word(
			null,
			//hash = new Hash("self"),
			new Token(TokenKind.Name)
		);

		// Built-in extern runtime types.
		public static TypeDefinition intTypeDef;
		public static TypeDefinition numTypeDef;
		public static TypeDefinition textTypeDef;
	}
}

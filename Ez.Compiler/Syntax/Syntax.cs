using System.Collections.Generic;
using Ez.Compiler.Syntax.Types;

namespace Ez.Compiler.Syntax
{
	public static class Syntax
	{
		// Word used for self keyword.
		public static Word selfWord = new Word(
			new Hash("self"),
			new Token(TokenKind.Name)
		);

		// Specially handled types.
		public static TypeDef intTypeDef;
		public static TypeDef numTypeDef;
		public static TypeDef textTypeDef;

		// List of all modules used during compilation.
		public static List<Module> allModules;
	}
}

namespace Ez.Compiler.Syntax.Types
{
	// Holds details about a syntax word.
	public struct Word
	{
		Hash hash;
		Token token;

		public Word(Module module, Token token)
		{
			this.hash = module.text.hash(token.slice.a, token.slice.b);
			this.token = token;
		}
	}
}

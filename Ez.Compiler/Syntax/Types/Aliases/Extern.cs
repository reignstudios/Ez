namespace Ez.Compiler.Syntax.Types.Aliases
{
	// Represents an external alias.
	public class Extern : Alias
	{
		public TextLiteral textLiteral;

		public Extern(Module module, TextLiteral textLiteral) : base(module)
		{
			this.textLiteral = textLiteral;
		}
	}
}

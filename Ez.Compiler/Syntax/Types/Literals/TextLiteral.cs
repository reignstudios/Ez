namespace Ez.Compiler.Syntax.Types
{
	// Represents a text string literal.
	public class TextLiteral : Node
	{
		public string value; // TODO: replace with Token?

		public TextLiteral(Node context)
		{
			this.context = context;
		}

		public TextLiteral(Node context, string value)
		{
			this.context = context;
			this.value = value;
		}
	}
}

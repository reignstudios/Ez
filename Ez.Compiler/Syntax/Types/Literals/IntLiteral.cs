namespace Ez.Compiler.Syntax.Types
{
	// Represents an interger literal.
	public class IntLiteral : Node
	{
		public int value;

		public IntLiteral(Node context)
		{
			this.context = context;
		}

		public IntLiteral(Node context, int value)
		{
			this.context = context;
			this.value = value;
		}
	}
}

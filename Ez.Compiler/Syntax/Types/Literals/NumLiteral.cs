namespace Ez.Compiler.Syntax.Types
{
	// Represents a "floating point" number literal.
	public class NumLiteral : Node
	{
		public double value;

		public NumLiteral(Node context)
		{
			this.context = context;
		}

		public NumLiteral(Node context, double value)
		{
			this.context = context;
			this.value = value;
		}
	}
}

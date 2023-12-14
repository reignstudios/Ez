using Ez.Compiler.Parsing;

namespace Ez.Compiler.Syntax
{
	public abstract class Statement : Node
	{
		public Statement(Node context) : base(context)
		{
		}

		public abstract override void parse(ref Parser parser);
		public abstract override void print(int indentation);
	}
}

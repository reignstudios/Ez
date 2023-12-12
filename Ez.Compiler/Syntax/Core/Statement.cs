using Ez.Compiler.Parsing;

namespace Ez.Compiler.Syntax
{
	public abstract class Statement : Node
	{
		public Statement(Node context) : base(context)
		{
		}

		public abstract override void Parse(in string code, ref Parser parser);
		public abstract override void Print(int indentation);
	}
}

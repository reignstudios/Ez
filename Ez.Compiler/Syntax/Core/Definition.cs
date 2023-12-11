using Ez.Compiler.Parsing;

namespace Ez.Compiler.Syntax
{
	public abstract class Definition : Node
	{
		public int index;
		public Word name;
		//public Expression assignment;

		public Definition(Node context, int index) : base(context)
		{
			this.index = index;
		}

		public void SetName(string name, Token token)
		{
			this.name = new Word(name, token);
		}
	}
}

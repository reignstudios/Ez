using Ez.Compiler.Parsing;
using System;

namespace Ez.Compiler.Syntax
{
	public abstract class Definition : Node
	{
		public int index;
		public Word name;

		public Definition(Node context, int index) : base(context)
		{
			this.index = index;
		}

		protected void SetName(string name, Token token)
		{
			this.name = new Word(name, token);
		}
	}
}

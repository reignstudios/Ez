using Ez.Compiler.Parsing;
using System;

namespace Ez.Compiler.Syntax
{
	public abstract class Definition : Node
	{
		public Word name;

		public Definition(HasScope context) : base(context)
		{
		}

		protected void setName(string name, Token token)
		{
			this.name = new Word(name, token);
		}
	}
}

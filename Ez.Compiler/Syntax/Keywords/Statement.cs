using Ez.Compiler.Parsing;

namespace Ez.Compiler.Syntax
{
	public abstract class Statement : Node
	{
		public Statement(HasScope context) : base(context)
		{
		}
	}
}

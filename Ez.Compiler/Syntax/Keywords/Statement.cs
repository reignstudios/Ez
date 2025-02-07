using Ez.Compiler_OLD.Parsing;

namespace Ez.Compiler_OLD.Syntax
{
	public abstract class Statement : Node
	{
		public Statement(HasScope context) : base(context)
		{
		}
	}
}

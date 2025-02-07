using Ez.Compiler_OLD.Parsing;

namespace Ez.Compiler_OLD.Syntax
{
	public interface CanParse
	{
		void parse(ref Parser parser);
		void print(int indentation);
	}
}
using Ez.Compiler.Parsing;

namespace Ez.Compiler.Syntax
{
	public interface CanParse
	{
		void parse(ref Parser parser);
		void print(int indentation);
	}
}
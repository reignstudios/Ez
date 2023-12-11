using Ez.Compiler.Parsing;

namespace Ez.Compiler.Syntax
{
	public interface IParsable
	{
		void Parse(in string code, ref Parser parser);
		void Print(int indentation);
	}
}
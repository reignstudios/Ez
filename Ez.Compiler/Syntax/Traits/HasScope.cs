namespace Ez.Compiler.Syntax
{
	public interface HasScope
	{
		HasScope context { get; }
		Scope scope { get; }
	}
}

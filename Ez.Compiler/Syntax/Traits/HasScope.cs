namespace Ez.Compiler_OLD.Syntax
{
	public interface HasScope
	{
		HasScope context { get; }
		Scope scope { get; }
	}
}

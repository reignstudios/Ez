namespace Ez;

public abstract class Attribute
{
	// Base type for all Attributes.
}

public class IncludeAttribute : Attribute
{
	public Literal pathLiteral;

	public IncludeAttribute(Literal path)
	{
		this.pathLiteral = path;
	}
}

public class ExternAttribute : Attribute
{
	public Literal nameLiteral;

	public ExternAttribute(Literal name)
	{
		this.nameLiteral = name;
	}
}
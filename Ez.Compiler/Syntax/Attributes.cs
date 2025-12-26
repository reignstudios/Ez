namespace Ez;

public abstract class Attribute
{
	// Base type for all Attributes.
}

public class ExternAttribute : Attribute
{
	public Literal nameLiteral;

	public ExternAttribute(Literal name)
	{
		this.nameLiteral = name;
	}
}

public class NumericAttribute : Attribute {}
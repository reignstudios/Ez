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

public class UnsetAttribute : Attribute { }

public class UnsafeAttribute : Attribute {}
public class NumericAttribute : Attribute {}
//public class IntegerAttribute : Attribute {}
//public class DecimalAttribute : Attribute {}
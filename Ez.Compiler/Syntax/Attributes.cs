namespace Ez;

public abstract class Attribute
{
}

public class ExternAttribute : Attribute
{
	public Literal nameLiteral;

	public ExternAttribute(Literal name)
	{
		this.nameLiteral = name;
	}
}
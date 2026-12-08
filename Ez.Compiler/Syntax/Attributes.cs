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
public sealed class IntegerAttribute(int size, bool signed) : Attribute
{
	public readonly int size = size;
	public readonly bool signed = signed;
	public TypeDefine? typeDefine { get; internal set; }
}

public sealed class DecimalAttribute(int size) : Attribute
{
	public readonly int size = size;
}

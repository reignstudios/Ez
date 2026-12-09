namespace Ez;

using System.IO;

public partial class Builder_C
{
	// NOTE: These `EzWeak` variables are a HACK and need to be replaced in the future with properly resovled sub-structure of `genID`, however
	// for that we'll need more generic type restriction features and possible other casting features added. So this is the "working solution" for now.

	private const string EzWeak_Type = "EzWeak"; // NOTE: Renamed to `EzWeak2` to temporarily avoid conflicts with `Ez.Weak` type in standard lib.
	private const string EzWeak_ctorCall = EzWeak_Type;
	//private const string EzWeak_genIDCall = "EzWeak_genID";
	private const string EzWeak_isValidCall = "EzWeak_isValid";
	private const string EzWeak_isEqualCall = "EzWeak_isEqual";

	private void writeWeakPointer(StreamWriter writer, Node node, DefineContext context)
	{
		writer.Write("((");
		this.writeTypeName(writer, node.getTypeName()!, DefineContext.Generic);
		writer.Write("*)");
		this.writeNode(writer, node, context);
		writer.Write(".ptr)");
	}

	private bool writeWeakConversion(StreamWriter writer, Node node, TypeName? target, DefineContext context, bool global = false)
	{
		var source = node.getTypeName() is TypeName unboundSource ? this.getBoundTypeName(unboundSource) : null;
		if (target?.isWeak() == true)
		{
			if (isNil(node))
			{
				writer.Write(global ? "{0}" : $"(struct {EzWeak_Type}){{0}}");
			}
			else if (source?.isWeak() == true)
			{
				this.writeNode(writer, node, context);
			}
			else
			{
				writer.Write(EzWeak_ctorCall);
				writer.Write('(');
				this.writeNode(writer, node, context);
				writer.Write(')');
			}

			return true;
		}

		if (source?.isWeak() != true)
		{
			return false;
		}

		this.writeWeakPointer(writer, node, context);
		return true;
	}
}

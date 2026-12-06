namespace Ez;

using System.IO;

public partial class Builder_C
{
	public override void writeTakeAction(StreamWriter writer, TakeAction takeAction, DefineContext context)
	{
		if (!takeAction.isNullingField)
		{
			this.writeNode(writer, takeAction.node, DefineContext.Function);
			return;
		}

		var resolvedTypeName = takeAction.node.getTypeName() is TypeName unboundResolvedTypeName ? this.getBoundTypeName(unboundResolvedTypeName) : null;
		if (resolvedTypeName == null)
		{
			throw new Compiler.Error($"TakeAction's node has no TypeName: {takeAction.keyToken.toError()}");
		}

		this.writeMangledTypePath(writer, resolvedTypeName, includeDecorations: false);
		writer.Write("__take(&");
		this.writeNode(writer, takeAction.node, DefineContext.Function);
		writer.Write(')');
	}
}

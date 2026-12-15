namespace Ez;

using System.IO;

public partial class Builder_C
{
	public override void writeName(StreamWriter writer, Name name)
	{
		// Only type names are written here; value names are written by the IR.
		if (name.define == null)
		{
			throw new Compiler.Error($"Name's define is null: {name.token.toError()}");
		}

		var externAttr = name.define.getAttribute<ExternAttribute>();
		if (externAttr != null)
		{
			this.writeExtern(writer, externAttr);
			return;
		}

		if (name.define is KeyDefine nameKeyDefine && nameKeyDefine.meToken == null)
		{
			if (name.define is TypeDefine nameTypeDef)
			{
				this.writeTypeStart(writer, nameTypeDef);
			}
			else
			{
				this.writePath(writer, nameKeyDefine);
			}
		}
		else
		{
			throw new Compiler.Error($"Name's define is unknown: {name.token.toError()}");
		}
	}

	private void writeLocalName(StreamWriter writer, VarDefine local)
	{
		writer.Write('_');

		this.writeToken(writer, local.nameToken);
	}
}

namespace Ez;

using System.IO;
using System.Linq;
using System.Collections.Generic;

public partial class Builder_C
{
	public override void writeUsingDefine(StreamWriter writer, UsingDefine usingDef, int tabCount)
	{
		// Do nothing.
	}

	// ---

	private void addModuleUseExterns(List<ExternAttribute> usedExterns, NamedDefine namedDefine)
	{
		var ownModule = namedDefine.ownModule;

		if (ownModule == null) return;
		if (ownModule.usedUseExtern == null) return;

		foreach (var ownModuleExtern in ownModule.usedUseExtern)
		{
			var ownModuleExternToken = ownModuleExtern.nameLiteral.token;
			if (!usedExterns.Any(e => e.nameLiteral.token.isText(ownModuleExternToken)))
			{
				usedExterns.Add(ownModuleExtern);
			}
		}
	}

	private void writeUseExtern(StreamWriter writer, ExternAttribute externAttr)
	{
		writer.Write("#include ");
		this.writeLiteral(writer, externAttr.nameLiteral);
		writer.WriteLine();
	}

	private void writeUseExterns(StreamWriter writer, Module module)
	{
		var usedExterns = new List<ExternAttribute>();

		// Add externs from used types.
		if (module.usedTypeDefines != null)
		{
			foreach (var usedType in module.usedTypeDefines)
			{
				this.addModuleUseExterns(usedExterns, usedType.define);
			}
		}

		// Add externs from used funcs.
		if (module.usedFuncDefines != null)
		{
			foreach (var usedFunc in module.usedFuncDefines)
			{
				this.addModuleUseExterns(usedExterns, usedFunc);
			}
		}

		// Add externs from used vars.
		if (module.usedVarDefines != null)
		{
			foreach (var usedVar in module.usedVarDefines)
			{
				this.addModuleUseExterns(usedExterns, usedVar);
			}
		}

		// Write the externs as #includes.
		foreach (var externAttr in usedExterns)
		{
			this.writeUseExtern(writer, externAttr);
		}
	}
}
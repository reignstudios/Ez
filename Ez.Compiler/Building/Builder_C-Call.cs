namespace Ez;

using System.IO;

public partial class Builder_C
{
	private void writeCallFuncName(StreamWriter writer, FuncDefine funcDefine)
	{
		var funcExtern = funcDefine.getAttribute<ExternAttribute>();
		if (funcExtern != null)
		{
			this.writeExtern(writer, funcExtern);
		}
		else
		{
			this.writeFuncName(writer, funcDefine);
		}
	}

	private void writeSpecializedFuncName(StreamWriter writer, FuncDefine funcDef, TypeName? callGenericContext)
	{
		if (funcDef.ownDefine is TypeDefine calleeOwnerTypeDef &&
			calleeOwnerTypeDef.isGeneric() &&
			callGenericContext != null &&
			callGenericContext.genericArgs != null)
		{
			var calleeGenerics = this.getEmissionBindings(callGenericContext);

			var prevTypeDef = this.activeGenericTypeDefine;
			var prevGenerics = this.activeGenerics;
			this.activeGenericTypeDefine = calleeOwnerTypeDef;
			this.activeGenerics = calleeGenerics;

			this.writeCallFuncName(writer, funcDef);

			this.activeGenericTypeDefine = prevTypeDef;
			this.activeGenerics = prevGenerics;
		}
		else
		{
			this.writeCallFuncName(writer, funcDef);
		}
	}

	private UsedGenerics? getEmissionBindings(TypeName? typeName)
	{
		if (typeName?.genericArgs is not Generic[] arguments) return null;
		if (typeName.usedGenerics != null) return typeName.usedGenerics;
		var owner = typeName.getTypeDefine();
		if (owner?.usedGenerics != null)
		{
			foreach (var specialization in owner.usedGenerics)
			{
				if (specialization.arguments.Length != arguments.Length) continue;
				int i = 0;
				for (; i < arguments.Length; ++i)
				{
					if (!UsedGenerics.argumentsMatch(arguments[i], specialization.arguments[i])) break;
				}
				if (i == arguments.Length) return specialization;
			}
		}

		throw new Compiler.Error($"Missing prepared generic specialization for {typeName.token.toError()}");
	}
}

namespace Ez;

using System.IO;

public partial class Builder_C
{
	public override void writeCopyAction(StreamWriter writer, CopyAction copyAction, DefineContext context)
	{
		if (copyAction.call != null)
		{
			this.writeCall(writer, copyAction.call, context);
			return;
		}

		var resolvedTypeName = copyAction.node.getTypeName() is TypeName unboundResolvedTypeName ? this.getBoundTypeName(unboundResolvedTypeName) : null;
		var actualTypeDef = resolvedTypeName?.getTypeDefine();
		if (actualTypeDef != null)
		{
			actualTypeDef = actualTypeDef.getTypeDefine() ?? actualTypeDef;
		}

		if (resolvedTypeName != null &&
			!resolvedTypeName.isWeak() &&
			!resolvedTypeName.hasPointerMarks() &&
			actualTypeDef != null &&
			actualTypeDef.copyFuncDefine != null)
		{
			var copyFunc = actualTypeDef.copyFuncDefine;
			if (actualTypeDef.isGeneric() && resolvedTypeName.genericArgs != null)
			{
				var calleeGenerics = resolvedTypeName.usedGenerics;
				if (calleeGenerics == null)
				{
					var calleeTypeNames = new TypeName[resolvedTypeName.genericArgs.Length];
					var calleeTypeDefs = new TypeDefine[resolvedTypeName.genericArgs.Length];
					for (int i = 0; i < resolvedTypeName.genericArgs.Length; ++i)
					{
						var argName = this.getBoundTypeName(resolvedTypeName.genericArgs[i].typeName!);
						calleeTypeNames[i] = argName;
						calleeTypeDefs[i] = argName.getTypeDefine()!;
					}
					calleeGenerics = new UsedGenerics(calleeTypeNames, calleeTypeDefs);
				}

				var prevTypeDef = this.activeGenericTypeDefine;
				var prevGenerics = this.activeGenerics;
				this.activeGenericTypeDefine = actualTypeDef;
				this.activeGenerics = calleeGenerics;

				this.writeCallFuncName(writer, copyFunc);

				this.activeGenericTypeDefine = prevTypeDef;
				this.activeGenerics = prevGenerics;
			}
			else
			{
				this.writeCallFuncName(writer, copyFunc);
			}

			writer.Write('(');
			this.writeMeArgument(writer, copyAction.node, copyFunc);
			writer.Write(')');
			return;
		}

		if (copyAction.node is Name copyName &&
			copyName.define is DataDefine copyData &&
			copyData.isIndirectRef(resolvedTypeName))
		{
			writer.Write("(*");
			this.writeNode(writer, copyAction.node, DefineContext.Function);
			writer.Write(')');
		}
		else
		{
			this.writeNode(writer, copyAction.node, DefineContext.Function);
		}
	}
}
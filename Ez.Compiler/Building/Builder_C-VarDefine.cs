namespace Ez;

using System.IO;

public partial class Builder_C
{
	public override void writeVarDefine(StreamWriter writer, VarDefine varDef, DefineContext context, int tabCount)
	{
		// The lock of a `@shared` variable is a constant in the program's data, so it needs no setup.
		if (varDef.hasAttribute<SharedAttribute>() && varDef.isGlobal() && !varDef.isDef())
		{
			writer.Write("struct EzLock ");
			this.writePath(writer, varDef);
			writer.WriteLine("__lock = EZ_LOCK_INIT;");
		}
		this.writeVarDefine(writer, varDef, context, true);
	}

	private void writeVarDefine(StreamWriter writer, VarDefine varDef, DefineContext context, bool includeInitializer)
	{
		if (varDef.isIteratorBinding) return;
		if (varDef.isDef()) return;

		var varTypeName = varDef.getTypeName();
		if (varTypeName == null) throw new Compiler.Error($"VarDefine's TypeName is null: {varDef.nameToken.toError()}");

		if (varDef.isThreadLocal) writer.Write("EZ_THREAD ");
		this.writeTypeName(writer, varTypeName, DefineContext.Member);
		// A `ref` to what a type parameter stands for: a heap type is a reference already.
		var boundTypeName = varTypeName;
		if (this.activeGenerics != null && this.activeGenericTypeDefine != null)
			boundTypeName = varTypeName.substituteGenerics(this.activeGenericTypeDefine, this.activeGenerics) ?? varTypeName;
		if (varDef.isIndirectRef(boundTypeName)) writer.Write('*');
		writer.Write(' ');

		if (varDef.nameToken.kind == Token.Kind.MeKeyword)
		{
			writer.Write("me"); // Special case for injected `me` vars in `init` functions.
		}
		else if (varDef.meToken != null)
		{
			writer.Write('_');
			this.writeToken(writer, varDef.nameToken);
		}
		else
		{
			if (varDef.ownDefine is FuncDefine)
			{
				this.writeLocalName(writer, varDef);
			}
			else
			{
				this.writePath(writer, varDef);
			}
		}

		if (varDef.flexibleArrayToken != null) writer.Write("[]");
		// A global text that is given no value is the empty text.
		if (includeInitializer && varDef.assignment == null && varDef.isGlobal() && !varDef.hasAttribute<CAttribute>() && isPlainText(varDef.getTypeName()))
		{
			writer.Write(" = EZTEXT_EMPTY_INIT");
		}

		if (includeInitializer && varDef.assignment != null)
		{
			this.writeAssignment(writer, varDef.assignment, varDef, context);
		}
	}

	public override void writeParamDefine(StreamWriter writer, ParamDefine parameter)
	{
		var paramTypeName = parameter.getTypeName() is TypeName unboundParamTypeName ? this.getBoundTypeName(unboundParamTypeName) : null;
		if (paramTypeName == null) throw new Compiler.Error($"Parameter's TypeName is null: {parameter.nameToken.toError()}");

		var paramContext = parameter.isIndirectRef(paramTypeName) ? DefineContext.Parameter : DefineContext.Member;
		this.writeTypeName(writer, paramTypeName, paramContext);
		var paramTypeDef = paramTypeName.getTypeDefine();
		if (parameter.isIndirectRef(paramTypeName) && (paramTypeDef == null || !paramTypeDef.isPointer(paramContext))) writer.Write('*');
		writer.Write(' ');

		writer.Write('_');
		this.writeToken(writer, parameter.nameToken);
	}

	private static bool isPlainText(TypeName? typeName)
	{
		if (typeName == null || typeName.hasPointerMarks() || typeName.isWeak() || typeName.hasQuestionMark()) return false;
		var define = typeName.getTypeDefine();
		define = define?.getTypeDefine() ?? define;
		return define != null && define == Compiler.ezType_Text?.getTypeDefine();
	}
}

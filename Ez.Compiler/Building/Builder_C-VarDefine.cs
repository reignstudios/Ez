namespace Ez;

using System.IO;

public partial class Builder_C
{
	public override void writeVarDefine(StreamWriter writer, VarDefine varDef, DefineContext context, int tabCount)
	{
		if (varDef.isIteratorBinding) return;
		if (varDef.isDef()) return;

		var varTypeName = varDef.getTypeName();
		if (varTypeName == null) throw new Compiler.Error($"VarDefine's TypeName is null: {varDef.nameToken.toError()}");

		this.writeTypeName(writer, varTypeName, DefineContext.Member);
		if (varDef.isIndirectRef()) writer.Write('*');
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
		if (varDef.assignment != null)
		{
			this.writeAssignment(writer, varDef.assignment, varDef, context);
		}
		if (varDef.needsAssignmentFlag)
		{
			writer.Write("; _Bool ");
			this.writeAssignmentFlag(writer, varDef);
			writer.Write(" = 0");
		}
	}

	private void writeAssignmentFlag(StreamWriter writer, VarDefine local)
	{
		writer.Write("_assigned_");
		writer.Write(local.nameToken.line);
		writer.Write('_');
		this.writeLocalName(writer, local);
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
}
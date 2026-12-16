namespace Ez;

using System.IO;

public partial class Builder_C
{
	private void writeExitName(StreamWriter writer, Module module)
	{
		writer.Write("ez_exit_");
		this.writePath(writer, module);
	}

	private void writeExitFinalizers(StreamWriter writer, Module module)
	{
		writer.WriteLine();
		this.writeComment(writer, "Exit Finalizers", 0);

		writer.Write("\nvoid ");
		this.writeExitName(writer, module);

		writer.WriteLine("(void) {");
		
		foreach (var type in module.exitEntities)
		{
			var scope = (CodeScope)type.definition!;
			var count = scope.findNameDefine(TypeDefine.entityCount_NameToken, true, null)!;
			var array = scope.findNameDefine(TypeDefine.entityArray_NameToken, true, null)!;
			
			writer.Write("\tfor (size_t ez_index = 0; ez_index < (size_t)");
			this.writePath(writer, count);
			writer.WriteLine("; ++ez_index) {");
			
			writer.Write("\t\t");
			this.writeFuncName(writer, type.exitFinalizer!);
			
			writer.Write('(');
			this.writePath(writer, array);
			writer.WriteLine("[ez_index]);");
			
			writer.WriteLine("\t}");
		}
		
		// Reverse declaration order, as for locals: a later global may depend on an earlier one.
		for (var index = module.exitGlobals.Count - 1; index >= 0; index--)
		{
			var variable = module.exitGlobals[index];
			var typeName = variable.getTypeName()!;
			var type = typeName.getTypeDefine()!.getTypeDefine()!;
			if (type.isPointerWhenMember())
			{
				writer.Write("\tif (");
				this.writePath(writer, variable);
				writer.WriteLine(")");
			}
			
			writer.Write('\t');
			this.activeGenericTypeDefine = type;
			this.activeGenerics = typeName.usedGenerics;
			this.writeFuncName(writer, type.exitFinalizer!);
			this.activeGenericTypeDefine = null;
			this.activeGenerics = null;
			
			writer.Write('(');
			if (!type.isPointerWhenMember()) writer.Write('&');
			this.writePath(writer, variable);
			writer.WriteLine(");");
		}
		
		writer.WriteLine("}");
	}
}

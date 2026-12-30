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

		// `ez_round` is -1 for the live entities, and else the round of the variables to destroy: `Needs.level`.
		writer.WriteLine("(int ez_round) {");
		
		if (module.exitEntities.Count != 0) writer.WriteLine("\tif (ez_round == -1) {");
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
		if (module.exitEntities.Count != 0) writer.WriteLine("\t}");
		
		// Reverse declaration order, as for locals: a later global may depend on an earlier one.
		for (var index = module.exitGlobals.Count - 1; index >= 0; index--)
		{
			var variable = module.exitGlobals[index];
			var typeName = variable.getTypeName()!;
			var type = typeName.getTypeDefine()!.getTypeDefine()!;
			writer.Write("\tif (ez_round == ");
			writer.Write(module.exitLevels[index]);
			if (type.isPointerWhenMember())
			{
				writer.Write(" && ");
				this.writePath(writer, variable);
			}
			writer.Write(") ");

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

	// One function for the end of the program: the live entities of every module, then the variables in rounds,
	// those that need the most first. In a round a module goes before the modules it uses.
	private void writeExitProgram(StreamWriter writer, Module main)
	{
		var rounds = 0;
		foreach (var exitModule in main.exitModules)
		{
			foreach (var level in exitModule.exitLevels)
			{
				if (level + 1 > rounds) rounds = level + 1;
			}
		}

		writer.WriteLine("\nstatic void ez_exit(void) {");
		for (var round = -1; round < rounds; round++)
		{
			var level = round;
			if (round != -1) level = rounds - 1 - round;
			for (var index = main.exitModules.Count - 1; index >= 0; index--)
			{
				var exitModule = main.exitModules[index];
				var isUsed = level == -1 && exitModule.exitEntities.Count != 0;
				if (level != -1 && exitModule.exitLevels.Contains(level)) isUsed = true;
				if (!isUsed) continue;

				writer.Write('\t');
				this.writeExitName(writer, exitModule);
				writer.Write('(');
				writer.Write(level);
				writer.WriteLine(");");
			}
		}
		writer.WriteLine("}");
	}
}

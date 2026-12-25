namespace Ez;

using System.IO;

public partial class Builder_C
{
	public override void writeModule(StreamWriter writer, Module module, int tabCount)
	{
		//if (module.definition is SourceScope scope && scope.sourceFiles.Count > 0)
		//{
		//	foreach (var source in scope.sourceFiles)
		//	{
		//		this.writeComment(source.name, tabCount);
		//	}
		//}

		if (module.definition != null)
		{
			this.writeDefinition(writer, module.definition, module, DefineContext.Member, -1);
		}
		if (module.definition is CodeScope scope)
			foreach (var node in scope.nodes)
				if (node is ImplBlock block)
					foreach (var member in block.members)
						if (member is FuncDefine function) this.writeFuncDefine(writer, function, tabCount);
	}

	// ---

	private void writeModuleUsedTypes(StreamWriter writer, Module module)
	{
		if (module.usedTypeDefines == null) return;

		var hasUsedTypes = false;

		// Write struct forward-declares.
		foreach (var usedType in module.usedTypeDefines)
		{
			if (usedType.define.isEnum()) continue; // Skip enums.
			if (usedType.define.isAlias()) continue; // Skip aliases.
			if (usedType.define.hasAttribute<ExternAttribute>()) continue; // Skip externs.
			if (usedType.define.isGeneric() && usedType.generics == null) continue; // Skip uninstantiated generics.

			if (!hasUsedTypes)
			{
				hasUsedTypes = true;
				this.writeComment(writer, "Used Types", 0);
				writer.WriteLine();
			}

			if (usedType.generics == null)
			{
				this.writeTypeStart(writer, usedType.define);
				writer.WriteLine(";");
			}
			else
			{
				foreach (var generic in usedType.generics)
				{
					var prevTypeDef = this.activeGenericTypeDefine;
					var prevGenerics = this.activeGenerics;
					this.activeGenericTypeDefine = usedType.define;
					this.activeGenerics = generic;

					this.writeTypeStart(writer, usedType.define);
					writer.WriteLine(";");

					this.activeGenericTypeDefine = prevTypeDef;
					this.activeGenerics = prevGenerics;
				}
			}
		}

		if (hasUsedTypes)
		{
			// Write struct definitions.
			foreach (var usedType in module.usedTypeDefines)
			{
				if (usedType.define.isAlias()) continue; // Skip aliases.
				if (usedType.define.hasAttribute<ExternAttribute>()) continue; // Skip externs.
				if (usedType.define.isGeneric() && usedType.generics == null) continue; // Skip uninstantiated generics.

				if (usedType.generics == null)
				{
					this.writeTypeDefinition(writer, usedType, null);
				}
				else
				{
					foreach (var usedGeneric in usedType.generics)
					{
						var prevTypeDef = this.activeGenericTypeDefine;
						var prevGenerics = this.activeGenerics;
						this.activeGenericTypeDefine = usedType.define;
						this.activeGenerics = usedGeneric;

						this.writeTypeDefinition(writer, usedType, usedGeneric);

						this.activeGenericTypeDefine = prevTypeDef;
						this.activeGenerics = prevGenerics;
					}
				}
			}
		}

		// Write member-take helpers for any extern object types (e.g. `Text`).
		foreach (var usedType in module.usedTypeDefines)
		{
			if (!usedType.define.usesMemberTake) continue;
			if (!usedType.define.hasAttribute<ExternAttribute>()) continue;

			this.writeMemberTakeHelper(writer, usedType.define);
		}
	}

	private void writeModuleUsedFunctions(StreamWriter writer, Module module)
	{
		if (module.usedFuncDefines == null) return;

		var hasUsedFunctions = false;

		foreach (var funcDefine in module.usedFuncDefines)
		{
			if (funcDefine.hasAttribute<ExternAttribute>()) continue; // Skip externs.

			if (funcDefine.ownDefine is TypeDefine ownerTypeDef && ownerTypeDef.isGeneric())
			{
				var usedType = module.usedTypeDefines?.Find(u => u.define == ownerTypeDef);
				var genericsList = usedType?.generics ?? ownerTypeDef.usedGenerics;
				if (genericsList == null) continue;

				foreach (var usedGeneric in genericsList)
				{
					if (!hasUsedFunctions)
					{
						hasUsedFunctions = true;
						this.writeComment(writer, "Used Functions", 0);
					}

					var prevTypeDef = this.activeGenericTypeDefine;
					var prevGenerics = this.activeGenerics;
					this.activeGenericTypeDefine = ownerTypeDef;
					this.activeGenerics = usedGeneric;

					writer.WriteLine();
					this.writeFuncDefine(writer, funcDefine, 0);

					this.activeGenericTypeDefine = prevTypeDef;
					this.activeGenerics = prevGenerics;
				}
				continue;
			}

			if (!hasUsedFunctions)
			{
				hasUsedFunctions = true;
				this.writeComment(writer, "Used Functions", 0);
			}

			writer.WriteLine();
			this.writeFuncDefine(writer, funcDefine, 0);
		}
	}

	private void writeModuleUsedGlobalVars(StreamWriter writer, Module module)
	{
		this.writeModuleGlobalVarDeclarations(writer, module);

		if (module.definition is CodeScope scope)
			foreach (var node in scope.nodes)
				if (node is ImplBlock block)
					foreach (var member in block.members)
						if (member is VarDefine variable && !variable.isDef())
						{
							writer.WriteLine();
							this.writeVarDefine(writer, variable, DefineContext.Member, 0);
							writer.WriteLine(';');
						}
		if (module.usedTypeDefines == null) return;

		// Write type global vars.
		writer.WriteLine();
		this.writeComment(writer, "Local Globals", 0);

		foreach (var usedType in module.usedTypeDefines)
		{
			if (usedType.define.ownModule != module) continue;
			if (usedType.define.definition is CodeScope codeScope)
			{
				if (!usedType.define.isGeneric()) this.writeTypeDefineGlobalVars(writer, codeScope, 0);
				else if (usedType.define.usedGenerics is { } specializations)
				{
					var previousType = this.activeGenericTypeDefine;
					var previousGenerics = this.activeGenerics;
					this.activeGenericTypeDefine = usedType.define;
					foreach (var specialization in specializations)
					{
						this.activeGenerics = specialization;
						this.writeTypeDefineGlobalVars(writer, codeScope, 0);
					}
					this.activeGenericTypeDefine = previousType;
					this.activeGenerics = previousGenerics;
				}
			}
		}
	}

	// A module's globals are defined at their source position, between its functions.
	// Declaring them here lets a function written above a global use it.
	private void writeModuleGlobalVarDeclarations(StreamWriter writer, Module module)
	{
		if (module.definition is not CodeScope scope) return;
		if (scope.varDefines == null) return;

		var hasDeclarations = false;

		foreach (var varDefine in scope.varDefines)
		{
			if (varDefine.extensionScope != null) continue;
			if (varDefine.meToken != null) continue;
			if (varDefine.isDef()) continue;
			if (varDefine.isIteratorBinding) continue;
			if (varDefine.hasAttribute<ExternAttribute>()) continue; // Skip externs.

			if (!hasDeclarations)
			{
				hasDeclarations = true;

				writer.WriteLine();
				this.writeComment(writer, "Global Declarations", 0);
			}

			writer.WriteLine();
			writer.Write("extern ");
			this.writeVarDefine(writer, varDefine, DefineContext.Member, false);
			writer.Write(';');
		}
	}

	private void writeModuleUsedExternalGlobalVars(StreamWriter writer, Module module)
	{
		if (module.usedVarDefines == null) return;

		var hasUsedExternGlobalVars = false;

		foreach (var varDefine in module.usedVarDefines)
		{
			if (varDefine.meToken != null) continue;
			if (varDefine.isDef()) continue;
			if (varDefine.ownModule == module) continue;
			if (varDefine.hasAttribute<ExternAttribute>()) continue; // Skip externs.

			if (!hasUsedExternGlobalVars)
			{
				hasUsedExternGlobalVars = true;

				writer.WriteLine();
				this.writeComment(writer, "Extern Globals", 0);
			}

			writer.WriteLine();
			writer.Write("extern ");
			this.writeVarDefine(writer, varDefine, DefineContext.Member, false);
			writer.Write(';');
		}

		//if (hasUsedExternGlobalVars)
		//{
		//	writer.WriteLine(); // Spacer.
		//}
	}
}

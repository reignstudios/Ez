namespace Ez;

using System;
using System.IO;

public partial class Builder_C : Builder
{
	private bool isHeader = true; // HACK: This is used to write out forward-declarations. TODO: Make a `writeFuncDefinition` function explicitly or something.
	private TypeDefine? activeGenericTypeDefine;
	private UsedGenerics? activeGenerics;
	private bool suppressGenericPathSuffix;

	private const string sourcePathName = "src";
	private const string objectPathName = "obj";

	private const string baseName = "base";

	public Builder_C(string cachePath, Module module) : base(cachePath, module)
	{}

	public Builder_C(string cachePath, Module module, Mode mode) : base(cachePath, module, mode)
	{}

	// ---

	internal static string setupPaths(string workingCachePath)
	{
		var cachePath = Path.Combine(workingCachePath, "C");
		if (!Directory.Exists(cachePath))
		{
			Directory.CreateDirectory(cachePath);
		}

		var cacheSourcePath = Path.Combine(cachePath, sourcePathName);
		if (!Directory.Exists(cacheSourcePath))
		{
			Directory.CreateDirectory(cacheSourcePath);
		}

		var cacheLibraryPath = Path.Combine(cachePath, objectPathName);
		if (!Directory.Exists(cacheLibraryPath))
		{
			Directory.CreateDirectory(cacheLibraryPath);
		}

		return cachePath;
	}

	internal static string pathToSource(string cachePath, Module module)
	{
		var fileName = module.textPath('_');
		var filePath = Path.Combine(cachePath, sourcePathName, $"{fileName}.c");
		return filePath;
	}

	internal static string pathToObject(string cachePath, Module module, CCompiler compiler)
	{
		var libName = module.textPath('_');
		var suffix = compiler == CCompiler.MSVC ? ".obj" : ".o";
		var libPath = Path.Combine(cachePath, objectPathName, libName + suffix);
		return libPath;
	}

	// ---

	protected override void writeFile(string cachePath, Module module, Mode mode)
	{
		if (mode == Mode.Shader)
		{
			this.writeShaderStages(module);
			return;
		}

		var sourcePath = pathToSource(cachePath, module);
		using var stream = new MemoryStream();
		using var headStream = new MemoryStream();

		// The text literals a file uses are only known once its functions are written, and their records go before them.
		if (this.lowering == null) this.lowering = new Lowering(this);
		this.lowering.resetTextLiterals();
		var textDefine = Compiler.ezType_Text?.getTypeDefine();
		if (textDefine != null) module.addUsedTypeDefine(textDefine);

		// Write module to output file.
		{
			using (var headWriter = new StreamWriter(headStream, leaveOpen: true))
			using (var writer = new StreamWriter(stream, leaveOpen: true))
			{
				// Write the module header.
				if (Compiler.usesThreads) headWriter.WriteLine("#define EZ_THREADS");
				if (Compiler.usesModes) headWriter.WriteLine("#define EZ_MODES");
				if (module == Compiler.mainModule) headWriter.WriteLine("#define EZ_DEFINE_FIXED_ALLOC_HEAP");
				this.writeUseExterns(headWriter, module);
				if (module.exitModules.Count != 0 || module.hasExitFinalizers) headWriter.WriteLine("#include <stdlib.h>");

				headWriter.WriteLine("#include <Ez.h>");

				this.writeModuleUsedTypes(headWriter, module); // Write type definitions.
				this.writeModuleUsedFunctions(writer, module); // Write function forward-declares.
				if (module.isShader) this.writeShaderCounts(writer, module);
				this.writeModuleUsedGlobalVars(writer, module); // Write local variables from this module.
				this.writeModuleUsedExternalGlobalVars(writer, module); // Write extern variables NOT from this module.

				// Write the module contents.
				this.isHeader = false;
				this.writeModule(writer, module, 0);
				if (module.hasExitFinalizers) this.writeExitFinalizers(writer, module);

				// Write C main function.
				if (module == Compiler.mainModule)
				{
					writer.WriteLine();
					this.writeComment(writer, "Program Entry", 0);

					foreach (var exitModule in module.exitModules)
					{
						if (exitModule == module) continue; // Defined above.
						writer.Write("\nvoid ");
						this.writeExitName(writer, exitModule);
						writer.WriteLine("(void);");
					}

					writer.WriteLine();
					// `Ez.OS.arguments()` reads what is stored here.
					writer.WriteLine("int main(int argc, char **argv) {");
					writer.WriteLine("\tEz__argc = argc;");
					writer.WriteLine("\tEz__argv = argv;");

					// Write exit calls.
					foreach (var exitModule in module.exitModules)
					{
						writer.Write("\tif (atexit(");
						this.writeExitName(writer, exitModule);
						writer.WriteLine(") != 0) return 1;");
					}
					
					// Write main call.
					writeTabs(writer, 1);
					var mainFunc = Compiler.findMainFunc();
					if (EffectAnalysis.mayFault(mainFunc))
					{
						writer.Write("if (");
						this.writeFuncName(writer, mainFunc);
						writer.WriteLine("()) return Ez__fault_report();");
					}
					else
					{
						this.writeFuncName(writer, mainFunc);
						writer.WriteLine("();");
					}

					writeTabs(writer, 1);
					writer.WriteLine("return 0;");
					writer.WriteLine("}");
				}
			}
		}
		using (var literalWriter = new StreamWriter(headStream, leaveOpen: true))
		{
			if (this.lowering.textLiterals.Count != 0)
				this.irPrinter.writeTextLiterals(literalWriter, this.lowering.textLiterals, this.lowering.textType());
		}
		headStream.Write(stream.ToArray());
		var generated = headStream.ToArray();
		if (!File.Exists(sourcePath) || !generated.AsSpan().SequenceEqual(File.ReadAllBytes(sourcePath)))
			File.WriteAllBytes(sourcePath, generated);
		else if (File.GetLastWriteTimeUtc(sourcePath) <= module.latestSourceWriteUtc)
			File.SetLastWriteTimeUtc(sourcePath, DateTime.UtcNow);
	}

	// ---

	public override void writeComment(StreamWriter writer, string comment, int tabCount)
	{
		//writer.WriteLine();
		writeTabs(writer, tabCount);
		writer.Write("/* ");
		writer.Write(comment);
		writer.Write(" */");
	}

	public override void writeStatement(StreamWriter writer, Node node, DefineContext context, int tabCount)
	{
		var isDefConstant = (node is VarDefine varDef && varDef.isDef());

		if (!isDefConstant && 
			node is not UsingDefine &&
			node is not TypeDefine)
		{
			writer.WriteLine();
			writeTabs(writer, tabCount);
		}

		this.writeNode(writer, node, context, tabCount);

		if (!isDefConstant &&
			node is not Module &&
			node is not UsingDefine &&
			node is not TypeDefine &&
			node is not FuncDefine &&
			node is not BranchAction)
		{
			writer.Write(';');
		}
	}

	// ---

	protected override void writeGenericPathSuffix(StreamWriter writer, NamedDefine named)
	{
		if (this.suppressGenericPathSuffix) return;
		if (this.activeGenericTypeDefine != null && named == this.activeGenericTypeDefine && this.activeGenerics != null)
		{
			this.writeGenericsPath(writer, this.activeGenerics);
		}
	}

	private void writeGenericsPath(StreamWriter writer, UsedGenerics? usedGenerics)
	{
		if (usedGenerics == null) return;

		foreach (var argument in usedGenerics.arguments)
		{
			writer.Write('_');
			if (argument.value != null) writer.Write(argument.value.getSuffix());
			else this.writeMangledTypePath(writer, argument.typeName!);
		}
	}
}

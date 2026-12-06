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

	// ---

	internal static string setupPaths(string workingCachePath)
	{
		var cachePath = Path.Combine(workingCachePath, "C");
		if (!Directory.Exists(cachePath))
		{
			Console.WriteLine($"Creating cache directory: '{cachePath}'");
			Directory.CreateDirectory(cachePath);
		}

		var cacheSourcePath = Path.Combine(cachePath, sourcePathName);
		if (!Directory.Exists(cacheSourcePath))
		{
			Console.WriteLine($"Creating cache directory - Source: '{cacheSourcePath}'");
			Directory.CreateDirectory(cacheSourcePath);
		}

		var cacheLibraryPath = Path.Combine(cachePath, objectPathName);
		if (!Directory.Exists(cacheLibraryPath))
		{
			Console.WriteLine($"Creating cache directory - Library: '{cacheLibraryPath}'");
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

	internal static string pathToObject(string cachePath, Module module)
	{
		var libName = module.textPath('_');
		var libPath = Path.Combine(cachePath, objectPathName, $"{libName}.o");
		return libPath;
	}

	// ---

	protected override void writeFile(string cachePath, Module module, Mode mode)
	{
		var timer = System.Diagnostics.Stopwatch.StartNew(); // TEMP: OUTPUTTIMER
		var sourcePath = pathToSource(cachePath, module);

		// Write module to output file.
		using (var stream = new FileStream(sourcePath, FileMode.Create, FileAccess.Write))
		{
			using (var writer = new StreamWriter(stream))//leaveOpen: true
			{
				reportOutputTime(module, "open output", timer); // TEMP: OUTPUTTIMER
				// Write the module header.
				this.writeUseExterns(writer, module);
				reportOutputTime(module, "extern includes", timer); // TEMP: OUTPUTTIMER

				writeEzWeakHeader(writer); // Write temporary `EzWeak` header for weak (`!`) fat-pointer implimentation.
				reportOutputTime(module, "weak header", timer); // TEMP: OUTPUTTIMER

				this.writeModuleUsedTypes(writer, module); // Write type definitions.
				reportOutputTime(module, "used types", timer); // TEMP: OUTPUTTIMER
				this.writeModuleUsedFunctions(writer, module); // Write function forward-declares.
				reportOutputTime(module, "used functions", timer); // TEMP: OUTPUTTIMER
				this.writeModuleUsedGlobalVars(writer, module); // Write local variables from this module.
				reportOutputTime(module, "local globals", timer); // TEMP: OUTPUTTIMER
				this.writeModuleUsedExternalGlobalVars(writer, module); // Write extern variables NOT from this module.
				reportOutputTime(module, "external globals", timer); // TEMP: OUTPUTTIMER

				// Write the module contents.
				this.isHeader = false;
				this.writeModule(writer, module, 0);
				reportOutputTime(module, "module contents", timer); // TEMP: OUTPUTTIMER

				// Write C main function.
				if (module == Compiler.mainModule)
				{
					var mainFunc = Compiler.findMainFunc();

					writer.WriteLine();
					this.writeComment(writer, "Application Entry", 0);

					writer.WriteLine();
					writer.WriteLine("int main(void) {");
							
					writeTabs(writer, 1);
					this.writeFuncName(writer, mainFunc);
					writer.WriteLine("();");

					writeTabs(writer, 1);
					writer.WriteLine("return 0;");
					writer.WriteLine("}");
					reportOutputTime(module, "application entry", timer); // TEMP: OUTPUTTIMER
				}
			}
		}
		reportOutputTime(module, "flush and close", timer); // TEMP: OUTPUTTIMER
	}

	// TEMP: OUTPUTTIMER
	private static void reportOutputTime(Module module, string step, System.Diagnostics.Stopwatch timer)
	{
		System.Console.WriteLine(System.FormattableString.Invariant($"- C output [{module.textPath()}] {step}: {timer.Elapsed.TotalMilliseconds:F2} ms"));
		timer.Restart();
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
			node is not UseDefine &&
			node is not TypeDefine)
		{
			writer.WriteLine();
			writeTabs(writer, tabCount);
		}

		this.writeNode(writer, node, context, tabCount);

		if (!isDefConstant &&
			node is not Module &&
			node is not UseDefine &&
			node is not TypeDefine &&
			node is not FuncDefine &&
			node is not BranchAction)
		{
			writer.Write(';');
		}
	}

	// ---

	public override void writeParentheses(StreamWriter writer, Parentheses parentheses, DefineContext context)
	{
		writer.Write('(');
		this.writeNode(writer, parentheses.node, context);
		writer.Write(')');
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

		foreach (var argTypeName in usedGenerics.typeNames)
		{
			writer.Write('_');
			this.writeMangledTypePath(writer, argTypeName);
		}
	}

	// ---

	private static bool isNil(Node node)
	{
		return TakeAction.unwrapParentheses(node) is Literal { token.kind: Token.Kind.NoneLiteral };
	}

	private void writePointerMarks(StreamWriter writer, TypeName argTypeName, int argPointerDepth, TypeName paramTypeName, int paramPointerDepth, bool allowDeref = true)
	{
		var argPointerCount = argPointerDepth;
		var paramPointerCount = paramPointerDepth;
		var pointerCountDiff = paramPointerCount - argPointerCount;

		if (pointerCountDiff > 0)
		{
			if (pointerCountDiff > 1) throw new Compiler.Error("Failed to write pointer address: Too much depth");
			writer.Write('&');
		}
		else if (pointerCountDiff < 0 && allowDeref)
		{
			for (int i = 0; i > pointerCountDiff; --i) writer.Write('*');
		}
	}

	private int getResolvedPointerDepth(Node node, DefineContext context)
	{
		var effectiveContext = context;
		if (effectiveContext == DefineContext.Function)
		{
			var isMethodReceiverMe = node is Name meName && meName.isMe && meName.define is TypeDefine;
			var isDirectIndirectParam = node is Name paramName && paramName.define is ParamDefine paramDef && paramDef.isIndirectRef();
			if (!isMethodReceiverMe && !isDirectIndirectParam)
			{
				effectiveContext = DefineContext.Member;
			}
		}

		var resolvedTypeName = node.getTypeName() is TypeName unboundResolvedTypeName ? this.getBoundTypeName(unboundResolvedTypeName) : null;
		if (resolvedTypeName != null && node.getTypeDefine() is GenericDefine)
		{
			var baseDepth = node.getPointerDepth(effectiveContext, 0);
			var rawTypeDepth = node.getTypeName()!.getPointerDepth(effectiveContext, 0);
			var bracketAdjustment = baseDepth - rawTypeDepth;
			return resolvedTypeName.getPointerDepth(effectiveContext, bracketAdjustment);
		}
		return node.getPointerDepth(effectiveContext, 0);
	}
}

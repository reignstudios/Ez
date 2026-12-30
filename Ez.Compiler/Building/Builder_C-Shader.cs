namespace Ez;

using System.Collections.Generic;

// A shader stage is written whole: its text holds every function the stage reaches, from whichever module.
// The functions are lowered here, with the names and specializations the C uses, and handed to the shader printer.
public partial class Builder_C
{
	// While a stage is collected: every function a lowered call names, by the name it is called by.
	private Dictionary<string, FuncDefine>? shaderCallees;

	// What each stage binds, for the record the program hands to an engine: `count(stage, resource)`.
	// Resource 0 to 3 are samplers, uniform buffers, storage buffers that are only read and storage textures; 4 is whether the stage exists;
	// 5 is the buffers a compute stage writes, and 6 the size of its work group.
	private void writeShaderCounts(System.IO.StreamWriter writer, Module module)
	{
		writer.WriteLine();
		writer.WriteLine($"int32_t {module.shaderCountSymbol()}(int32_t stage, int32_t resource) {{");
		for (int i = 0; i < ShaderStage.kinds.Length; ++i)
		{
			foreach (var stage in module.shaderStages)
			{
				if (stage.kind != ShaderStage.kinds[i]) continue;
				var written = stage.writtenBuffers.Count;
				var group = stage.kind == ShaderStage.compute ? ShaderStage.workGroup : 0;
				writer.WriteLine($"\tif (stage == {i}) {{ static const int32_t counts[7] = {{ {stage.textures.Count}, {stage.uniforms.Count}, {stage.buffers.Count - written}, 0, 1, {written}, {group} }}; return (resource >= 0 && resource < 7) ? counts[resource] : 0; }}");
			}
		}
		writer.WriteLine("\treturn 0;");
		writer.WriteLine("}");
		this.writeShaderInputs(writer, module);
	}

	// The inputs of the vertex stage, for the same record: `input(index, what)`. `what` 0 is the kind of number
	// (0 decimal, 1 signed, 2 unsigned, 3 bytes read as 0 to 1), 1 how many of them, 2 where the field starts in a vertex.
	// Index -1 gives how many inputs there are (`what` 0), the size of a vertex (`what` 1) and a number that stands
	// for the whole layout (`what` 2). A second function gives the name of an input.
	private void writeShaderInputs(System.IO.StreamWriter writer, Module module)
	{
		var rows = new List<string>();
		var names = new List<string>();
		int offset = 0;
		uint hash = 2166136261; // FNV-1a over the name, kind, count and offset of each input.
		foreach (var stage in module.shaderStages)
		{
			if (stage.kind != ShaderStage.vertex) continue;
			foreach (var slot in stage.inputs)
			{
				int kind = 0;
				if (slot.component.numeric == IrNumeric.Signed) kind = 1;
				else if (slot.component.numeric == IrNumeric.Unsigned) kind = 2;
				if (slot.isByteUnit) kind = 3;
				rows.Add($"{{ {kind}, {slot.count}, {offset} }}");
				names.Add(slot.name);
				foreach (var letter in $"{slot.name}:{kind}:{slot.count}:{offset};")
				{
					hash = (hash ^ letter) * 16777619;
				}
				// Every input is made of numbers of 32 bits, or is four bytes, so no field is padded.
				if (slot.isByteUnit) offset += 4;
				else offset += 4 * slot.count;
			}

			// The program fills vertices of this struct, so what is said here has to be how it is laid out.
			var define = stage.input == null ? null : this.lowering!.defineOf(stage.input.type);
			var layout = define == null ? null : MemoryLayout.tryOf(define, null);
			if (layout != null && layout.size != offset)
				throw new Compiler.Error($"The inputs of `{ShaderStage.vertex}` take {offset} bytes, but the struct that holds them takes {layout.size}: {stage.token.toError()}" + Compiler.guide("shader"));
		}

		writer.WriteLine();
		writer.WriteLine($"int32_t {module.shaderInputSymbol()}(int32_t index, int32_t what) {{");
		// Zero is the layout of a shader without inputs, and of nothing else.
		int layoutId = (int)(hash & 0x7fffffff);
		if (rows.Count == 0) layoutId = 0;
		else if (layoutId == 0) layoutId = 1;
		writer.Write($"\tstatic const int32_t inputs[{rows.Count + 1}][3] = {{ {{ {rows.Count}, {offset}, {layoutId} }}");
		foreach (var row in rows) writer.Write(", " + row);
		writer.WriteLine(" };");
		writer.WriteLine($"\tif (index < -1 || index >= {rows.Count} || what < 0 || what > 2) return 0;");
		writer.WriteLine("\treturn inputs[index + 1][what];");
		writer.WriteLine("}");

		writer.WriteLine();
		writer.WriteLine($"const char* {module.shaderInputSymbol()}Name(int32_t index) {{");
		writer.Write($"\tstatic const char* const names[{names.Count + 1}] = {{ \"\"");
		foreach (var name in names) writer.Write($", \"{name}\"");
		writer.WriteLine(" };");
		writer.WriteLine($"\tif (index < 0 || index >= {names.Count}) return names[0];");
		writer.WriteLine("\treturn names[index + 1];");
		writer.WriteLine("}");
	}

	private void writeShaderStages(Module module)
	{
		if (module.definition is not CodeScope scope) return;
		if (this.lowering == null) this.lowering = new Lowering(this);
		this.lowering.resetTextLiterals();

		module.shaderStages.Clear();
		ShaderStage? vertexStage = null;
		ShaderStage? fragmentStage = null;

		foreach (var kind in ShaderStage.kinds)
		{
			FuncDefine? entry = null;
			if (scope.funcDefines != null)
			{
				foreach (var function in scope.funcDefines)
				{
					if (function.keyToken.kind != Token.Kind.FuncKeyword || !function.nameToken.isText(kind)) continue;
					if (entry != null) throw new Compiler.Error($"A shader has one `{kind}`: {function.nameToken.toError()}");
					entry = function;
				}
			}
			if (entry == null) continue;

			var stage = this.collectShaderStage(module, scope, kind, entry);
			if (kind == ShaderStage.vertex) vertexStage = stage;
			else if (kind == ShaderStage.fragment) fragmentStage = stage;
			module.shaderStages.Add(stage);
		}

		if (module.shaderStages.Count == 0)
			throw new Compiler.Error($"A shader has a stage: a function named `{ShaderStage.vertex}`, `{ShaderStage.fragment}` or `{ShaderStage.compute}`. `{module.nameToken.toText()}` has none: {module.nameToken.toError()}");
		if (vertexStage != null && fragmentStage != null) ShaderStage.checkPair(vertexStage, fragmentStage);

		foreach (var stage in module.shaderStages) stage.text = IrPrinter_GLSL.write(stage);
	}

	private ShaderStage collectShaderStage(Module module, CodeScope scope, string kind, FuncDefine entry)
	{
		var stage = new ShaderStage(module, kind, entry.nameToken);
		if (scope.varDefines != null)
		{
			foreach (var variable in scope.varDefines)
			{
				if (variable.meToken != null || variable.isDef()) continue;
				stage.moduleGlobals.Add(((IrNames)this).pathSymbol(variable));
				stage.moduleGlobalNames.Add(variable.nameToken.toText());
			}
		}

		var previousType = this.activeGenericTypeDefine;
		var previousGenerics = this.activeGenerics;
		this.activeGenericTypeDefine = null;
		this.activeGenerics = null;
		this.shaderCallees = new Dictionary<string, FuncDefine>();
		try
		{
			if (EffectAnalysis.mayFault(entry))
				throw new Compiler.Error($"`{stage.name()}` can fault, which a shader has nowhere to report: {entry.nameToken.toError()}");
			var lowered = new Dictionary<string, IrFunction>();
			stage.entry = this.lowering!.lower(entry, LoweringMode.Body);
			lowered[stage.entry.name] = stage.entry;
			this.visitShaderFunction(stage, stage.entry, lowered, new List<string>());

			stage.check(this.lowering);
			stage.resolveInterface(entry);
			stage.checkUniformLayouts();
		}
		finally
		{
			this.shaderCallees = null;
			this.activeGenericTypeDefine = previousType;
			this.activeGenerics = previousGenerics;
		}
		return stage;
	}

	// Adds a function after every function it calls, lowering each the first time it is named.
	private void visitShaderFunction(ShaderStage stage, IrFunction function, Dictionary<string, IrFunction> lowered, List<string> path)
	{
		path.Add(function.name);

		var calls = new List<IrStatement>();
		ShaderStage.collectCalls(function.body, calls);
		foreach (var call in calls)
		{
			var symbol = call.symbol!;
			if (stage.done.Contains(symbol) || stage.externs.ContainsKey(symbol) || stage.intrinsics.ContainsKey(symbol) || stage.mapped.ContainsKey(symbol)) continue;
			if (path.Contains(symbol)) throw stage.refuse(function, call, "call a function that calls itself");
			if (!stage.callers.ContainsKey(symbol))
			{
				stage.callers[symbol] = function;
				stage.calls[symbol] = call;
			}

			if (!lowered.TryGetValue(symbol, out var callee))
			{
				var define = this.findShaderCallee(symbol);
				if (define == null) throw stage.refuse(function, call, $"call `{symbol}`, which belongs to the program's runtime");
				// A shader has nowhere to report to: a function that can fault or fail stays in the program.
				if (EffectAnalysis.mayFault(define))
					throw stage.refuse(function, call, $"call `{define.nameToken.toText()}`, which can fault");
				if (EffectAnalysis.mayFail(define))
					throw stage.refuse(function, call, $"call `{define.nameToken.toText()}`, which can fail");
				var intrinsic = ShaderStage.intrinsicOf(define);
				if (intrinsic != null)
				{
					stage.intrinsics[symbol] = intrinsic;
					continue;
				}
				if (define.hasAttribute<GLSLAttribute>())
				{
					// The shader language has this function itself: the call is written as its own.
					if (define.keyToken.kind == Token.Kind.InitKeyword && (define.ownDefine is not TypeDefine made || !made.hasAttribute<GLSLAttribute>()))
						throw new Compiler.Error($"`@GLSL` on an `init` means the type's own constructor in the shader language, so the type takes `@GLSL` with its name there as well: {define.keyToken.toError()}" + Compiler.guide("GLSL"));
					stage.mapped[symbol] = define;
					continue;
				}
				if (define.hasAttribute<CAttribute>())
				{
					if (!IrPrinter_GLSL.hasBuiltin(symbol)) throw stage.refuse(function, call, $"call the C function `{symbol}`");
					stage.externs[symbol] = define;
					continue;
				}

				this.lowerShaderCallee(symbol, define, lowered);
				if (!lowered.TryGetValue(symbol, out callee))
					throw new Compiler.Error($"The shader backend could not find the function called as `{symbol}`: {define.nameToken.toError()}");
			}
			this.visitShaderFunction(stage, callee, lowered, path);
		}

		path.RemoveAt(path.Count - 1);
		stage.functions.Add(function);
		stage.done.Add(function.name);
	}

	// An `init` is two functions: the one that provides the storage, and `__init`, which fills it.
	private FuncDefine? findShaderCallee(string symbol)
	{
		if (this.shaderCallees!.TryGetValue(symbol, out var define)) return define;
		if (symbol.EndsWith(Lowering.initSuffix) && this.shaderCallees.TryGetValue(symbol.Substring(0, symbol.Length - Lowering.initSuffix.Length), out define)) return define;
		return null;
	}

	// Lowers the function behind a name. A function of a generic type is one function for each list of arguments
	// the type is used with; the one that is meant is the one whose name it is.
	private void lowerShaderCallee(string symbol, FuncDefine define, Dictionary<string, IrFunction> lowered)
	{
		if (define.parameters != null)
		{
			foreach (var parameter in define.parameters)
			{
				if (parameter.isSpecializationParameter)
					throw new Compiler.Error($"A shader cannot yet call a function that takes a type or a `def` as a parameter: {define.nameToken.toError()}" + Compiler.guide("def"));
			}
		}

		var baseSymbol = symbol;
		if (!this.shaderCallees!.ContainsKey(symbol)) baseSymbol = symbol.Substring(0, symbol.Length - Lowering.initSuffix.Length);

		var owner = define.ownDefine as TypeDefine;
		var candidates = new List<UsedGenerics?>();
		if (owner != null && owner.isGeneric())
		{
			if (owner.usedGenerics != null)
			{
				foreach (var specialization in owner.usedGenerics) candidates.Add(specialization);
			}
		}
		else candidates.Add(null);

		var previousType = this.activeGenericTypeDefine;
		var previousGenerics = this.activeGenerics;
		try
		{
			foreach (var candidate in candidates)
			{
				this.activeGenericTypeDefine = candidate == null ? null : owner;
				this.activeGenerics = candidate;
				if (define.requirements != null && candidate != null && !define.fitsSpecialization(candidate)) continue;
				if (((IrNames)this).functionSymbol(define) != baseSymbol) continue;

				var isInit = define.keyToken.kind == Token.Kind.InitKeyword && !define.isAlias && owner != null && !owner.isMemory();
				if (isInit)
				{
					var constructor = this.lowering!.lower(define, LoweringMode.Constructor);
					var initializer = this.lowering.lower(define, LoweringMode.Initializer);
					lowered[constructor.name] = constructor;
					lowered[initializer.name] = initializer;
				}
				else
				{
					var body = this.lowering!.lower(define, LoweringMode.Body);
					lowered[body.name] = body;
				}
				return;
			}
		}
		finally
		{
			this.activeGenericTypeDefine = previousType;
			this.activeGenerics = previousGenerics;
		}
	}
}

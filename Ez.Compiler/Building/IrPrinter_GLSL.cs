namespace Ez;

using System.Collections.Generic;
using System.Globalization;
using System.IO;

// Prints one shader stage as GLSL for Vulkan. It makes no decisions about what a shader may hold: `ShaderStage` has made them.
//
// The functions are the same IR the C is printed from. A pointer parameter is the one use of a pointer the checks let through,
// and GLSL has it as a parameter that is copied in and back out (`inout`), or only in when the function never writes through it.
internal sealed class IrPrinter_GLSL
{
	private readonly ShaderStage stage;
	private IrFunction function = null!;
	private readonly List<int> breakLabels = new(); // Enclosing loops, blocks and switches, innermost last. -1 is a switch.
	private readonly List<bool> breakIsLoop = new();

	// The set a uniform block is in is fixed by SDL's GPU API for each stage.
	private const int vertexResourceSet = 0; // Textures and buffers, by the sets SDL's GPU layer reads them from.
	private const int fragmentResourceSet = 2;
	private const int computeReadSet = 0; // A compute stage: what it reads, the buffers it writes, its uniforms.
	private const int computeWriteSet = 1;
	private const int computeUniformSet = 2;
	private const int vertexUniformSet = 1;
	private const int fragmentUniformSet = 3;

	private IrPrinter_GLSL(ShaderStage stage)
	{
		this.stage = stage;
	}

	internal static string write(ShaderStage stage)
	{
		var printer = new IrPrinter_GLSL(stage);
		var writer = new StringWriter();
		writer.NewLine = "\n";
		printer.writeStage(writer);
		return writer.ToString();
	}

	// The C functions a shader may call, and what GLSL calls them.
	private static string? builtin(string cName)
	{
		switch (cName)
		{
			case "sqrtf": return "sqrt";
			case "sinf": return "sin";
			case "cosf": return "cos";
			case "tanf": return "tan";
			case "asinf": return "asin";
			case "acosf": return "acos";
			case "atanf": return "atan";
			case "atan2f": return "atan";
			case "powf": return "pow";
			case "expf": return "exp";
			case "logf": return "log";
			case "log2f": return "log2";
			case "floorf": return "floor";
			case "ceilf": return "ceil";
			case "fabsf": return "abs";
			case "fminf": return "min";
			case "fmaxf": return "max";
			default: return null;
		}
	}

	internal static bool hasBuiltin(string cName)
	{
		return builtin(cName) != null;
	}

	// ---

	private void writeStage(TextWriter writer)
	{
		var stage = this.stage;
		writer.WriteLine("#version 450");
		writer.WriteLine($"// {stage.module.textPath('.')}.{stage.kind}: written by the Ez compiler. Do not edit.");

		foreach (var type in stage.structs)
		{
			writer.WriteLine();
			writer.WriteLine($"struct {identifier(type.name!)} {{");
			foreach (var field in stage.fields[type.name!])
			{
				writer.Write('\t');
				this.writeType(writer, field.type);
				writer.WriteLine($" {identifier(field.name)};");
			}
			writer.WriteLine("};");
		}

		// A uniform is a block that holds the one variable, so the functions read it by its own name.
		var set = stage.kind == ShaderStage.vertex ? vertexUniformSet : fragmentUniformSet;
		if (stage.kind == ShaderStage.compute)
		{
			set = computeUniformSet;
			writer.WriteLine();
			writer.WriteLine($"layout(local_size_x = {ShaderStage.workGroup}, local_size_y = 1, local_size_z = 1) in;");
		}
		var binding = 0;
		foreach (var global in stage.moduleGlobals)
		{
			foreach (var uniform in stage.uniforms)
			{
				if (uniform.name != global) continue;
				writer.WriteLine();
				writer.Write($"layout(std140, set = {set}, binding = {binding++}) uniform {identifier(uniform.name)}_Block {{ ");
				this.writeType(writer, uniform.type);
				writer.WriteLine($" {identifier(uniform.name)}; }};");
			}
		}

		// Textures and buffers share a set, the textures first, each kind in the order the module declares them.
		var resourceSet = stage.kind == ShaderStage.vertex ? vertexResourceSet : fragmentResourceSet;
		var resourceBinding = 0;
		foreach (var global in stage.moduleGlobals)
		{
			foreach (var texture in stage.textures)
			{
				if (texture.name != global) continue;
				writer.WriteLine();
				writer.WriteLine($"layout(set = {resourceSet}, binding = {resourceBinding++}) uniform {this.samplerName(texture.type)} {identifier(texture.name)};");
			}
		}
		if (stage.kind == ShaderStage.compute) resourceSet = computeReadSet;
		foreach (var global in stage.moduleGlobals)
		{
			foreach (var buffer in stage.buffers)
			{
				if (buffer.name != global || stage.writtenBuffers.Contains(buffer.name)) continue;
				writer.WriteLine();
				writer.Write($"layout(std430, set = {resourceSet}, binding = {resourceBinding++}) readonly buffer {identifier(buffer.name)}_Block {{ ");
				this.writeType(writer, stage.elementOf(buffer.type));
				writer.WriteLine($" {identifier(buffer.name)}[]; }};");
			}
		}
		// The buffers a compute stage writes have a set of their own, in the order the module declares them.
		var writtenBinding = 0;
		foreach (var global in stage.moduleGlobals)
		{
			if (!stage.writtenBuffers.Contains(global)) continue;
			foreach (var buffer in stage.buffers)
			{
				if (buffer.name != global) continue;
				writer.WriteLine();
				writer.Write($"layout(std430, set = {computeWriteSet}, binding = {writtenBinding++}) buffer {identifier(buffer.name)}_Block {{ ");
				this.writeType(writer, stage.elementOf(buffer.type));
				writer.WriteLine($" {identifier(buffer.name)}[]; }};");
			}
		}

		if (stage.inputs.Count != 0 || stage.outputs.Count != 0) writer.WriteLine();
		foreach (var slot in stage.inputs) this.writeSlot(writer, slot, true);
		foreach (var slot in stage.outputs) this.writeSlot(writer, slot, false);

		foreach (var function in stage.functions)
		{
			writer.WriteLine();
			this.writeFunction(writer, function);
		}

		writer.WriteLine();
		this.writeMain(writer);
	}

	private static string identifier(string name)
	{
		// GLSL keeps every name with two underscores in a row for itself.
		while (name.Contains("__")) name = name.Replace("__", "_0_");
		return name;
	}

	private void writeType(TextWriter writer, IrType type)
	{
		switch (type.kind)
		{
			case IrTypeKind.Void: writer.Write("void"); break;
			case IrTypeKind.Pointer: this.writeType(writer, type.target!); break;
			case IrTypeKind.Struct:
				// A texture a function is handed, which the shader language takes as a parameter too.
				if (this.stage.isTexture(type)) writer.Write(this.samplerName(type));
				else writer.Write(this.structName(type));
				break;
			default: writer.Write(numberName(type)); break;
		}
	}

	private string samplerName(IrType type)
	{
		if (type.kind == IrTypeKind.Pointer) type = type.target!;
		return this.stage.isLibraryType(type, "TextureCube") ? "samplerCube" : "sampler2D";
	}

	// A struct by its own name, or by the name the shader language has for it. A vector of whole numbers is `ivec` or `uvec`.
	private string structName(IrType type)
	{
		var name = this.stage.shaderName(type);
		if (name == null) return identifier(type.name!);
		if (!name.StartsWith("vec") || this.stage.isByteVector(type)) return name;
		var component = this.stage.fields[type.name!][0].type;
		if (ShaderStage.isBool(component)) return "b" + name;
		if (component.numeric == IrNumeric.Signed) return "i" + name;
		if (component.numeric == IrNumeric.Unsigned) return "u" + name;
		return name;
	}

	// A field of a struct. A vector the shader language has names its parts `x y z w`, and a matrix numbers its columns.
	private void writeField(TextWriter writer, IrType owner, string symbol)
	{
		if (owner.kind == IrTypeKind.Pointer) owner = owner.target!;
		if (this.stage.isShaderVector(owner))
		{
			writer.Write('.');
			writer.Write(symbol.TrimStart('_'));
			return;
		}
		if (this.stage.isShaderMatrix(owner))
		{
			var columns = this.stage.fields[owner.name!];
			for (int i = 0; i < columns.Count; ++i)
			{
				if (columns[i].name == symbol) writer.Write($"[{i}]");
			}
			return;
		}
		writer.Write('.');
		writer.Write(identifier(symbol));
	}

	private static string numberName(IrType type)
	{
		if (ShaderStage.isBool(type)) return "bool";
		switch (type.numeric)
		{
			case IrNumeric.Decimal: return "float";
			case IrNumeric.Signed: return "int";
			case IrNumeric.Unsigned: return "uint";
			default: return "bool";
		}
	}

	private static string slotTypeName(ShaderSlot slot)
	{
		if (slot.parts == null) return numberName(slot.component);
		if (slot.isByteUnit) return "vec4";
		var prefix = "vec";
		if (slot.component.numeric == IrNumeric.Signed) prefix = "ivec";
		else if (slot.component.numeric == IrNumeric.Unsigned) prefix = "uvec";
		return prefix + slot.count.ToString(CultureInfo.InvariantCulture);
	}

	// --- Inputs and outputs

	private static string slotName(ShaderSlot slot, bool isInput)
	{
		if (slot.isPosition) return isInput ? "gl_FragCoord" : "gl_Position";
		if (slot.name == "") return "out_value";
		return (isInput ? "in_" : "out_") + identifier(slot.name);
	}

	private void writeSlot(TextWriter writer, ShaderSlot slot, bool isInput)
	{
		if (slot.isPosition) return;
		writer.Write($"layout(location = {slot.location}) ");
		// A whole number is not blended between the corners of a triangle.
		var isBetweenStages = isInput == (this.stage.kind == ShaderStage.fragment);
		if (isBetweenStages && slot.component.numeric != IrNumeric.Decimal) writer.Write("flat ");
		writer.WriteLine($"{(isInput ? "in" : "out")} {slotTypeName(slot)} {slotName(slot, isInput)};");
	}

	private const string components = "xyzw";

	// `main` fills the struct of inputs, calls the stage, and spreads its result over the outputs.
	private void writeMain(TextWriter writer)
	{
		var stage = this.stage;
		writer.WriteLine("void main() {");

		// A stage that writes its depth somewhere has the triangle's wherever it does not.
		if (stage.writesDepth) writer.WriteLine("\tgl_FragDepth = gl_FragCoord.z;");
		if (stage.kind == ShaderStage.compute)
		{
			if (stage.workIndex == null) writer.WriteLine($"\t{identifier(stage.entry.name)}();");
			else
			{
				writer.Write('\t');
				this.writeType(writer, stage.workIndex.type);
				writer.WriteLine(" ez_index;");
				writer.WriteLine("\tez_index._x = int(gl_GlobalInvocationID.x);");
				writer.WriteLine("\tez_index._y = int(gl_GlobalInvocationID.y);");
				writer.WriteLine("\tez_index._z = int(gl_GlobalInvocationID.z);");
				writer.WriteLine($"\t{identifier(stage.entry.name)}(ez_index);");
			}
			writer.WriteLine("}");
			return;
		}

		if (stage.input != null)
		{
			writer.Write('\t');
			this.writeType(writer, stage.input.type);
			writer.WriteLine(" ez_in;");
			foreach (var slot in stage.inputs)
			{
				var source = slotName(slot, true);
				writer.Write($"\tez_in._{identifier(slot.name)} = ");
				if (slot.parts == null || this.stage.shaderName(slot.type) != null) writer.Write(source);
				else
				{
					this.writeType(writer, slot.type);
					writer.Write('(');
					for (int i = 0; i < slot.count; ++i)
					{
						if (i != 0) writer.Write(", ");
						writer.Write($"{source}.{components[i]}");
					}
					writer.Write(')');
				}
				writer.WriteLine(';');
			}
		}

		if (stage.index != null)
		{
			writer.Write('\t');
			this.writeType(writer, stage.index.type);
			writer.WriteLine(" ez_index;");
			writer.WriteLine("\tez_index._vertex = gl_VertexIndex;");
			writer.WriteLine("\tez_index._instance = gl_InstanceIndex;");
		}

		writer.Write('\t');
		this.writeType(writer, stage.result!);
		writer.WriteLine(" ez_out;");

		writer.Write('\t');
		var returnsValue = stage.entry.returnType.kind != IrTypeKind.Void;
		if (returnsValue) writer.Write("ez_out = ");
		writer.Write(identifier(stage.entry.name));
		writer.Write('(');
		for (int i = 0; i < stage.entry.parameters.Count; ++i)
		{
			if (i != 0) writer.Write(", ");
			var parameter = stage.entry.parameters[i];
			if (parameter == stage.index) writer.Write("ez_index");
			else writer.Write(parameter.type.kind == IrTypeKind.Pointer ? "ez_out" : "ez_in");
		}
		writer.WriteLine(");");

		foreach (var slot in stage.outputs)
		{
			var source = slot.name == "" ? "ez_out" : $"ez_out._{identifier(slot.name)}";
			writer.Write($"\t{slotName(slot, false)} = ");
			if (slot.parts == null || this.stage.shaderName(slot.type) != null) writer.Write(source);
			else
			{
				writer.Write(slotTypeName(slot));
				writer.Write('(');
				for (int i = 0; i < slot.count; ++i)
				{
					if (i != 0) writer.Write(", ");
					writer.Write($"{source}.{identifier(slot.parts[i].name)}");
				}
				writer.Write(')');
			}
			writer.WriteLine(';');
		}

		writer.WriteLine('}');
	}

	// --- Functions

	private readonly Dictionary<IrLocal, IrPlace> heldTextures = new(); // In the function that is written: what each held texture stands for.

	private void writeFunction(TextWriter writer, IrFunction function)
	{
		this.function = function;
		this.breakLabels.Clear();
		this.breakIsLoop.Clear();
		var written = this.stage.writes[function.name];

		this.writeType(writer, function.returnType);
		writer.Write($" {identifier(function.name)}(");
		for (int i = 0; i < function.parameters.Count; ++i)
		{
			var parameter = function.parameters[i];
			if (i != 0) writer.Write(", ");
			if (parameter.type.kind == IrTypeKind.Pointer && written[i]) writer.Write("inout ");
			this.writeType(writer, parameter.type);
			writer.Write($" {identifier(parameter.name)}");
		}
		writer.WriteLine(") {");

		this.heldTextures.Clear();
		foreach (var local in function.locals)
		{
			if (ShaderStage.isHeldTexture(this.stage, local)) continue;
			writer.Write('\t');
			this.writeType(writer, local.type);
			writer.WriteLine($" {identifier(local.name)};");
		}
		this.writeBody(writer, function.body, 1);
		writer.WriteLine('}');
	}

	private void writeBody(TextWriter writer, List<IrStatement> body, int tabCount)
	{
		foreach (var statement in body) this.writeStatement(writer, statement, tabCount);
	}

	private static void writeTabs(TextWriter writer, int tabCount)
	{
		for (int i = 0; i < tabCount; ++i) writer.Write('\t');
	}

	private static bool leavesTo(List<IrStatement>? body, int label)
	{
		if (body == null) return false;
		foreach (var statement in body)
		{
			if (statement.kind == IrStatementKind.Break && statement.label == label) return true;
			if (leavesTo(statement.body, label) || leavesTo(statement.elseBody, label)) return true;
			if (statement.cases != null)
			{
				foreach (var switchCase in statement.cases)
				{
					if (leavesTo(switchCase.body, label)) return true;
				}
			}
		}
		return false;
	}

	private void enter(int label, bool isLoop)
	{
		this.breakLabels.Add(label);
		this.breakIsLoop.Add(isLoop);
	}

	private void leave()
	{
		this.breakLabels.RemoveAt(this.breakLabels.Count - 1);
		this.breakIsLoop.RemoveAt(this.breakIsLoop.Count - 1);
	}

	private void writeStatement(TextWriter writer, IrStatement statement, int tabCount)
	{
		writeTabs(writer, tabCount);
		switch (statement.kind)
		{
			case IrStatementKind.Assign:
				// A texture the compiler holds for a moment is the texture itself: nothing is written for it.
				if (statement.place!.kind == IrPlaceKind.Local && ShaderStage.isHeldTexture(this.stage, statement.place.local!))
				{
					if (statement.value!.kind != IrValueKind.Read) throw this.stage.refuse(this.function, statement, "keep a texture in a local, a field or a result");
					this.heldTextures[statement.place.local!] = statement.value.place!;
					writer.WriteLine();
					break;
				}
				this.writePlace(writer, statement.place!);
				writer.Write(" = ");
				this.writeValue(writer, statement.value!, false);
				writer.WriteLine(';');
				break;

			case IrStatementKind.Call:
				var symbol = statement.symbol!;
				if (this.stage.mapped.TryGetValue(symbol, out var mappedDefine))
				{
					this.writeMapped(writer, statement, mappedDefine, tabCount);
					break;
				}
				if (this.stage.intrinsics.TryGetValue(symbol, out var intrinsic))
				{
					this.writeIntrinsic(writer, statement, intrinsic);
					break;
				}
				if (statement.place != null)
				{
					this.writePlace(writer, statement.place);
					writer.Write(" = ");
				}
				writer.Write(this.stage.externs.ContainsKey(symbol) ? builtin(symbol)! : identifier(symbol));
				writer.Write('(');
				for (int i = 0; i < statement.arguments!.Length; ++i)
				{
					if (i != 0) writer.Write(", ");
					this.writeArgument(writer, statement.arguments[i]);
				}
				writer.WriteLine(");");
				break;

			case IrStatementKind.If:
				writer.Write("if (");
				this.writeValue(writer, statement.value!, false);
				writer.WriteLine(") {");
				this.writeBody(writer, statement.body!, tabCount + 1);
				writeTabs(writer, tabCount);
				if (statement.elseBody != null)
				{
					writer.WriteLine("} else {");
					this.writeBody(writer, statement.elseBody, tabCount + 1);
					writeTabs(writer, tabCount);
				}
				writer.WriteLine('}');
				break;

			case IrStatementKind.Switch:
				writer.Write("switch (");
				this.writeValue(writer, statement.value!, false);
				writer.WriteLine(") {");
				this.enter(-1, false);
				foreach (var switchCase in statement.cases!)
				{
					for (int i = 0; i < switchCase.values.Length; ++i)
					{
						writeTabs(writer, tabCount + 1);
						writer.Write("case ");
						this.writeValue(writer, switchCase.values[i], false);
						writer.WriteLine(i + 1 == switchCase.values.Length ? ": {" : ":");
					}
					this.writeBody(writer, switchCase.body, tabCount + 2);
					writeTabs(writer, tabCount + 2);
					writer.WriteLine("break;");
					writeTabs(writer, tabCount + 1);
					writer.WriteLine('}');
				}
				if (statement.elseBody != null)
				{
					writeTabs(writer, tabCount + 1);
					writer.WriteLine("default: {");
					this.writeBody(writer, statement.elseBody, tabCount + 2);
					writeTabs(writer, tabCount + 2);
					writer.WriteLine("break;");
					writeTabs(writer, tabCount + 1);
					writer.WriteLine('}');
				}
				else
				{
					writeTabs(writer, tabCount + 1);
					writer.WriteLine("default: break;");
				}
				this.leave();
				writeTabs(writer, tabCount);
				writer.WriteLine('}');
				break;

			case IrStatementKind.Loop:
				writer.WriteLine("while (true) {");
				this.enter(statement.label, true);
				this.writeBody(writer, statement.body!, tabCount + 1);
				this.leave();
				writeTabs(writer, tabCount);
				writer.WriteLine('}');
				break;

			case IrStatementKind.Block:
				// GLSL has no jump. A block that is left early is a loop that runs once.
				if (leavesTo(statement.body, statement.label))
				{
					writer.WriteLine("do {");
					this.enter(statement.label, false);
					this.writeBody(writer, statement.body!, tabCount + 1);
					this.leave();
					writeTabs(writer, tabCount);
					writer.WriteLine("} while (false);");
				}
				else
				{
					writer.WriteLine('{');
					this.writeBody(writer, statement.body!, tabCount + 1);
					writeTabs(writer, tabCount);
					writer.WriteLine('}');
				}
				break;

			case IrStatementKind.Break:
				if (this.breakLabels.Count == 0 || this.breakLabels[this.breakLabels.Count - 1] != statement.label)
					throw this.stage.refuse(this.function, statement, "leave an outer loop from inside an inner one");
				writer.WriteLine("break;");
				break;

			case IrStatementKind.Continue:
				// The next round of the loop: not of a block that was written as a loop that runs once.
				for (int i = this.breakLabels.Count - 1; i >= 0; --i)
				{
					if (this.breakLabels[i] == -1) continue;
					if (!this.breakIsLoop[i]) throw this.stage.refuse(this.function, statement, "start the next round of a loop from inside this block");
					break;
				}
				writer.WriteLine("continue;");
				break;

			case IrStatementKind.Return:
				writer.Write("return");
				if (statement.value != null)
				{
					writer.Write(' ');
					this.writeValue(writer, statement.value, false);
				}
				writer.WriteLine(';');
				break;

			default: throw this.stage.refuse(this.function, statement, "hold this statement");
		}
	}

	// What a pointer parameter is handed is the value itself: GLSL copies it in, and back out when the function writes it.
	// `buffer.get(index)` is an element of the block, and `texture.sample(at)` is the shader language's own `texture`.
	// The receiver is the first argument. A struct result is written through the last one.
	private void writeIntrinsic(TextWriter writer, IrStatement statement, string intrinsic)
	{
		if (intrinsic == ShaderStage.discard)
		{
			writer.WriteLine("discard;");
			return;
		}
		var arguments = statement.arguments!;
		if (intrinsic == ShaderStage.writeDepth)
		{
			if (arguments.Length < 1) throw this.stage.refuse(this.function, statement, "call `GPU.writeDepth` without a depth");
			writer.Write("gl_FragDepth = ");
			this.writeValue(writer, arguments[0], false);
			writer.WriteLine(";");
			return;
		}
		if (intrinsic == ShaderStage.pixel)
		{
			var place = statement.place;
			if (place == null && arguments.Length != 0 && arguments[arguments.Length - 1].kind == IrValueKind.AddressOf) place = arguments[arguments.Length - 1].place;
			if (place == null) throw this.stage.refuse(this.function, statement, "call `GPU.pixel` without using what it gives");
			this.writePlace(writer, place);
			writer.WriteLine(" = gl_FragCoord.xy;");
			return;
		}
		var isSample = intrinsic == ShaderStage.textureSample || intrinsic == ShaderStage.textureSampleLevel;
		var hasLevel = intrinsic == ShaderStage.textureSampleLevel;
		var receiver = arguments[0].kind == IrValueKind.AddressOf ? arguments[0].place : null;

		// A texture is also read through a parameter: the function was handed a variable of the stage's module.
		if (isSample && arguments.Length >= 2 && arguments[0].kind == IrValueKind.Read)
		{
			var handed = arguments[0].place!;
			if (handed.kind == IrPlaceKind.Local && this.function.parameters.IndexOf(handed.local!) >= 0) receiver = handed;
		}
		if (receiver == null || (receiver.kind != IrPlaceKind.Global && receiver.kind != IrPlaceKind.Local) || arguments.Length < 2)
			throw this.stage.refuse(this.function, statement, $"call `{intrinsic}` on anything but a variable of its own module, or for `sample` a texture the function was handed");
		var receiverName = receiver.kind == IrPlaceKind.Local ? identifier(receiver.local!.name) : identifier(receiver.symbol!);
		if (receiver.kind == IrPlaceKind.Local && !isSample)
			throw this.stage.refuse(this.function, statement, $"call `{intrinsic}` on anything but a variable of its own module");

		if (intrinsic == ShaderStage.bufferSet)
		{
			if (arguments.Length < 3) throw this.stage.refuse(this.function, statement, "call `set` without a record");
			writer.Write($"{receiverName}[");
			this.writeValue(writer, arguments[1], false);
			writer.Write("] = ");
			if (arguments[2].kind == IrValueKind.AddressOf) this.writePlace(writer, arguments[2].place!);
			else this.writeValue(writer, arguments[2], false);
			writer.WriteLine(";");
			return;
		}

		if (intrinsic == ShaderStage.counterAdd)
		{
			// `atomicAdd` gives what the count held before, which the stage may leave unused.
			if (arguments.Length < 3) throw this.stage.refuse(this.function, statement, "call `add` without an amount");
			if (statement.place != null)
			{
				this.writePlace(writer, statement.place);
				writer.Write(" = ");
			}
			writer.Write($"atomicAdd({receiverName}[");
			this.writeValue(writer, arguments[1], false);
			writer.Write("], ");
			this.writeValue(writer, arguments[2], false);
			writer.WriteLine(");");
			return;
		}

		var result = statement.place;
		if (result == null && arguments[arguments.Length - 1].kind == IrValueKind.AddressOf) result = arguments[arguments.Length - 1].place;
		if (result == null) throw this.stage.refuse(this.function, statement, $"call `{intrinsic}` without using what it gives");

		if (intrinsic == ShaderStage.bufferGet)
		{
			this.writePlace(writer, result);
			writer.Write($" = {receiverName}[");
			this.writeValue(writer, arguments[1], false);
			writer.WriteLine("];");
			return;
		}

		if (this.stage.shaderName(arguments[1].type) != null && this.stage.shaderName(result.type) != null)
		{
			this.writePlace(writer, result);
			writer.Write(hasLevel ? $" = textureLod({receiverName}, " : $" = texture({receiverName}, ");
			this.writeValue(writer, arguments[1], false);
			if (hasLevel)
			{
				if (arguments.Length < 3) throw this.stage.refuse(this.function, statement, "call `sampleLevel` without a level");
				writer.Write(", ");
				this.writeValue(writer, arguments[2], false);
			}
			writer.WriteLine(");");
			return;
		}
		if (hasLevel) throw this.stage.refuse(this.function, statement, "call `sampleLevel` with anything but a vector of the shader language");
		writer.Write($"{{ vec4 ez_sample = texture({receiverName}, vec2((");
		this.writeValue(writer, arguments[1], false);
		writer.Write(")._x, (");
		this.writeValue(writer, arguments[1], false);
		writer.Write(")._y)); ");
		this.writePlace(writer, result);
		writer.Write(" = ");
		this.writeType(writer, result.type);
		writer.WriteLine("(ez_sample.x, ez_sample.y, ez_sample.z, ez_sample.w); }");
	}

	// A call of a function the shader language has itself (`@GLSL("dot")`): its own function, operator or constructor.
	private void writeMapped(TextWriter writer, IrStatement statement, FuncDefine define, int tabCount)
	{
		var name = define.getAttribute<GLSLAttribute>()!.name().Trim('"');
		var arguments = statement.arguments!;
		ShaderStage.mappedShape(define, statement.symbol!, arguments.Length, out var fills, out var hasResultPlace);

		var first = fills ? 1 : 0;
		var last = hasResultPlace ? arguments.Length - 1 : arguments.Length;
		var isOperator = !char.IsLetter(name[0]);

		if (ShaderStage.isCompound(name))
		{
			// `a += b`, and the changed value is also what the operator gives.
			this.writeArgument(writer, arguments[0]);
			writer.Write($" {name} ");
			this.writeValue(writer, arguments[1], true);
			writer.WriteLine(";");
			if (!hasResultPlace && statement.place == null) return;
			writeTabs(writer, tabCount);
			if (hasResultPlace) this.writeArgument(writer, arguments[arguments.Length - 1]);
			else this.writePlace(writer, statement.place!);
			writer.Write(" = ");
			this.writeArgument(writer, arguments[0]);
			writer.WriteLine(";");
			return;
		}

		IrType? resultType = null;
		if (fills)
		{
			this.writeArgument(writer, arguments[0]);
			resultType = arguments[0].type;
			writer.Write(" = ");
		}
		else if (hasResultPlace)
		{
			this.writeArgument(writer, arguments[arguments.Length - 1]);
			resultType = arguments[arguments.Length - 1].type;
			writer.Write(" = ");
		}
		else if (statement.place != null)
		{
			this.writePlace(writer, statement.place);
			resultType = statement.place.type;
			writer.Write(" = ");
		}

		if (define.keyToken.kind == Token.Kind.InitKeyword)
		{
			// The type's own constructor. Parts of one vector, in any order, are a swizzle of it.
			if (resultType == null) throw this.stage.refuse(this.function, statement, "make a value without using it");
			if (resultType.kind == IrTypeKind.Pointer) resultType = resultType.target!;
			var swizzle = this.swizzleOf(arguments, first, last);
			if (swizzle != null) writer.Write(swizzle);
			else
			{
				writer.Write(this.structName(resultType));
				this.writeArguments(writer, arguments, first, last);
			}
		}
		else if (isOperator && last - first == 1)
		{
			writer.Write(name);
			this.writeValue(writer, this.valueOf(arguments[first]), true);
		}
		else if (isOperator)
		{
			this.writeValue(writer, this.valueOf(arguments[first]), true);
			writer.Write($" {name} ");
			this.writeValue(writer, this.valueOf(arguments[first + 1]), true);
		}
		else
		{
			writer.Write(name);
			this.writeArguments(writer, arguments, first, last);
		}
		writer.WriteLine(";");
	}

	// An argument as a value: what is behind the address, where an address is handed.
	private IrValue valueOf(IrValue argument)
	{
		if (argument.type.kind == IrTypeKind.Pointer && argument.kind == IrValueKind.AddressOf) return IrValue.read(argument.place!);
		return argument;
	}

	private void writeArguments(TextWriter writer, IrValue[] arguments, int first, int last)
	{
		writer.Write('(');
		for (int i = first; i < last; ++i)
		{
			if (i != first) writer.Write(", ");
			this.writeArgument(writer, arguments[i]);
		}
		writer.Write(')');
	}

	// `v.zy` when every argument is one part of the same vector, else null.
	private string? swizzleOf(IrValue[] arguments, int first, int last)
	{
		if (last - first < 2) return null;
		string? owner = null;
		var letters = "";
		for (int i = first; i < last; ++i)
		{
			var argument = arguments[i];
			if (argument.kind != IrValueKind.Read || argument.place!.kind != IrPlaceKind.Field) return null;
			var parent = argument.place.parent!;
			if (!this.stage.isShaderVector(parent.type)) return null;
			var text = new StringWriter();
			this.writePlace(text, parent);
			if (owner != null && owner != text.ToString()) return null;
			owner = text.ToString();
			letters += argument.place.symbol!.TrimStart('_');
		}
		return owner + "." + letters;
	}

	private void writeArgument(TextWriter writer, IrValue argument)
	{
		if (argument.type.kind == IrTypeKind.Pointer && argument.kind == IrValueKind.AddressOf) this.writePlace(writer, argument.place!);
		else this.writeValue(writer, argument, false);
	}

	private void writePlace(TextWriter writer, IrPlace place)
	{
		switch (place.kind)
		{
			case IrPlaceKind.Local:
				if (this.heldTextures.TryGetValue(place.local!, out var heldTexture)) this.writePlace(writer, heldTexture);
				else writer.Write(identifier(place.local!.name));
				break;
			case IrPlaceKind.Global: writer.Write(identifier(place.symbol!)); break;

			case IrPlaceKind.Field:
				this.writePlace(writer, place.parent!);
				this.writeField(writer, place.parent!.type, place.symbol!);
				break;

			case IrPlaceKind.Target:
				// Behind a pointer parameter is the parameter; behind the address of a place is the place.
				if (place.value!.kind == IrValueKind.AddressOf) this.writePlace(writer, place.value.place!);
				else this.writePlace(writer, place.value.place!);
				break;

			default: throw this.stage.refuse(this.function, null, "index through a pointer");
		}
	}

	private void writeValue(TextWriter writer, IrValue value, bool nested)
	{
		switch (value.kind)
		{
			case IrValueKind.Integer:
				var negative = nested && value.integer.Sign < 0;
				if (negative) writer.Write('(');
				writer.Write(value.integer.ToString(CultureInfo.InvariantCulture));
				if (value.type.numeric == IrNumeric.Unsigned) writer.Write('u');
				if (negative) writer.Write(')');
				break;

			case IrValueKind.Decimal:
				var spelling = value.text!;
				var isNegative = nested && spelling.StartsWith("-");
				if (isNegative) writer.Write('(');
				writer.Write(spelling);
				if (!spelling.Contains('.') && !spelling.Contains('e') && !spelling.Contains('E')) writer.Write(".0");
				if (isNegative) writer.Write(')');
				break;

			case IrValueKind.Bool: writer.Write(value.integer.IsZero ? "false" : "true"); break;
			case IrValueKind.Read: this.writePlace(writer, value.place!); break;

			case IrValueKind.Unary:
				if (nested) writer.Write('(');
				writer.Write(value.unaryOp == IrUnaryOp.Negate ? '-' : '!');
				this.writeValue(writer, value.a!, true);
				if (nested) writer.Write(')');
				break;

			case IrValueKind.Binary:
				// A truth that is compared with 0 or 1, as the parts of an `or` are when a later part needs
				// statements: the shader language compares no `bool` with a number, so it is the truth itself, or not it.
				if ((value.binaryOp == IrBinaryOp.NotEqual || value.binaryOp == IrBinaryOp.Equal) && value.b!.kind == IrValueKind.Integer && ShaderStage.isBool(value.a!.type))
				{
					var same = (value.binaryOp == IrBinaryOp.NotEqual) == value.b.integer.IsZero;
					if (same) this.writeValue(writer, value.a, nested);
					else
					{
						writer.Write('!');
						this.writeValue(writer, value.a, true);
					}
					break;
				}
				if (nested) writer.Write('(');
				this.writeValue(writer, value.a!, true);
				writer.Write(' ');
				writer.Write(binarySymbol(value.binaryOp));
				writer.Write(' ');
				this.writeValue(writer, value.b!, true);
				if (nested) writer.Write(')');
				break;

			case IrValueKind.Cast:
				writer.Write(numberName(value.type));
				writer.Write('(');
				this.writeValue(writer, value.a!, false);
				writer.Write(')');
				break;

			// Checked by the stage: both types are the same vector here.
			case IrValueKind.Reinterpret:
				this.writeValue(writer, value.a!, nested);
				break;

			default: throw this.stage.refuse(this.function, null, "hold this value");
		}
	}

	private static string binarySymbol(IrBinaryOp op)
	{
		switch (op)
		{
			case IrBinaryOp.And: return "&&";
			case IrBinaryOp.Or: return "||";
			default: return IrDump.binaryName(op);
		}
	}
}

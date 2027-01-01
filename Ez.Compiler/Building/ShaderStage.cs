namespace Ez;

using System.Collections.Generic;

// One input or output of a stage: a number or a vector, at a location or as what the pipeline itself reads.
internal sealed class ShaderSlot
{
	internal string name = ""; // The field it is read from or written to. Empty when the stage's result is the value itself.
	internal IrType type = IrType.voidType; // The field's type: a number, or a vector struct.
	internal IrType component = IrType.voidType; // The number, or the number a vector is made of.
	internal List<IrLocal>? parts; // The fields of a vector, in order; null for a number.
	internal int location; // -1 for the position.
	internal bool isPosition => this.location == -1;
	internal bool isByteUnit; // An `RGBA`: four bytes in the vertex, read by the stage as four numbers from 0 to 1.

	internal int count => this.parts == null ? 1 : this.parts.Count;
}

// What one stage of a shader module reaches, in the order a shader language wants it: each thing after what it uses.
// It holds no decision about how a shader language spells anything.
internal sealed class ShaderStage
{
	internal const string vertex = "vert";
	internal const string fragment = "frag";
	internal const string compute = "comp";
	internal static readonly string[] kinds = { vertex, fragment, compute };
	internal const int workGroup = 64; // How many items one group of a compute stage runs for.
	internal const string positionField = "position";

	internal Module module;
	internal string kind;
	internal Token token; // The stage function's name.
	internal IrFunction entry = null!;
	internal List<IrFunction> functions = new(); // Each after the functions it calls; the entry last.
	internal HashSet<string> done = new();
	internal Dictionary<string, IrFunction> callers = new(); // For each function but the entry: the first function found to call it,
	internal Dictionary<string, IrStatement> calls = new(); // and the call.
	internal Dictionary<string, FuncDefine> externs = new(); // C functions called, by the name they are called by.
	internal Dictionary<string, bool[]> writes = new(); // For each function: which of its pointer parameters it writes through.
	internal List<IrType> structs = new(); // Each after the structs its fields are.
	internal Dictionary<string, List<IrLocal>> fields = new();
	internal List<IrLocal> uniforms = new(); // The module variables the stage reads, in the order the module declares them.
	internal List<string> moduleGlobals = new(); // Every variable of the module, by symbol, in declaration order.
	internal List<string> moduleGlobalNames = new(); // The same variables, as the module names them.

	internal IrLocal? input; // The parameter that holds the inputs.
	internal IrType? result; // What the stage gives back.
	internal bool resultIsValue; // The result is one number or vector, not a struct of them.
	internal List<IrLocal> buffers = new(); // The `GPU.Buffer<T>` variables the stage reads, and
	internal List<IrLocal> textures = new(); // the `GPU.Texture2D` and `GPU.TextureCube` ones, each in the order the module declares them.
	internal Dictionary<string, string> intrinsics = new(); // Library functions the shader language has its own form for, by the name they are called by.
	internal Dictionary<string, FuncDefine> mapped = new(); // Functions the shader language has itself (`@GLSL`), by the name they are called by.
	private readonly Dictionary<string, string?> shaderNames = new();

	// What the shader language calls a struct it has itself (`@GLSL("vec3")` on the type), or null.
	internal string? shaderName(IrType type)
	{
		if (type.kind == IrTypeKind.Pointer) type = type.target!;
		if (type.kind != IrTypeKind.Struct || type.name == null) return null;
		if (this.shaderNames.TryGetValue(type.name, out var known)) return known;
		var attribute = this.lowering.defineOf(type)?.getAttribute<GLSLAttribute>();
		string? name = attribute == null ? null : attribute.name().Trim('"');
		this.shaderNames[type.name] = name;
		return name;
	}

	internal bool isShaderVector(IrType type)
	{
		var name = this.shaderName(type);
		return name != null && name.StartsWith("vec");
	}

	internal bool isShaderMatrix(IrType type)
	{
		var name = this.shaderName(type);
		return name != null && name.StartsWith("mat");
	}

	// A mapped call's arguments: whether the first is the value an `init` fills, and whether the last is where the result goes.
	internal static void mappedShape(FuncDefine define, string symbol, int argumentCount, out bool fills, out bool hasResultPlace)
	{
		var declared = define.parameters == null ? 0 : define.parameters.Length;
		var isInit = define.keyToken.kind == Token.Kind.InitKeyword;
		fills = isInit && symbol.EndsWith(Lowering.initSuffix);
		var expected = declared;
		if (fills || (!isInit && define.meToken != null)) expected += 1;
		hasResultPlace = argumentCount == expected + 1;
	}

	// `@GLSL("+=")`: an operator that changes its receiver.
	internal static bool isCompound(string name)
	{
		return name.Length == 2 && name[1] == '=' && !char.IsLetter(name[0]) && name[0] != '=' && name[0] != '!' && name[0] != '<' && name[0] != '>';
	}

	internal List<string> writtenBuffers = new(); // Of the buffers: the ones a compute stage also writes, by symbol.
	internal IrLocal? workIndex; // The `GPU.WorkIndex` parameter of a compute stage, when it has one.
	internal const string bufferSet = "set";
	internal const string bufferGet = "get";
	internal const string counterAdd = "add"; // `GPU.Counters.add`: an add that many work items may do at once.
	internal const string textureSample = "sample";
	internal const string textureSampleLevel = "sampleLevel"; // The same at a level the stage names.

	// A function of `Ez.GPU` that a stage does not call as a function: reading a buffer, sampling a texture.
	internal const string discard = "discard";
	internal const string writeDepth = "writeDepth"; // `GPU.writeDepth(depth)`: the depth of the pixel, in place of the triangle's.
	internal bool writesDepth; // Whether the stage calls it anywhere.
	internal const string pixel = "pixel"; // `GPU.pixel()`: where on the screen the pixel of a fragment stage is.

	internal static string? intrinsicOf(FuncDefine define)
	{
		// `GPU.discard()`: a function of the module itself.
		if (define.meToken == null && define.nameToken.isText(discard) && define.ownModule is Module { } gpu && gpu.nameToken.isText("GPU") && gpu.ownModule == Compiler.ezModule && define.ownDefine is not TypeDefine)
			return discard;
		if (define.meToken == null && define.nameToken.isText(writeDepth) && define.ownModule is Module { } depthHome && depthHome.nameToken.isText("GPU") && depthHome.ownModule == Compiler.ezModule && define.ownDefine is not TypeDefine)
			return writeDepth;
		if (define.meToken == null && define.nameToken.isText(pixel) && define.ownModule is Module { } pixelHome && pixelHome.nameToken.isText("GPU") && pixelHome.ownModule == Compiler.ezModule && define.ownDefine is not TypeDefine)
			return pixel;
		if (define.ownDefine is not TypeDefine owner) return null;
		var home = owner.ownModule;
		if (home == null || !home.nameToken.isText("GPU") || home.ownModule != Compiler.ezModule) return null;
		if (owner.nameToken.isText("Buffer") && define.nameToken.isText(bufferGet)) return bufferGet;
		if (owner.nameToken.isText("Buffer") && define.nameToken.isText(bufferSet)) return bufferSet;
		if (owner.nameToken.isText("Counters") && define.nameToken.isText(bufferGet)) return bufferGet;
		if (owner.nameToken.isText("Counters") && define.nameToken.isText(bufferSet)) return bufferSet;
		if (owner.nameToken.isText("Counters") && define.nameToken.isText(counterAdd)) return counterAdd;
		if ((owner.nameToken.isText("Texture2D") || owner.nameToken.isText("TextureCube")) && define.nameToken.isText(textureSample)) return textureSample;
		if ((owner.nameToken.isText("Texture2D") || owner.nameToken.isText("TextureCube")) && define.nameToken.isText(textureSampleLevel)) return textureSampleLevel;
		return null;
	}

	// What a buffer holds: the type its `items` point at.
	internal IrType elementOf(IrType buffer)
	{
		return this.lowering.structFields(buffer)![0].type.target!;
	}

	internal IrLocal? index; // The `GPU.VertexIndex` parameter of a vertex stage, when it has one.
	internal List<ShaderSlot> inputs = new();
	internal List<ShaderSlot> outputs = new();

	internal string text = ""; // The stage as the shader language writes it.
	internal string fileName => this.module.textPath('.') + "." + this.kind;

	private Lowering lowering = null!;

	internal ShaderStage(Module module, string kind, Token token)
	{
		this.module = module;
		this.kind = kind;
		this.token = token;
	}

	internal string name()
	{
		return $"{this.module.nameToken.toText()}.{this.kind}";
	}

	// The error for something a shader cannot hold, with where the stage reaches it.
	internal Compiler.Error refuse(IrFunction function, IrStatement? statement, string what)
	{
		var where = statement?.token ?? function.token;
		var place = where != null ? position(where.Value) : $"`{function.name}`";

		// Outside the stage itself, the way there says more than the place: the calls that lead to it, outermost last.
		var current = function;
		while (this.callers.TryGetValue(current.name, out var caller))
		{
			var call = this.calls[current.name].token ?? caller.token;
			if (call != null) place += $", called at {position(call.Value)}";
			current = caller;
		}
		return new Compiler.Error($"A shader cannot {what}. `{this.name()}` reaches it at {place}");
	}

	private static string position(Token token)
	{
		var file = token.source is SourceFile sourceFile ? $" in '{sourceFile.name}'" : "";
		return $"line {token.line}{file}";
	}

	// A variable of the module, as the module names it.
	private string globalName(string symbol)
	{
		var index = this.moduleGlobals.IndexOf(symbol);
		return index < 0 ? symbol : this.moduleGlobalNames[index];
	}

	// --- Calls

	internal static void collectCalls(List<IrStatement>? body, List<IrStatement> calls)
	{
		if (body == null) return;
		foreach (var statement in body)
		{
			if (statement.kind == IrStatementKind.Call) calls.Add(statement);
			collectCalls(statement.body, calls);
			collectCalls(statement.elseBody, calls);
			if (statement.cases != null)
			{
				foreach (var switchCase in statement.cases) collectCalls(switchCase.body, calls);
			}
		}
	}

	// --- Checks

	// Looks at everything the stage reaches: refuses what no shader has, and finds its structs, its uniforms,
	// and which parameters each function writes through.
	internal void check(Lowering lowering)
	{
		this.lowering = lowering;
		foreach (var function in this.functions)
		{
			var written = new bool[function.parameters.Count];
			this.writes[function.name] = written;

			this.checkType(function, null, function.returnType, false);
			foreach (var parameter in function.parameters) this.checkType(function, null, parameter.type, true);
			foreach (var local in function.locals)
			{
				// A texture that is handed on before a later argument is worked out is held for that moment
				// by the compiler: another name for the texture, which the stage writes as the texture itself.
				if (isHeldTexture(this, local)) continue;
				this.checkType(function, null, local.type, false);
			}
			this.checkBody(function, function.body, written);
		}
	}

	private bool isHanded = false; // While the type of a parameter that is handed by reference is checked.

	private void checkType(IrFunction function, IrStatement? statement, IrType type, bool isParameter)
	{
		switch (type.kind)
		{
			case IrTypeKind.Void: return;

			case IrTypeKind.Primitive:
				if (type.numeric == IrNumeric.None || isBool(type)) return;
				if (type.size == 4) return;
				if (type.size == 8) throw this.refuse(function, statement, "hold a 64-bit number; its numbers are `Int32`, `UInt32` and `Num32`");
				throw this.refuse(function, statement, $"hold a `{type.name}`; its numbers are `Int32`, `UInt32` and `Num32`");

			case IrTypeKind.Struct:
				if (this.isByteVector(type))
				{
					// Its bytes are not numbers of a stage: it is held whole, as what the shader language reads it as.
					if (this.kind != vertex) throw this.refuse(function, statement, "hold an `RGBA`: it is a field of the struct `vert` takes, and nowhere else in a shader");
					if (!this.fields.ContainsKey(type.name!)) this.fields[type.name!] = this.lowering.structFields(type)!;
					return;
				}
				// A texture is a variable of the shader module, or what a function is handed: the shader language has it nowhere else.
				if (this.isTexture(type))
				{
					if (!this.isHanded && !isParameter) throw this.refuse(function, statement, "keep a texture in a local, a field or a result: a function takes it as a parameter, and reads it with `sample`");
					return;
				}
				this.addStruct(function, statement, type);
				return;

			case IrTypeKind.Pointer:
				if (!isParameter) throw this.refuse(function, statement, "keep a reference to a value in a local or a field");
				if (type.target!.kind == IrTypeKind.Pointer) throw this.refuse(function, statement, "take a pointer");
				this.isHanded = true;
				this.checkType(function, statement, type.target, false);
				this.isHanded = false;
				return;

			case IrTypeKind.Weak: throw this.refuse(function, statement, "hold a weak reference");
			case IrTypeKind.Trait:
			case IrTypeKind.Table: throw this.refuse(function, statement, "hold a trait reference");
			case IrTypeKind.Union: throw this.refuse(function, statement, "hold a union");
			case IrTypeKind.Enum: throw this.refuse(function, statement, "hold an enum yet");
		}
	}

	private void addStruct(IrFunction function, IrStatement? statement, IrType type)
	{
		var symbol = type.name!;
		if (this.fields.ContainsKey(symbol)) return;

		var fields = this.lowering.structFields(type);
		if (fields == null) throw this.refuse(function, statement, $"hold a `{symbol}`: it is not a struct of numbers");
		this.fields[symbol] = fields;
		foreach (var field in fields)
		{
			if (this.isByteVector(field.type) && !this.isVertexInput(symbol))
				throw this.refuse(function, statement, $"hold an `RGBA` in `{symbol}`: it is a field of the struct `vert` takes, and nowhere else in a shader");
			this.checkType(function, statement, field.type, false);
		}
		// A type the shader language has itself is not declared.
		if (this.shaderName(type) == null) this.structs.Add(type);
	}

	private void checkBody(IrFunction function, List<IrStatement>? body, bool[] written)
	{
		if (body == null) return;
		foreach (var statement in body)
		{
			switch (statement.kind)
			{
				case IrStatementKind.Assign:
					this.checkPlace(function, statement, statement.place!);
					this.checkValue(function, statement, statement.value!);
					this.markWrite(function, statement, statement.place!, written);
					break;

				case IrStatementKind.Call:
					this.checkCall(function, statement, written);
					break;

				case IrStatementKind.If:
				case IrStatementKind.Switch:
					this.checkValue(function, statement, statement.value!);
					break;

				case IrStatementKind.Return:
					if (statement.value != null) this.checkValue(function, statement, statement.value);
					break;

				case IrStatementKind.Loop:
				case IrStatementKind.Block:
				case IrStatementKind.Break:
				case IrStatementKind.Continue:
					break;

				case IrStatementKind.CallTable: throw this.refuse(function, statement, "call through a trait reference");
				case IrStatementKind.Drop:
				case IrStatementKind.FreeScope: throw this.refuse(function, statement, "hold a value that owns memory");
				case IrStatementKind.Abort: throw this.refuse(function, statement, "stop the program");
			}

			this.checkBody(function, statement.body, written);
			this.checkBody(function, statement.elseBody, written);
			if (statement.cases != null)
			{
				foreach (var switchCase in statement.cases) this.checkBody(function, switchCase.body, written);
			}
		}
	}

	private void checkCall(IrFunction function, IrStatement statement, bool[] written)
	{
		var symbol = statement.symbol!;
		this.writes.TryGetValue(symbol, out var calleeWrites);
		var writtenLocals = new List<IrLocal>();
		if (calleeWrites == null && this.mapped.TryGetValue(symbol, out var mappedDefine))
		{
			calleeWrites = new bool[statement.arguments!.Length];
			mappedShape(mappedDefine, symbol, calleeWrites.Length, out var fills, out var hasResultPlace);
			var mappedName = mappedDefine.getAttribute<GLSLAttribute>()!.name().Trim('"');
			if (calleeWrites.Length != 0 && (fills || isCompound(mappedName))) calleeWrites[0] = true;
			if (hasResultPlace) calleeWrites[calleeWrites.Length - 1] = true;
		}
		else if (calleeWrites == null && this.intrinsics.TryGetValue(symbol, out var intrinsic))
		{
			// The receiver is read. A struct result is written through the last argument.
			calleeWrites = new bool[statement.arguments!.Length];
			if (intrinsic == discard)
			{
				if (this.kind != fragment) throw this.refuse(function, statement, $"call `GPU.discard`: only `{fragment}` has a pixel to leave out");
			}
			else if (intrinsic == writeDepth)
			{
				if (this.kind != fragment) throw this.refuse(function, statement, $"call `GPU.writeDepth`: only `{fragment}` has a pixel with a depth");
				this.writesDepth = true;
			}
			else if (intrinsic == pixel)
			{
				// The place is a struct, written through the only argument.
				if (this.kind != fragment) throw this.refuse(function, statement, $"call `GPU.pixel`: only `{fragment}` has a pixel");
				if (calleeWrites.Length != 0) calleeWrites[calleeWrites.Length - 1] = true;
			}
			else if (intrinsic == bufferSet || intrinsic == counterAdd)
			{
				// Writing a record changes what the program handed over, which only a compute stage may do.
				if (this.kind != compute) throw this.refuse(function, statement, $"write a buffer: only `{compute}` does, with `set` or `add`");
				var receiver = statement.arguments[0];
				if (receiver.kind == IrValueKind.AddressOf && receiver.place!.kind == IrPlaceKind.Global && !this.writtenBuffers.Contains(receiver.place.symbol!))
					this.writtenBuffers.Add(receiver.place.symbol!);
			}
			else if (calleeWrites.Length > 1) calleeWrites[calleeWrites.Length - 1] = true;
		}

		for (int i = 0; i < statement.arguments!.Length; ++i)
		{
			var argument = statement.arguments[i];
			if (argument.type.kind != IrTypeKind.Pointer)
			{
				this.checkValue(function, statement, argument);
				continue;
			}

			if (calleeWrites == null) throw this.refuse(function, statement, $"hand a reference to the C function `{symbol}`");
			var isWritten = i < calleeWrites.Length && calleeWrites[i];

			// What a pointer parameter is handed: a place of the caller, or a pointer parameter of the caller passed on.
			if (argument.kind == IrValueKind.AddressOf)
			{
				this.checkPlace(function, statement, argument.place!);
				if (isWritten)
				{
					this.markWrite(function, statement, argument.place!, written);
					// A written parameter is copied back when the call ends. Two of them on one value would overwrite each other.
					var local = localOf(argument.place!);
					if (local != null && writtenLocals.Contains(local))
						throw this.refuse(function, statement, $"hand `{local.name}` to one call twice as a value the call changes");
					if (local != null) writtenLocals.Add(local);
				}
			}
			else if (argument.kind == IrValueKind.Read && argument.place!.kind == IrPlaceKind.Local)
			{
				var index = function.parameters.IndexOf(argument.place.local!);
				if (index < 0) throw this.refuse(function, statement, "keep a reference to a value in a local or a field");
				if (isWritten) written[index] = true;
			}
			else throw this.refuse(function, statement, "compute a reference to a value");
		}

		if (statement.place != null)
		{
			this.checkPlace(function, statement, statement.place);
			this.markWrite(function, statement, statement.place, written);
		}
	}

	// The local a place is in, or null.
	private static IrLocal? localOf(IrPlace place)
	{
		while (true)
		{
			switch (place.kind)
			{
				case IrPlaceKind.Local: return place.local;
				case IrPlaceKind.Field:
					place = place.parent!;
					break;
				case IrPlaceKind.Target:
					var pointer = place.value!;
					if (pointer.kind == IrValueKind.AddressOf) place = pointer.place!;
					else if (pointer.kind == IrValueKind.Read && pointer.place!.kind == IrPlaceKind.Local) return pointer.place.local;
					else return null;
					break;
				default: return null;
			}
		}
	}

	// Marks the pointer parameter a place is reached through as written, when it is reached through one.
	private void markWrite(IrFunction function, IrStatement statement, IrPlace place, bool[] written)
	{
		while (true)
		{
			switch (place.kind)
			{
				case IrPlaceKind.Local: return;
				case IrPlaceKind.Global: throw this.refuse(function, statement, $"change `{this.globalName(place.symbol!)}`: what the program hands a shader is read only");
				case IrPlaceKind.Field:
					place = place.parent!;
					break;

				case IrPlaceKind.Target:
					var pointer = place.value!;
					if (pointer.kind == IrValueKind.AddressOf)
					{
						place = pointer.place!;
						break;
					}
					if (pointer.kind == IrValueKind.Read && pointer.place!.kind == IrPlaceKind.Local)
					{
						var index = function.parameters.IndexOf(pointer.place.local!);
						if (index >= 0) written[index] = true;
						return;
					}
					throw this.refuse(function, statement, "compute a reference to a value");

				default: throw this.refuse(function, statement, "index through a pointer");
			}
		}
	}

	private void checkPlace(IrFunction function, IrStatement statement, IrPlace place)
	{
		switch (place.kind)
		{
			case IrPlaceKind.Local: return;

			case IrPlaceKind.Global:
				if (!this.moduleGlobals.Contains(place.symbol!))
					throw this.refuse(function, statement, $"reach `{place.symbol}`, a variable of another module");
				var isBuffer = this.isLibraryType(place.type, "Buffer") || this.isLibraryType(place.type, "Counters");
				if (isBuffer || this.isTexture(place.type))
				{
					var held = isBuffer ? this.buffers : this.textures;
					foreach (var known in held)
					{
						if (known.name == place.symbol) return;
					}
					if (isBuffer) this.checkType(function, statement, this.elementOf(place.type), false);
					held.Add(new IrLocal(place.symbol!, place.type));
					return;
				}
				this.checkType(function, statement, place.type, false);
				if (place.type.kind != IrTypeKind.Struct)
					throw this.refuse(function, statement, $"read `{this.globalName(place.symbol!)}` yet: a variable of a shader module is a struct, handed over by the program as one block");
				foreach (var known in this.uniforms)
				{
					if (known.name == place.symbol) return;
				}
				this.uniforms.Add(new IrLocal(place.symbol!, place.type));
				return;

			case IrPlaceKind.Field:
				if (place.parent!.kind == IrPlaceKind.Global && (this.isLibraryType(place.parent.type, "Buffer") || this.isLibraryType(place.parent.type, "Counters") || this.isTexture(place.parent.type)))
					throw this.refuse(function, statement, $"read a part of `{this.globalName(place.parent.symbol!)}`: a buffer is read with `get(index)` and a texture with `sample(at)`");
				if (this.isByteVector(place.parent!.type))
					throw this.refuse(function, statement, "read or write a part of an `RGBA`: a stage has it as numbers from 0 to 1, which `Color(rgba)` gives");
				this.checkPlace(function, statement, place.parent!);
				return;

			case IrPlaceKind.Target:
				var pointer = place.value!;
				if (pointer.kind == IrValueKind.AddressOf) this.checkPlace(function, statement, pointer.place!);
				else if (pointer.kind != IrValueKind.Read || pointer.place!.kind != IrPlaceKind.Local || function.parameters.IndexOf(pointer.place.local!) < 0)
					throw this.refuse(function, statement, "compute a reference to a value");
				return;

			case IrPlaceKind.Element: throw this.refuse(function, statement, "index through a pointer");
		}
	}

	private void checkValue(IrFunction function, IrStatement statement, IrValue value)
	{
		switch (value.kind)
		{
			case IrValueKind.Integer:
				if (value.integer < int.MinValue || value.integer > uint.MaxValue) throw this.refuse(function, statement, "hold a 64-bit number; its numbers are `Int32`, `UInt32` and `Num32`");
				return;

			case IrValueKind.Bool: return;
			case IrValueKind.Decimal:
				this.checkType(function, statement, value.type, false);
				return;

			case IrValueKind.Nil: throw this.refuse(function, statement, "hold `nil`");
			case IrValueKind.Text: throw this.refuse(function, statement, "hold text");
			case IrValueKind.Symbol: throw this.refuse(function, statement, $"hold `{value.text}` as a value");

			case IrValueKind.Read:
				this.checkPlace(function, statement, value.place!);
				return;

			case IrValueKind.AddressOf: throw this.refuse(function, statement, "keep a reference to a value in a local or a field");

			case IrValueKind.Unary:
				if (value.unaryOp != IrUnaryOp.Negate && value.unaryOp != IrUnaryOp.Not) throw this.refuse(function, statement, "hold a weak or trait reference");
				this.checkValue(function, statement, value.a!);
				return;

			case IrValueKind.Binary:
				if (value.binaryOp == IrBinaryOp.WeakEqual) throw this.refuse(function, statement, "hold a weak reference");
				this.checkValue(function, statement, value.a!);
				this.checkValue(function, statement, value.b!);
				return;

			case IrValueKind.Cast:
				if (value.type.kind != IrTypeKind.Primitive) throw this.refuse(function, statement, "cast to anything but a number");
				this.checkType(function, statement, value.type, false);
				this.checkValue(function, statement, value.a!);
				return;

			case IrValueKind.Reinterpret:
				// Two types that are the same vector to the shader language (`Color` and `Vec4`, with `@autoCast`):
				// there is nothing to read as another, the value is written as it is.
				if (!this.isSameShaderType(value.type, value.a!.type)) throw this.refuse(function, statement, "read the bytes of one type as another");
				this.checkValue(function, statement, value.a!);
				return;
		}
	}

	internal bool isSameShaderType(IrType left, IrType right)
	{
		if (left.kind != IrTypeKind.Struct || right.kind != IrTypeKind.Struct) return false;
		var leftName = this.shaderName(left);
		if (leftName == null || leftName != this.shaderName(right)) return false;
		if (!this.fields.TryGetValue(left.name!, out var leftFields) || !this.fields.TryGetValue(right.name!, out var rightFields)) return false;
		if (leftFields.Count == 0 || leftFields.Count != rightFields.Count) return false;
		return leftFields[0].type.numeric == rightFields[0].type.numeric && leftFields[0].type.name == rightFields[0].type.name;
	}

	// --- Inputs and outputs

	// `V2D`, `V3D` and `V4D` of `Ez.Math` are what a shader language has as vectors.
	// A struct of `Ez.GPU` that means something to the pipeline, by name.
	// A local the compiler made to hold a texture while a call's other arguments are worked out.
	internal static bool isHeldTexture(ShaderStage stage, IrLocal local)
	{
		return local.name.StartsWith("ez_t") && stage.isTexture(local.type);
	}

	// A `GPU.Texture2D` or a `GPU.TextureCube`: what a stage reads with `sample`.
	internal bool isTexture(IrType type)
	{
		return this.isLibraryType(type, "Texture2D") || this.isLibraryType(type, "TextureCube");
	}

	internal bool isLibraryType(IrType type, string name)
	{
		if (type.kind != IrTypeKind.Struct) return false;
		var define = this.lowering.defineOf(type);
		var home = define?.ownModule;
		return define != null && home != null && define.nameToken.isText(name) && home.nameToken.isText("GPU") && home.ownModule == Compiler.ezModule;
	}

	// A color of four bytes (`RGBA`): a struct the shader language has as `vec4`, made of four unsigned bytes.
	// A vertex holds it in 4 bytes and the vertex stage reads it as four numbers from 0 to 1.
	internal bool isByteVector(IrType type)
	{
		if (type.kind != IrTypeKind.Struct || this.shaderName(type) != "vec4") return false;
		var parts = this.lowering.structFields(type);
		if (parts == null || parts.Count != 4) return false;
		foreach (var part in parts)
		{
			if (part.type.kind != IrTypeKind.Primitive || part.type.size != 1 || part.type.numeric != IrNumeric.Unsigned) return false;
		}
		return true;
	}

	// Whether the struct is the one the vertex stage takes its inputs in.
	private bool isVertexInput(string symbol)
	{
		if (this.kind != vertex) return false;
		foreach (var parameter in this.entry.parameters)
		{
			if (parameter.type.kind == IrTypeKind.Struct && parameter.type.name == symbol) return true;
		}
		return false;
	}

	private List<IrLocal>? vectorParts(IrType type)
	{
		if (type.kind != IrTypeKind.Struct) return null;
		if (!this.isShaderVector(type)) return null;

		this.fields.TryGetValue(type.name!, out var parts);
		if (parts == null) parts = this.lowering.structFields(type);
		if (parts == null || parts.Count < 2 || parts.Count > 4) return null;
		foreach (var part in parts)
		{
			if (!isSlotNumber(part.type) || !IrType.same(part.type, parts[0].type)) return null;
		}
		return parts;
	}

	// `Bool` is one byte in memory, and the shader language's own `bool` in a stage.
	internal static bool isBool(IrType type)
	{
		return type.kind == IrTypeKind.Primitive && type.size == 1 && type.name == "char";
	}

	private static bool isSlotNumber(IrType type)
	{
		return type.kind == IrTypeKind.Primitive && type.numeric != IrNumeric.None && type.size == 4;
	}

	private ShaderSlot slotOf(string name, IrType type, string owner)
	{
		var slot = new ShaderSlot { name = name, type = type };
		if (isSlotNumber(type))
		{
			slot.component = type;
			return slot;
		}

		if (this.isByteVector(type))
		{
			slot.parts = this.lowering.structFields(type)!;
			slot.component = slot.parts[0].type;
			slot.isByteUnit = true;
			return slot;
		}

		slot.parts = this.vectorParts(type);
		if (slot.parts == null)
		{
			var which = name == "" ? $"The result of `{this.name()}`" : $"`{name}` of {owner}";
			throw new Compiler.Error($"{which} is not a number or a vector (`Num32`, `Int32`, `UInt32`, `Vec2`, `Vec3`, `Vec4`, or an `RGBA` in what `vert` takes), which is what goes into and out of a shader stage: {this.token.toError()}" + Compiler.guide("shader"));
		}
		slot.component = slot.parts[0].type;
		return slot;
	}

	private static string fieldName(IrLocal field)
	{
		return field.name.StartsWith("_") ? field.name.Substring(1) : field.name;
	}

	// The inputs of a stage are the fields of its parameter; its outputs are the fields of its result.
	// Each takes the next location, in order. `position` is the exception: the pipeline reads and writes it itself.
	internal void resolveInterface(FuncDefine define)
	{
		this.result = this.entry.returnType.kind == IrTypeKind.Void ? null : this.entry.returnType;
		if (this.kind == compute)
		{
			// A compute stage has no inputs and gives nothing back: it reads and writes buffers.
			foreach (var parameter in this.entry.parameters)
			{
				if (parameter.type.kind == IrTypeKind.Pointer) this.result = parameter.type.target;
				else if (!this.isLibraryType(parameter.type, "WorkIndex") || this.workIndex != null)
					throw new Compiler.Error($"`{this.name()}` takes a `GPU.WorkIndex`, which says which item it runs for, and nothing else: {this.token.toError()}" + Compiler.guide("shader"));
				else this.workIndex = parameter;
			}
			if (this.result != null)
				throw new Compiler.Error($"`{this.name()}` gives nothing back. What it computes it writes to a buffer with `set`: {this.token.toError()}" + Compiler.guide("shader"));
			return;
		}
		foreach (var parameter in this.entry.parameters)
		{
			if (this.isLibraryType(parameter.type, "WorkIndex"))
				throw new Compiler.Error($"`GPU.WorkIndex` is a parameter of `{compute}`: {this.token.toError()}" + Compiler.guide("shader"));
			if (this.isLibraryType(parameter.type, "VertexIndex"))
			{
				// Which vertex and which instance the stage is run for: the pipeline gives both.
				if (this.kind != vertex || this.index != null)
					throw new Compiler.Error($"`GPU.VertexIndex` is a parameter of `{vertex}`, once: {this.token.toError()}" + Compiler.guide("shader"));
				this.index = parameter;
			}
			else if (parameter.type.kind != IrTypeKind.Pointer && this.input != null)
			{
				throw new Compiler.Error($"`{this.name()}` takes one struct of its inputs: {this.token.toError()}" + Compiler.guide("shader"));
			}
			else if (parameter.type.kind == IrTypeKind.Pointer)
			{
				if (this.result != null) throw new Compiler.Error($"`{this.name()}` takes its inputs by value, as one struct: {this.token.toError()}" + Compiler.guide("shader"));
				this.result = parameter.type.target;
			}
			else this.input = parameter;
		}
		if (this.result == null)
			throw new Compiler.Error($"`{this.name()}` gives back what the stage writes: {this.token.toError()}" + Compiler.guide("shader"));

		if (this.input != null)
		{
			if (this.input.type.kind != IrTypeKind.Struct || this.vectorParts(this.input.type) != null)
				throw new Compiler.Error($"`{this.name()}` takes a struct of its inputs, one field for each: {this.token.toError()}" + Compiler.guide("shader"));

			var location = 0;
			foreach (var field in this.fields[this.input.type.name!])
			{
				var slot = this.slotOf(fieldName(field), field.type, "the inputs");
				// What the vertex stage wrote as the position, the fragment stage reads as where the pixel is.
				if (this.kind == fragment && slot.name == positionField) slot.location = -1;
				else slot.location = location++;
				this.checkPosition(slot);
				this.inputs.Add(slot);
			}
		}

		this.resultIsValue = this.result.kind != IrTypeKind.Struct || this.vectorParts(this.result) != null;
		if (this.resultIsValue)
		{
			if (this.kind == vertex)
				throw new Compiler.Error($"`{this.name()}` gives back a struct with a `position` field of `Vec4`, where the vertex is on screen: {this.token.toError()}" + Compiler.guide("shader"));
			this.outputs.Add(this.slotOf("", this.result, ""));
		}
		else
		{
			var location = 0;
			var hasPosition = false;
			foreach (var field in this.fields[this.result.name!])
			{
				var slot = this.slotOf(fieldName(field), field.type, "the result");
				if (this.kind == vertex && slot.name == positionField)
				{
					slot.location = -1;
					hasPosition = true;
				}
				else slot.location = location++;
				this.checkPosition(slot);
				this.outputs.Add(slot);
			}
			if (this.kind == vertex && !hasPosition)
				throw new Compiler.Error($"The result of `{this.name()}` has a `position` field of `Vec4`, where the vertex is on screen: {this.token.toError()}" + Compiler.guide("shader"));
		}
	}

	private void checkPosition(ShaderSlot slot)
	{
		if (!slot.isPosition) return;
		if (slot.count != 4 || slot.component.numeric != IrNumeric.Decimal)
			throw new Compiler.Error($"`{positionField}` in `{this.name()}` is a `Vec4`: {this.token.toError()}" + Compiler.guide("shader"));
	}

	// What the fragment stage reads at a location is what the vertex stage wrote there.
	internal static void checkPair(ShaderStage vertexStage, ShaderStage fragmentStage)
	{
		foreach (var input in fragmentStage.inputs)
		{
			if (input.isPosition) continue;
			ShaderSlot? source = null;
			foreach (var output in vertexStage.outputs)
			{
				if (output.location == input.location) source = output;
			}
			if (source == null || source.count != input.count || !IrType.same(source.component, input.component))
				throw new Compiler.Error($"`{fragmentStage.name()}` reads `{input.name}` as its input {input.location}, which `{vertexStage.name()}` does not write as the same type. Give `frag` the struct `vert` gives back: {fragmentStage.token.toError()}" + Compiler.guide("shader"));
		}
	}

	// --- The layout of a uniform

	// The program hands a uniform or a buffer over as the bytes it has in memory, and the shader reads them by the GPU's rules:
	// `std140` for a uniform and `std430` for a buffer. A struct whose numbers sit elsewhere under those rules would be read wrong,
	// so it is refused.
	internal const int memoryRules = 0;
	internal const int uniformRules = 1; // std140
	internal const int bufferRules = 2; // std430

	internal void checkUniformLayouts()
	{
		foreach (var uniform in this.uniforms) this.checkLayout(uniform.name, uniform.type, uniformRules);
		foreach (var buffer in this.buffers) this.checkLayout(buffer.name, this.elementOf(buffer.type), bufferRules);
	}

	private void checkLayout(string symbol, IrType type, int rules)
	{
		var memory = new List<int>();
		var gpu = new List<int>();
		var memorySize = this.layOut(type, memoryRules, 0, memory);
		var gpuSize = this.layOut(type, rules, 0, gpu);

		var differs = -1;
		for (int i = 0; i < memory.Count && differs < 0; ++i)
		{
			if (memory[i] != gpu[i]) differs = memory[i];
		}
		// One record follows another in a buffer, so there the whole size counts as well.
		if (differs < 0 && memorySize != gpuSize) differs = memorySize < gpuSize ? memorySize : gpuSize;
		if (differs < 0) return;

		if (rules == uniformRules)
			throw new Compiler.Error($"`{this.globalName(symbol)}` is laid out differently for the GPU than in memory, from byte {differs} on. Under the GPU's rules (std140) a `Vec3`, a `Vec4`, a matrix and a struct each start on a multiple of 16 bytes, a `Vec2` on a multiple of 8, and a `Bool` takes 4: order the fields so that they do, or fill the gaps with fields. `{this.name()}` reads it: {this.token.toError()}" + Compiler.guide("shader"));
		throw new Compiler.Error($"A record of `{this.globalName(symbol)}` is laid out differently for the GPU than in memory, from byte {differs} on. Under the GPU's rules (std430) a `Vec3`, a `Vec4` and a matrix each start on a multiple of 16 bytes, a `Vec2` on a multiple of 8, and a `Bool` takes 4: order the fields so that they do, or fill the gaps with fields. `{this.name()}` reads it: {this.token.toError()}" + Compiler.guide("shader"));
	}

	// How many numbers a vector or one column of a matrix holds.
	private int partCount(IrType type)
	{
		return this.fields.TryGetValue(type.name!, out var parts) ? parts.Count : this.lowering.structFields(type)!.Count;
	}

	private int alignmentOf(IrType type, int rules)
	{
		if (type.kind != IrTypeKind.Struct)
		{
			if (type.numeric == IrNumeric.None || isBool(type)) return rules != memoryRules ? 4 : 1;
			return type.size;
		}

		if (rules != memoryRules)
		{
			// A vector of two starts on a multiple of 8, one of three or four on a multiple of 16; a matrix as its columns do.
			if (this.isShaderVector(type)) return this.partCount(type) == 2 ? 8 : 16;
			if (this.isShaderMatrix(type)) return rules == uniformRules ? 16 : this.alignmentOf(this.columnsOf(type)[0].type, rules);
		}

		var alignment = 1;
		foreach (var field in this.fieldsOf(type))
		{
			var inner = this.alignmentOf(field.type, rules);
			if (inner > alignment) alignment = inner;
		}
		if (rules == uniformRules) alignment = roundUp(alignment, 16);
		return alignment;
	}

	private List<IrLocal> fieldsOf(IrType type)
	{
		if (this.fields.TryGetValue(type.name!, out var known)) return known;
		var found = this.lowering.structFields(type)!;
		this.fields[type.name!] = found;
		return found;
	}

	private List<IrLocal> columnsOf(IrType type)
	{
		return this.fieldsOf(type);
	}

	// Adds the offset of each number in the type, in order, and returns the size of the type.
	private int layOut(IrType type, int rules, int offset, List<int> leaves)
	{
		if (type.kind != IrTypeKind.Struct)
		{
			leaves.Add(offset);
			return this.alignmentOf(type, rules);
		}

		if (rules != memoryRules && this.isShaderVector(type))
		{
			// A vector takes its numbers and no more: what follows a `Vec3` may sit in its fourth place.
			var count = this.partCount(type);
			for (int i = 0; i < count; ++i) leaves.Add(offset + i * 4);
			return count * 4;
		}

		if (rules != memoryRules && this.isShaderMatrix(type))
		{
			// Each column starts where a vector of its size does, and takes that much.
			var columns = this.columnsOf(type);
			var stride = this.alignmentOf(type, rules);
			var at = offset;
			foreach (var column in columns)
			{
				var count = this.partCount(column.type);
				for (int i = 0; i < count; ++i) leaves.Add(at + i * 4);
				at += roundUp(count * 4, stride);
			}
			return at - offset;
		}

		var end = offset;
		foreach (var field in this.fieldsOf(type))
		{
			end = roundUp(end, this.alignmentOf(field.type, rules));
			end += this.layOut(field.type, rules, end, leaves);
		}
		return roundUp(end - offset, this.alignmentOf(type, rules));
	}

	private static int roundUp(int value, int alignment)
	{
		return (value + alignment - 1) / alignment * alignment;
	}
}

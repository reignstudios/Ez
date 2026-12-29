namespace Ez;

// `enum Stage @mode { running  loading  cached }`: a field of it in the root of a host is the mode of the host.
// The rows of the host type are kept in one range per value, so a loop can ask for the hosts in a mode
// (`all place Place, Stage.running`) and run only that range.
//
// The ranges are in the arrays the host type already has, last value first, so the first value is at the end:
//
//     [ cached ... | loading ... | running ... ]
//      0            _modeStart1   _modeStart2    count
//
// A new host is appended, as it always was, and so starts in the first value. "Range" below is the position in
// this order: 0 for the last value, `count - 1` for the first.
internal static class Mode
{
	internal const int maxValues = 64;

	internal static readonly Token at_NameToken = Token.Name("_modeAt"); // The range the row of an instance is in.
	internal static readonly Token held_NameToken = Token.Name("_modeHeld"); // The instance waits for its row to move.
	internal static readonly Token func_NameToken = Token.Name("_mode");

	// Where a range starts, for each but the first, which starts at zero.
	internal static Token startToken(int range) { return Token.Name("_modeStart" + range); }

	// The `@mode` enum a value of `typeName` is, or null.
	internal static TypeDefine? typeOf(TypeName? typeName)
	{
		if (typeName == null || typeName.hasDecorations()) return null;
		var define = typeName.getTypeDefine();
		define = define?.getTypeDefine() ?? define;
		if (define == null || !define.isMode()) return null;
		return define;
	}

	internal static int valueCount(TypeDefine type)
	{
		if (type.definition is EnumScope { valueDefines: not null } scope) return scope.valueDefines.Length;
		return 0;
	}

	// The position of a value in its enum, or -1.
	internal static int valueIndex(TypeDefine type, Token name)
	{
		if (type.definition is not EnumScope { valueDefines: not null } scope) return -1;
		for (var i = 0; i < scope.valueDefines.Length; ++i)
		{
			if (scope.valueDefines[i].nameToken.isText(name)) return i;
		}
		return -1;
	}

	internal static void validate(TypeDefine type)
	{
		if (!type.hasAttribute<ModeAttribute>()) return;
		var name = type.nameToken.toText();
		if (!type.isEnum() || type.definition is not EnumScope)
			throw new Compiler.Error($"`@mode` is written on an `enum`, and `{name}` is not one: {type.nameToken.toError()}" + Compiler.guide("mode"));
		if (type.hasAttribute<CAttribute>())
			throw new Compiler.Error($"`@mode` is for an `enum` of Ez, and `{name}` is a C type: {type.nameToken.toError()}" + Compiler.guide("mode"));
		if (type.hasAttribute<FlagsAttribute>())
			throw new Compiler.Error($"`{name}` is `@mode` and `@flags`. A host is in one mode at a time, and a set of flags holds several values: {type.nameToken.toError()}" + Compiler.guide("mode"));
		if (valueCount(type) < 2)
			throw new Compiler.Error($"A `@mode` enum has at least two values, and `{name}` has {valueCount(type)}: {type.nameToken.toError()}" + Compiler.guide("mode"));
		if (valueCount(type) > maxValues)
			throw new Compiler.Error($"A `@mode` enum has at most {maxValues} values, and `{name}` has {valueCount(type)}: {type.nameToken.toError()}" + Compiler.guide("mode"));
		var scope = (EnumScope)type.definition;
		foreach (var value in scope.valueDefines!)
		{
			if (value.assignment != null)
				throw new Compiler.Error($"A value of a `@mode` enum is not given a number: the values count from zero, in the order they are written: {value.nameToken.toError()}" + Compiler.guide("mode"));
		}
	}

	// The fields of `type` itself that are of a `@mode` enum.
	private static System.Collections.Generic.List<VarDefine> ownFields(TypeDefine type)
	{
		var fields = new System.Collections.Generic.List<VarDefine>();
		if (type.definition is not CodeScope code || code.varDefines == null) return fields;
		foreach (var field in code.varDefines)
		{
			if (!field.isMember() || field.isCompilerGenerated) continue;
			if (typeOf(field.getTypeName()) != null) fields.Add(field);
		}
		return fields;
	}

	// The mode field of a host, or null. Called once the fields of the type have their types.
	internal static VarDefine? findField(TypeDefine host)
	{
		var fields = ownFields(host);
		var name = host.nameToken.toText();

		if (host.nodeHost != null)
		{
			if (fields.Count == 0) return null;
			throw new Compiler.Error(
				$"`{fields[0].nameToken.toText()}` is a field of a `@mode` enum inside a node. The mode belongs to the whole host, since every node of a host shares one row: " +
				$"declare it in the root of the host: {fields[0].nameToken.toError()}" + Compiler.guide("mode"));
		}
		if (!host.isStorageHost()) return null; // Anywhere else it is an ordinary enum.

		// Not built yet: the type a mode field is declared in is the type whose rows it sorts.
		var baseType = host.getBaseDefine();
		while (baseType != null && !InitDefault.isHeaderType(baseType))
		{
			var inherited = ownFields(baseType);
			if (inherited.Count != 0)
				throw new Compiler.Error(
					$"`{name}` derives from `{baseType.nameToken.toText()}`, which has the mode `{inherited[0].nameToken.toText()}`. A type with a mode cannot be derived from yet: {host.nameToken.toError()}" + Compiler.guide("mode"));
			baseType = baseType.getBaseDefine();
		}

		if (fields.Count == 0) return null;
		if (fields.Count > 1)
			throw new Compiler.Error(
				$"`{name}` has two mode fields, `{fields[0].nameToken.toText()}` and `{fields[1].nameToken.toText()}`. A host has one mode for now: {fields[1].nameToken.toError()}" + Compiler.guide("mode"));
		if (host.isPiece())
			throw new Compiler.Error($"`{name}` is a `piece`. A mode is for an `entity`, or an `object` with aspects, for now: {fields[0].nameToken.toError()}" + Compiler.guide("mode"));
		return fields[0];
	}

	// The host an assignment changes the mode of (`ship.stage = Stage.cached`), or null.
	internal static TypeDefine? hostOfAssignment(Node target)
	{
		target = TakeAction.unwrapParentheses(target);
		if (target is not DotOperator { nodeB: Name { define: VarDefine field } }) return null;
		if (!field.isMember() || field.ownDefine is not TypeDefine host) return null;
		if (host.modeField != field) return null;
		return host;
	}
}

// In the generated code of a host with a mode.
// - `Hold`, at the start of `_mode`: inside a `free { }` scope the instance is put on the list of held moves, once,
//   and the function returns. The list is run when the outermost scope ends.
// - `Drop`, where a row is removed: an instance that waits is taken off the list.
internal sealed class ModeRuntime : Node
{
	internal bool isDrop;
	internal Node instance;
	internal Node held; // The instance's `_modeHeld`.
	internal FuncDefine move;

	internal ModeRuntime(bool isDrop, Node instance, Node held, FuncDefine move)
	{
		this.isDrop = isDrop;
		this.instance = instance;
		this.held = held;
		this.move = move;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		this.instance.resolveStructure(ownModule, ownScope, null);
		this.held.resolveStructure(ownModule, ownScope, null);
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		this.instance.resolveStatements(ownModule, ownScope, null, caller);
		this.held.resolveStatements(ownModule, ownScope, null, caller);
	}
}

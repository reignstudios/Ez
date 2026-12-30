namespace Ez;

// `enum Name @flags { a  b  c }`: each value is one bit, and a variable of the type holds any set of them.
// The functions of such a type are declared here and have no body: the lowering writes each as integer operations.
internal enum FlagsOp { None, Empty, On, Off, Toggle, Set, Clear, Has, Any, IsEmpty, IsFull }

internal static class Flags
{
	internal const int maxValues = 64;

	private const string template = """
		init()
		func me.on(bits {0})
		func me.off(bits {0})
		func me.toggle(bits {0})
		func me.set(bits {0}, value Ez.Bool)
		func me.clear()
		func me.has(bits {0}) Ez.Bool
		func me.any(bits {0}) Ez.Bool
		func me.isEmpty() Ez.Bool
		func me.isFull() Ez.Bool
		""";

	internal static FlagsOp opOf(string name)
	{
		switch (name)
		{
			case "on": return FlagsOp.On;
			case "off": return FlagsOp.Off;
			case "toggle": return FlagsOp.Toggle;
			case "set": return FlagsOp.Set;
			case "clear": return FlagsOp.Clear;
			case "has": return FlagsOp.Has;
			case "any": return FlagsOp.Any;
			case "isEmpty": return FlagsOp.IsEmpty;
			case "isFull": return FlagsOp.IsFull;
		}
		return FlagsOp.None;
	}

	// True for the functions that change the set they are called on.
	internal static bool writes(FlagsOp op)
	{
		return op == FlagsOp.On || op == FlagsOp.Off || op == FlagsOp.Toggle || op == FlagsOp.Set || op == FlagsOp.Clear;
	}

	// The `@flags` type a value of `typeName` is, or null.
	internal static TypeDefine? typeOf(TypeName? typeName)
	{
		if (typeName == null || typeName.hasDecorations()) return null;
		var define = typeName.getTypeDefine();
		define = define?.getTypeDefine() ?? define;
		if (define == null || !define.isFlags()) return null;
		return define;
	}

	internal static int valueCount(TypeDefine type)
	{
		if (type.definition is EnumScope { valueDefines: not null } scope) return scope.valueDefines.Length;
		return 0;
	}

	// The bytes a value takes: the smallest unsigned integer with a bit for every value.
	internal static int sizeOf(TypeDefine type)
	{
		var count = valueCount(type);
		if (count <= 8) return 1;
		if (count <= 16) return 2;
		if (count <= 32) return 4;
		return 8;
	}

	// Which bit a value is: its place in the order written.
	internal static int bitOf(EnumValueDefine value)
	{
		if (value.ownScope is EnumScope { valueDefines: not null } scope)
		{
			for (int i = 0; i < scope.valueDefines.Length; ++i)
			{
				if (scope.valueDefines[i] == value) return i;
			}
		}
		return 0;
	}

	internal static void validate(TypeDefine type)
	{
		if (!type.hasAttribute<FlagsAttribute>()) return;
		if (!type.isEnum() || type.definition is not EnumScope)
			throw new Compiler.Error($"`@flags` is written on an `enum`, and `{type.nameToken.toText()}` is not one: {type.nameToken.toError()}" + Compiler.guide("flags"));
		if (type.hasAttribute<CAttribute>())
			throw new Compiler.Error($"`@flags` is for an `enum` of Ez, and `{type.nameToken.toText()}` is a C type: {type.nameToken.toError()}" + Compiler.guide("flags"));
		if (valueCount(type) > maxValues)
			throw new Compiler.Error($"A `@flags` enum holds at most {maxValues} values, and `{type.nameToken.toText()}` has {valueCount(type)}: {type.nameToken.toError()}" + Compiler.guide("flags"));
	}

	// Declares the functions of the type. They are found by `find`, and by nothing else: an `enum` has no scope for functions.
	internal static void inject(TypeDefine type, Module module)
	{
		if (type.flagsScope != null) return;
		var scope = new CodeScope();
		scope.owner = type;
		type.flagsScope = scope;
		var text = string.Format(template, type.nameToken.toText());
		var nodes = scope.injectTemplate(module.ownPackage!, module, type, $"<injected flags functions of {type.nameToken.toText()}>", text);
		foreach (var node in nodes)
		{
			if (node is not FuncDefine function) continue;
			if (function.keyToken.kind == Token.Kind.InitKeyword) function.flagsOp = FlagsOp.Empty; // `Name()`: the empty set.
			else function.flagsOp = opOf(function.nameToken.toText());
		}
	}

	internal static FuncDefine? find(TypeDefine type, Token name)
	{
		if (type.flagsScope?.funcDefines == null) return null;
		foreach (var function in type.flagsScope.funcDefines)
		{
			if (function.keyToken.kind == Token.Kind.FuncKeyword && function.nameToken.isText(name)) return function;
		}
		return null;
	}

	// The enum a value of `typeName` is, when it is one of Ez without `@flags`: its values are numbers that name
	// one thing each. An enum of C (`@C`) is left to what C made of it, which may be bits.
	private static TypeDefine? plainEnumOf(TypeName? typeName)
	{
		if (typeName == null || typeName.hasDecorations()) return null;
		var define = typeName.getTypeDefine();
		define = define?.getTypeDefine() ?? define;
		if (define == null || !define.isEnum() || define.isFlags() || define.hasAttribute<CAttribute>()) return null;
		return define;
	}

	// A set is joined with `|` and compared with `==` and `!=`. Nothing else is defined for it.
	internal static void validateOperands(Token token, Node left, Node right)
	{
		if (token.isGenerated() || token.line < 0) return;
		if (token.kind == Token.Kind.BitOrOperator || token.kind == Token.Kind.BitAndOperator)
		{
			var plain = plainEnumOf(left.getTypeName()) ?? plainEnumOf(right.getTypeName());
			if (plain != null)
			{
				var plainName = plain.nameToken.toText();
				throw new Compiler.Error($"`{token.toText()}` is not defined for `{plainName}`, an `enum`: its values are numbers that each name one thing, and two of them joined are no value of it. Write `enum {plainName} @flags` when a variable holds several at once, or cast to an integer (`Int::value`): {token.toError()}" + Compiler.guide("flags"));
			}
		}
		var leftType = typeOf(left.getTypeName());
		var rightType = typeOf(right.getTypeName());
		if (leftType == null && rightType == null) return;
		var name = (leftType ?? rightType)!.nameToken.toText();
		switch (token.kind)
		{
			case Token.Kind.CastOperator:
				return;

			case Token.Kind.BitOrOperator:
			case Token.Kind.IsEqualOperator:
			case Token.Kind.NotEqualOperator:
				if (leftType != rightType)
					throw new Compiler.Error($"`{token.toText()}` needs a `{name}` on both sides: {token.toError()}" + Compiler.guide("flags"));
				return;
		}
		throw new Compiler.Error($"`{token.toText()}` is not defined for `{name}`, a `@flags` enum. Sets are joined with `|`, compared with `==`, and changed with `on`, `off` and `toggle`: {token.toError()}" + Compiler.guide("flags"));
	}
}

namespace Ez;

using System.Collections.Generic;

// What the compiler writes into a field that an `init` leaves unassigned.
internal enum InitDefaultKind
{
	None, // The field must be assigned.
	Zero, // A number, a `Bool` or an `enum`.
	Nil, // `T?`, `T!` and raw pointers.
	Init, // The type's `init()`.
	Unknown // A generic parameter: decided when the type is specialized.
}

// The fields, and the base part, that are given their default at one point of an `init`.
internal sealed class InitSetup
{
	internal List<VarDefine> fields = new();
	internal bool basePart;
}

internal static class InitDefault
{
	// `typeName` is the field's type, bound to a specialization where the caller has one.
	internal static InitDefaultKind of(VarDefine field, TypeName? typeName, out FuncDefine? init)
	{
		init = null;
		if (typeName == null) return InitDefaultKind.None;
		if (typeName.isWeak() || typeName.hasQuestionMark() || typeName.hasPointerMarks()) return InitDefaultKind.Nil;
		if (field.isRef() || field.isOut()) return InitDefaultKind.None;

		var define = typeName.getTypeDefine();
		var actual = define?.getTypeDefine() ?? define;
		if (actual == null) return InitDefaultKind.None;
		if (actual is GenericDefine) return InitDefaultKind.Unknown;
		if (actual.isNumeric || actual.isEnum()) return InitDefaultKind.Zero;

		// An external type never gets an `init()` from the compiler, so it has a default only when one is written for it.
		var found = findInit(actual);
		// A fallible `init()` is not a default: its failure must be visible where it is handled.
		if (found == null || Lowering.initReports(found)) return InitDefaultKind.None;
		init = found;
		return InitDefaultKind.Init;
	}

	// The `init()` of a type: unnamed, and without parameters.
	internal static FuncDefine? findInit(TypeDefine type)
	{
		if (type.definition is not CodeScope scope || scope.funcDefines == null) return null;
		foreach (var function in scope.funcDefines)
		{
			if (function.keyToken.kind != Token.Kind.InitKeyword || function.nameToken.kind == Token.Kind.LowerCaseWord) continue;
			if (function.extensionScope != null) continue;
			if (function.parameters != null && function.parameters.Length != 0) continue;
			return function;
		}
		return null;
	}

	// The types the heap layout is built on; their fields belong to the allocator.
	internal static bool isHeaderType(TypeDefine type)
	{
		return type == Compiler.ezType_Memory || type == Compiler.ezType_Object || type == Compiler.ezType_Entity || type == Compiler.ezType_Error;
	}

	// Why a field has no default, for an error message.
	internal static string describeMissing(VarDefine field, TypeName? typeName)
	{
		if (typeName == null) return "it has no type";
		if (field.isRef() || field.isOut()) return $"a `{field.keyToken.toText()}` field has no default";
		var define = typeName.getTypeDefine();
		var actual = define?.getTypeDefine() ?? define;
		var name = typeName.token.toText();
		if (actual == null) return $"`{name}` has no default";
		var found = findInit(actual);
		if (found == null && actual.hasAttribute<ExternAttribute>()) return $"the external type `{name}` has no `init()`";
		if (found != null) return $"the `init()` of `{name}` can fail, so it is not a default";
		return $"`{name}` has no `init()`";
	}
}

namespace Ez;

using System.Collections.Generic;

// `object Texture @needs(Context)`: a value of the type is made from a `Context` it does not own, and must be
// destroyed before it. A type that holds such a value in a field needs the same, and so on up.
//
// What is checked is a variable of a module (or a variable of a type, which lives as long): it must come after
// a variable of the needed type in the same module. Variables of one module are destroyed last to first, so the
// needed one is then still there. A variable of another module is destroyed at a time this module does not
// choose, so it does not count.
internal static class Needs
{
	internal sealed class Need
	{
		internal TypeDefine needed = null!;
		internal string chain = ""; // "`Resources` holds `FontResource` (field `font`), which needs `Context`"
	}

	// What a value of this type needs, with how the type comes to need it.
	internal static List<Need> find(TypeName? typeName)
	{
		var needs = new List<Need>();
		collect(typeName, new HashSet<TypeDefine>(), needs, "");
		return needs;
	}

	private static void collect(TypeName? typeName, HashSet<TypeDefine> seen, List<Need> needs, string above)
	{
		// A `ref`, a weak reference and a raw pointer do not own what they name, so they destroy nothing.
		if (typeName == null || typeName.isWeak() || typeName.hasPointerMarks()) return;
		if (typeName.genericArgs != null)
		{
			foreach (var argument in typeName.genericArgs) collect(argument.typeName, seen, needs, above);
		}

		var define = typeName.getTypeDefine();
		define = define?.getTypeDefine() ?? define;
		if (define == null || define is GenericDefine || define.definition is EnumScope || define.isTrait()) return;
		if (!seen.Add(define)) return;

		for (TypeDefine? current = define; current != null && !InitDefault.isHeaderType(current); current = current.getBaseDefine())
		{
			if (current.attributes != null)
			{
				foreach (var attribute in current.attributes)
				{
					if (attribute is not NeedsAttribute marked) continue;
					var needed = marked.target.getTypeDefine();
					needed = needed?.getTypeDefine() ?? needed;
					if (needed == null) continue;

					var isKnown = false;
					foreach (var need in needs)
					{
						if (need.needed == needed) isKnown = true;
					}
					if (isKnown) continue;

					var text = $"`{current.nameToken.toText()}` needs `{needed.nameToken.toText()}`";
					needs.Add(new Need { needed = needed, chain = above.Length == 0 ? text : above + ", and " + text });
				}
			}

			if (current.definition is not CodeScope { varDefines: not null } body) continue;
			for (int index = 0; index < body.varDefines.Length; ++index)
			{
				var field = body.varDefines[index];
				if (!field.isMember() || field.isCompilerGenerated || field.isRef()) continue;
				var step = $"`{current.nameToken.toText()}` holds `{field.getTypeName()?.getTypeDefine()?.nameToken.toText()}` (field `{field.nameToken.toText()}`)";
				var ofField = new List<Need>();
				collect(field.getTypeName(), seen, ofField, above.Length == 0 ? step : above + ", " + step);
				foreach (var need in ofField)
				{
					if (isHeldBefore(current, index, need.needed)) continue;
					var isKnown = false;
					foreach (var known in needs)
					{
						if (known.needed == need.needed) isKnown = true;
					}
					if (!isKnown) needs.Add(need);
				}
			}
		}
		seen.Remove(define); // `seen` is the types above this one: it only stops a type that holds itself.
	}

	// Whether a value of `needed` is still there when the field at `index` of `type` is destroyed: an owning field
	// of that type declared before it, or a field of a base. Fields go from the last declared to the first, and
	// those of a base after them.
	private static bool isHeldBefore(TypeDefine type, int index, TypeDefine needed)
	{
		var isOwn = true;
		for (TypeDefine? current = type; current != null && !InitDefault.isHeaderType(current); current = current.getBaseDefine())
		{
			if (current.definition is CodeScope { varDefines: not null } body)
			{
				var end = isOwn ? index : body.varDefines.Length;
				for (int i = 0; i < end; ++i)
				{
					var field = body.varDefines[i];
					if (!field.isMember() || field.isCompilerGenerated || field.isRef()) continue;
					if (field.isOptional()) continue; // May be `nil` while the other field holds a value.
					if (isType(field.getTypeName(), needed)) return true;
				}
			}
			isOwn = false;
		}
		return false;
	}

	private static bool isType(TypeName? typeName, TypeDefine needed)
	{
		if (typeName == null || typeName.isWeak() || typeName.hasPointerMarks()) return false;
		var define = typeName.getTypeDefine();
		define = define?.getTypeDefine() ?? define;
		for (TypeDefine? current = define; current != null; current = current.getBaseDefine())
		{
			if (current == needed) return true;
		}
		return false;
	}

	private sealed class Pending
	{
		internal VarDefine variable = null!;
		internal CodeScope scope = null!;
		internal Module unit = null!;
	}
	private static readonly List<Pending> pending = new();

	// `variable` is an owning variable of a module, or of a type. `scope` is where it is declared, and `unit` the
	// module of the build that destroys it.
	internal static void add(VarDefine variable, CodeScope scope, Module unit)
	{
		pending.Add(new Pending { variable = variable, scope = scope, unit = unit });
	}

	private static bool holds(Pending entry, TypeDefine needed)
	{
		var other = entry.variable;
		return other.isGlobal() && !other.isDef() && !other.isRef() && isType(other.getTypeName(), needed);
	}

	// The needed value is there when the variable is destroyed in two cases:
	// - it is a variable declared before this one in the same module, since those are destroyed last to first;
	// - it is a variable of a module this one uses, and that does not use this one back, since a module is
	//   destroyed before the modules it uses.
	internal static void validateAll(List<Module> units)
	{
		foreach (var entry in pending)
		{
			var needs = find(entry.variable.getTypeName());
			if (needs.Count == 0) continue;
			List<Module>? used = null;

			foreach (var need in needs)
			{
				var isMet = false;
				foreach (var other in pending)
				{
					if (other == entry) break;
					if (other.unit == entry.unit && holds(other, need.needed)) isMet = true;
				}

				if (!isMet)
				{
					if (used == null) used = Compiler.usedExitUnits(entry.unit, units);
					foreach (var other in pending)
					{
						if (isMet || other.unit == entry.unit || !used.Contains(other.unit) || !holds(other, need.needed)) continue;
						if (!Compiler.usedExitUnits(other.unit, units).Contains(entry.unit)) isMet = true;
					}
				}
				if (isMet) continue;

				var name = need.needed.nameToken.toText();
				var variable = entry.variable;
				pending.Clear();
				throw new Compiler.Error(
					$"`{variable.nameToken.toText()}` must be destroyed before the `{name}` it was made from: {need.chain}. " +
					$"Declare it after a variable of type `{name}` in the same module, or in a module that uses the module of that variable. " +
					$"A type that holds both declares the field of type `{name}` first. " +
					$"A module that knows no such variable cannot keep one: give the program a type to hold instead: {variable.nameToken.toError()}" + Compiler.guide("needs"));
			}
		}
		pending.Clear();
	}
}

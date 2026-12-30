namespace Ez;

using System.Collections.Generic;

// `object Texture @needs(Context)`: a value of the type is made from a `Context` it does not own, and must be
// destroyed before it. A type that holds such a value in a field needs the same, and so on up.
//
// It decides the order at the end of the program: a variable of a module (or of a type, which lives as long) is
// destroyed before every variable of a type it needs, in whichever modules they are. `level` gives the round.
//
// Two things the order cannot mend are errors: a type whose fields end in the wrong order (`validateFields`), and
// a variable of a module made from a value that no variable of a module holds (`validateVariables`).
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
		collectDefine(define, seen, needs, above);
	}

	private static void collectDefine(TypeDefine? define, HashSet<TypeDefine> seen, List<Need> needs, string above)
	{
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

	// Whether a value of the type is a `needed`, or owns one: through its fields, its bases and its type arguments.
	private static bool holds(TypeName? typeName, TypeDefine needed, HashSet<TypeDefine> seen)
	{
		if (typeName == null || typeName.isWeak() || typeName.hasPointerMarks()) return false;
		if (isType(typeName, needed)) return true;
		if (typeName.genericArgs != null)
		{
			foreach (var argument in typeName.genericArgs)
			{
				if (holds(argument.typeName, needed, seen)) return true;
			}
		}

		var define = typeName.getTypeDefine();
		define = define?.getTypeDefine() ?? define;
		if (define == null || define is GenericDefine || define.definition is EnumScope || define.isTrait()) return false;
		if (!seen.Add(define)) return false;

		for (TypeDefine? current = define; current != null && !InitDefault.isHeaderType(current); current = current.getBaseDefine())
		{
			if (current.definition is not CodeScope { varDefines: not null } body) continue;
			foreach (var field in body.varDefines)
			{
				if (!field.isMember() || field.isCompilerGenerated || field.isRef()) continue;
				if (holds(field.getTypeName(), needed, seen)) return true;
			}
		}
		return false;
	}

	// A type that holds what one of its fields needs, where it is destroyed first: in a field declared after that
	// field, or in a field of its own while the field that needs it is one of a base. Fields go from the last
	// declared to the first, and those of a base after them, so the needed value would be gone too early.
	internal static void validateFields(TypeDefine type)
	{
		if (type is GenericDefine || type.definition is not CodeScope { varDefines: not null } own) return;
		if (InitDefault.isHeaderType(type)) return;

		var isOwn = true;
		for (TypeDefine? current = type; current != null && !InitDefault.isHeaderType(current); current = current.getBaseDefine())
		{
			if (current.definition is CodeScope { varDefines: not null } body)
			{
				for (int index = 0; index < body.varDefines.Length; ++index)
				{
					var field = body.varDefines[index];
					if (!field.isMember() || field.isCompilerGenerated || field.isRef()) continue;
					var needs = find(field.getTypeName());
					if (needs.Count == 0) continue;

					// The fields of this type that are destroyed before `field`.
					var start = isOwn ? index + 1 : 0;
					for (int later = start; later < own.varDefines.Length; ++later)
					{
						var holder = own.varDefines[later];
						if (!holder.isMember() || holder.isCompilerGenerated || holder.isRef()) continue;
						foreach (var need in needs)
						{
							if (!holds(holder.getTypeName(), need.needed, new HashSet<TypeDefine>())) continue;
							var name = need.needed.nameToken.toText();
							var where = isOwn ? "is declared after it" : $"is a field of `{type.nameToken.toText()}`, while `{field.nameToken.toText()}` is one of its base `{current.nameToken.toText()}`";
							throw new Compiler.Error(
								$"The field `{field.nameToken.toText()}` must be destroyed before the `{name}` it was made from ({need.chain}), " +
								$"but the field `{holder.nameToken.toText()}` holds the `{name}` and {where}. " +
								$"Fields are destroyed from the last declared to the first, and those of a base after them: declare `{holder.nameToken.toText()}` before `{field.nameToken.toText()}`: {holder.nameToken.toError()}" + Compiler.guide("needs"));
						}
					}
				}
			}
			isOwn = false;
		}
	}

	private static readonly List<VarDefine> owned = new();   // Every owning variable of a module, or of a type.
	private static readonly List<VarDefine> finalized = new(); // Those that are finalized when the program ends.

	internal static void addVariable(VarDefine variable, bool isFinalized)
	{
		owned.Add(variable);
		if (isFinalized) finalized.Add(variable);
	}

	// A variable of a module whose type needs another, in a program where no variable of a module holds a value of
	// that type: what it was made from was a local or an entity, which ends before any variable does.
	internal static void validateVariables()
	{
		try
		{
			foreach (var variable in finalized)
			{
				foreach (var need in find(variable.getTypeName()))
				{
					var isHeld = false;
					foreach (var other in owned)
					{
						if (other != variable && holds(other.getTypeName(), need.needed, new HashSet<TypeDefine>())) isHeld = true;
					}
					if (isHeld) continue;

					var name = need.needed.nameToken.toText();
					throw new Compiler.Error(
						$"`{variable.nameToken.toText()}` must be destroyed before the `{name}` it was made from ({need.chain}), " +
						$"but no variable of a module holds a `{name}` in this program. A local ends before any variable of a module does, and so does an entity. " +
						$"Keep the `{name}` in a variable of a module, or in a type that such a variable holds: {variable.nameToken.toError()}" + Compiler.guide("needs"));
				}
			}
		}
		finally
		{
			owned.Clear();
			finalized.Clear();
		}
	}

	// The round in which a value of the type is destroyed when the program ends. 0 needs nothing. A type that
	// needs others is one above the highest of them, and the highest round goes first.
	internal static int level(TypeName? typeName)
	{
		return levelOf(find(typeName), new HashSet<TypeDefine>());
	}

	private static int levelOf(List<Need> needs, HashSet<TypeDefine> above)
	{
		var level = 0;
		foreach (var need in needs)
		{
			if (!above.Add(need.needed)) continue; // Two types that need each other: no order between them.
			var ofNeeded = new List<Need>();
			collectDefine(need.needed, new HashSet<TypeDefine>(), ofNeeded, "");
			var next = levelOf(ofNeeded, above) + 1;
			if (next > level) level = next;
			above.Remove(need.needed);
		}
		return level;
	}
}

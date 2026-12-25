namespace Ez;

using System.Collections.Generic;

// One `impl Type as Trait { ... }`: the type implements the trait.
// Each function of the trait is supplied by a function the type has, or by one written in the `impl`.
internal sealed class TraitImpl
{
	internal TypeDefine type;
	internal TypeDefine trait;
	internal Module module; // Where the `impl` is written.
	internal Token token;
	internal readonly List<FuncDefine> written = new(); // The functions written in the `impl`.
	internal readonly Dictionary<FuncDefine, FuncDefine> functions = new(); // Trait function to the function that implements it.

	// A type used where a trait is required, which implements the trait through a base type.
	internal sealed record InheritedUse(TypeDefine type, TraitImpl impl, Token token);

	internal static readonly List<TraitImpl> all = new();
	internal static readonly List<InheritedUse> inheritedUses = new();

	// A module whose generated code calls the functions of an `impl`: the module of a generic type or function
	// that is specialized with the implementing type.
	private sealed record ModuleUse(Module module, TraitImpl impl);
	private static readonly List<ModuleUse> moduleUses = new();

	internal static void begin()
	{
		all.Clear();
		inheritedUses.Clear();
		moduleUses.Clear();
	}

	internal static void recordUse(Module? module, TraitImpl impl)
	{
		if (module == null) return;
		foreach (var use in moduleUses)
		{
			if (use.module == module && use.impl == impl) return;
		}
		moduleUses.Add(new ModuleUse(module, impl));
	}

	// Run once every `impl` is validated: the calling modules declare the functions they will call.
	internal static void finish()
	{
		foreach (var use in moduleUses)
		{
			foreach (var target in use.impl.functions.Values)
			{
				use.module.addUsedFuncDefine(target);
				if (target.ownModule != use.module) target.isUsedByOtherModules = true;
			}
		}
		validateEffects();
	}

	internal TraitImpl(TypeDefine type, TypeDefine trait, Module module, Token token)
	{
		this.type = type;
		this.trait = trait;
		this.module = module;
		this.token = token;
		all.Add(this);
	}

	// The functions that implement a function of a trait, over every type that implements the trait.
	internal static List<FuncDefine> implementationsOf(FuncDefine declared)
	{
		var found = new List<FuncDefine>();
		foreach (var impl in all)
		{
			if (impl.trait != declared.ownDefine) continue;
			if (impl.functions.TryGetValue(declared, out var target)) found.Add(target);
		}
		return found;
	}

	// A trait function cannot declare effects yet, so a function that implements one has none.
	private static void validateEffects()
	{
		foreach (var impl in all)
		{
			foreach (var entry in impl.functions)
			{
				var mayFail = EffectAnalysis.mayFail(entry.Value);
				if (!mayFail && !EffectAnalysis.mayFault(entry.Value)) continue;
				var effect = mayFail ? "fail" : "fault";
				throw new Compiler.Error($"`{entry.Value.nameToken.toText()}` implements `{describe(entry.Key)}` of the trait `{impl.trait.nameToken.toText()}` and may `{effect}`. A function of a trait cannot declare effects yet, so its implementations must handle them: {entry.Value.nameToken.toError()}");
			}
		}
	}

	// `draw()`, `area() Num`, `scale(by Num)`: a trait function as its declaration reads.
	internal static string describe(FuncDefine function)
	{
		var text = function.nameToken.toText() + "(";
		if (function.parameters != null)
		{
			for (var i = 0; i < function.parameters.Length; ++i)
			{
				var parameter = function.parameters[i];
				if (i > 0) text += ", ";
				text += parameter.nameToken.toText();
				var type = parameter.getTypeName();
				if (type != null) text += " " + type.token.toText();
			}
		}
		text += ")";
		var result = function.returnDefine?.getTypeName();
		if (result != null) text += " " + result.token.toText();
		return text;
	}

	// The member function of `type` or one of its bases with the name and parameters of `wanted`.
	private static FuncDefine? findFunction(TypeDefine type, FuncDefine wanted, out FuncDefine? sameName)
	{
		sameName = null;
		for (TypeDefine? owner = type; owner != null && !InitDefault.isHeaderType(owner); owner = owner.getBaseDefine())
		{
			if (owner.definition is not CodeScope { funcDefines: not null } scope) continue;
			foreach (var function in scope.funcDefines)
			{
				if (function.keyToken.kind != Token.Kind.FuncKeyword || function.meToken == null) continue;
				if (!function.nameToken.isText(wanted.nameToken)) continue;
				if (TypeDefine.hasSameParameters(function, wanted)) return function;
				sameName = function;
			}
		}
		return null;
	}

	private static bool hasSameResult(FuncDefine first, FuncDefine second)
	{
		var a = first.returnDefine;
		var b = second.returnDefine;
		if (a == null || b == null) return a == null && b == null;
		if (a.isOut() != b.isOut() || a.isRef() != b.isRef()) return false;
		var aType = a.getTypeName();
		var bType = b.getTypeName();
		return aType != null && bType != null && UsedGenerics.typeNamesMatch(aType, bType);
	}

	// Every function of the trait is supplied, and the `impl` writes nothing else.
	internal void validate()
	{
		var typeName = this.type.nameToken.toText();
		var traitName = this.trait.nameToken.toText();

		var category = this.trait.traitCategory;
		if (category != null && category.keyToken.kind != this.type.keyToken.kind)
			throw new Compiler.Error($"`{traitName}` is a trait of `{category.nameToken.toText()}`, so only an `{category.keyToken.toText()}` implements it, and `{typeName}` is declared as `{this.type.keyToken.toText()}`: {this.token.toError()}");

		// A function the type already has is the one the trait uses, so the `impl` cannot write another.
		foreach (var function in this.written)
		{
			for (TypeDefine? owner = this.type; owner != null && !InitDefault.isHeaderType(owner); owner = owner.getBaseDefine())
			{
				if (owner.definition is not CodeScope { funcDefines: not null } scope) continue;
				foreach (var other in scope.funcDefines)
				{
					if (other == function || other.keyToken.kind != Token.Kind.FuncKeyword || other.meToken == null) continue;
					if (!other.nameToken.isText(function.nameToken) || !TypeDefine.hasSameParameters(other, function)) continue;
					if (owner == this.type)
						throw new Compiler.Error($"`{typeName}` already has `{describe(other)}` ({other.nameToken.toError()}), and `{traitName}` uses that function. Remove this one: {function.nameToken.toError()}");
					throw new Compiler.Error($"`{typeName}` has `{describe(other)}` from its base `{owner.nameToken.toText()}` ({other.nameToken.toError()}), and `{traitName}` uses that function. Replacing a base function is not supported yet: {function.nameToken.toError()}");
				}
			}
		}

		if (this.trait.definition is CodeScope { funcDefines: not null } traitScope)
		{
			foreach (var wanted in traitScope.funcDefines)
			{
				if (wanted.keyToken.kind != Token.Kind.FuncKeyword || wanted.nameToken.isGenerated()) continue;
				var found = findFunction(this.type, wanted, out var sameName);
				if (found == null)
				{
					var hint = sameName != null
						? $" Its `{sameName.nameToken.toText()}` has other parameters ({sameName.nameToken.toError()})."
						: "";
					throw new Compiler.Error($"`{typeName}` does not implement `{traitName}`: it has no `{describe(wanted)}`.{hint} Write the function in `{typeName}` or in this `impl`: {this.token.toError()}");
				}
				if (!hasSameResult(found, wanted))
					throw new Compiler.Error($"`{typeName}` does not implement `{traitName}`: `{found.nameToken.toText()}` must return what the trait declares, `{describe(wanted)}`: {found.nameToken.toError()}");
				this.functions[wanted] = found;
			}
		}

		foreach (var function in this.written)
		{
			if (this.functions.ContainsValue(function)) continue;
			throw new Compiler.Error($"`{describe(function)}` is not a function of the trait `{traitName}`. An `impl ... as {traitName}` writes the functions of the trait only; put this one in `impl {typeName} {{ }}`: {function.nameToken.toError()}");
		}
	}
}

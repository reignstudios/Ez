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
		FuncDefine.withRequirements.Clear();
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

	private static TypeDefine? actualType(TypeName? typeName)
	{
		var define = typeName?.getTypeDefine();
		return define?.getTypeDefine() ?? define;
	}

	// A value given to a binding of trait type, or a binding of trait type given to something else.
	// The value must be an `object` or `entity` whose type implements the trait; nothing converts back.
	internal static void validateConversion(TypeName? target, Node value, Token where)
	{
		if (where.isGenerated() || where.line < 0 || target == null) return;
		value = TakeAction.unwrapParentheses(value);
		if (value is Literal { token.kind: Token.Kind.NoneLiteral } || (value is not Call && value.isTypeName())) return;
		var targetDefine = actualType(target);
		var sourceName = value.getTypeName();
		var sourceDefine = actualType(sourceName);
		if (targetDefine == null || sourceDefine == null || sourceName == null || targetDefine == sourceDefine) return;
		if (targetDefine is GenericDefine || sourceDefine is GenericDefine) return;
		if (!targetDefine.isTrait() && !sourceDefine.isTrait()) return;
		if (target.hasPointerMarks() || sourceName.hasPointerMarks()) return;

		var targetText = targetDefine.nameToken.toText();
		var sourceText = sourceDefine.nameToken.toText();
		if (targetDefine.isTrait() && targetDefine.usesMe)
			throw new Compiler.Error($"`{targetText}` names `Me`, the type that implements it, so it is the constraint of a type parameter only and cannot be the type of a binding: {where.toError()}" + Compiler.guide("trait"));
		if (!targetDefine.isTrait())
			throw new Compiler.Error($"A binding of the trait `{sourceText}` does not convert to `{targetText}`: it does not know the type of the instance it refers to: {where.toError()}" + Compiler.guide("trait"));
		if (sourceDefine.isTrait())
			throw new Compiler.Error($"A binding of the trait `{sourceText}` does not convert to the trait `{targetText}`. Convert the instance where its own type is known: {where.toError()}" + Compiler.guide("trait"));
		if (!sourceDefine.isStoreHeap() || sourceDefine.isMemory())
			throw new Compiler.Error($"A binding of the trait `{targetText}` refers to an `object` or an `entity`, and `{sourceText}` is declared as `{sourceDefine.keyToken.toText()}`. Use the trait as the constraint of a type parameter instead: {where.toError()}" + Compiler.guide("trait"));
		if (sourceDefine.findTraitImpl(targetDefine) == null)
			throw new Compiler.Error($"`{sourceText}` does not implement `{targetText}`. Write `impl {sourceText} as {targetText} {{ }}`: {where.toError()}" + Compiler.guide("trait"));
		if (sourceDefine.isGeneric())
			throw new Compiler.Error($"A generic type such as `{sourceText}` cannot be given to a binding of a trait yet: {where.toError()}" + Compiler.guide("trait"));
	}

	// The traits `type` has a table for: an `object` or `entity` that is not generic, for each trait it implements
	// itself or through a base type.
	internal static List<TraitImpl> tablesOf(TypeDefine type)
	{
		var tables = new List<TraitImpl>();
		// A node, and a `piece` that holds aspects, has tables too: a loop binds it with `up parent Jointed`.
		var isInlineHost = type.isPiece() && !type.isGeneric() && (type.nodeHost != null || type.isAspectHost());
		if (type.isTrait() || (!type.isStoreHeap() && !isInlineHost) || type.isMemory() || type.isGeneric() || type.isAlias()) return tables;
		if (type.hasAttribute<CAttribute>() || (type.freeFuncDefine == null && !isInlineHost) || InitDefault.isHeaderType(type)) return tables;
		var builtIn = isInlineHost ? null : type.findBuiltInImpl();
		if (builtIn != null) tables.Add(builtIn);
		var current = type;
		while (current != null)
		{
			if (current.traitImpls != null)
			{
				foreach (var impl in current.traitImpls) tables.Add(impl);
			}
			current = current.getBaseDefine();
		}
		return tables;
	}

	// The module of a type with tables declares the functions its tables hold.
	private static void declareTables(CodeScope scope)
	{
		if (scope.typeDefines != null)
		{
			foreach (var type in scope.typeDefines)
			{
				foreach (var impl in tablesOf(type))
				{
					foreach (var target in impl.functions.Values)
					{
						type.ownModule?.addUsedFuncDefine(target);
						if (target.ownModule != type.ownModule) target.isUsedByOtherModules = true;
					}
				}
				if (type.definition is CodeScope body) declareTables(body);
			}
		}
		if (scope.modules != null)
		{
			foreach (var module in scope.modules)
			{
				if (module.definition is CodeScope body) declareTables(body);
			}
		}
	}

	// Run once every `impl` is validated: the calling modules declare the functions they will call.
	internal static void finish()
	{
		foreach (var package in Compiler.packages)
		{
			if (package.definition is CodeScope scope) declareTables(scope);
		}

		// A function of `impl List<Item Equal> { }` is written for each specialization that fits, called or not,
		// so the module of the type declares what those specializations call.
		foreach (var function in FuncDefine.withRequirements)
		{
			if (function.ownDefine is not TypeDefine { usedGenerics: not null } owner) continue;
			foreach (var specialization in owner.usedGenerics)
			{
				if (!function.fitsSpecialization(specialization)) continue;
				foreach (var requirement in function.requirements!)
				{
					if (requirement.parameter.index >= specialization.arguments.Length) continue;
					var argument = specialization.arguments[requirement.parameter.index];
					var given = actualType(argument.typeName) ?? argument.typeNode.findTail<TypeName>()?.getTypeDefine();
					given = given?.getTypeDefine() ?? given;
					if (given == null || given is GenericDefine) continue;
					var impl = given.findTraitImpl(requirement.trait);
					if (impl != null) recordUse(owner.ownModule, impl);
				}
			}
		}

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

	// `isWritten` is false for `Object` and `Entity`, which every type of the category implements without an `impl`.
	internal TraitImpl(TypeDefine type, TypeDefine trait, Module module, Token token, bool isWritten = true)
	{
		this.type = type;
		this.trait = trait;
		this.module = module;
		this.token = token;
		if (isWritten) all.Add(this);
	}

	// Every function a trait declares that some type implements. A call through a binding of the trait may run
	// any of its implementations, so what the analyses know of a declared function is what they know of all of those.
	internal static List<FuncDefine> declaredFunctions()
	{
		var found = new List<FuncDefine>();
		foreach (var impl in all)
		{
			foreach (var declared in impl.functions.Keys)
			{
				if (!found.Contains(declared)) found.Add(declared);
			}
		}
		return found;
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
				throw new Compiler.Error($"`{entry.Value.nameToken.toText()}` implements `{describe(entry.Key)}` of the trait `{impl.trait.nameToken.toText()}` and may `{effect}`. A function of a trait cannot declare effects yet, so its implementations must handle them: {entry.Value.nameToken.toError()}" + Compiler.guide("trait"));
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
				if (hasParametersOf(function, wanted, type)) return function;
				sameName = function;
			}
		}
		return null;
	}

	// As `TypeDefine.hasSameParameters`, with `Me` in the trait's function standing for `type`.
	private static bool hasParametersOf(FuncDefine function, FuncDefine wanted, TypeDefine type)
	{
		if (wanted.ownDefine is not TypeDefine { usesMe: true } trait) return TypeDefine.hasSameParameters(function, wanted);
		var count = function.parameters == null ? 0 : function.parameters.Length;
		if (count != (wanted.parameters == null ? 0 : wanted.parameters.Length)) return false;
		for (var i = 0; i < count; ++i)
		{
			var a = function.parameters![i];
			var b = wanted.parameters![i];
			if (a.keyToken.kind != b.keyToken.kind) return false;
			var aType = a.getTypeName();
			var bType = b.getTypeName();
			if (aType == null || bType == null) return false;
			if (actualType(bType) == trait)
			{
				if (actualType(aType) != type || aType.hasPointerMarks() || aType.isWeak() || aType.hasQuestionMark()) return false;
				continue;
			}
			if (!UsedGenerics.typeNamesMatch(aType, bType)) return false;
		}
		return true;
	}

	internal static bool hasSameResult(FuncDefine first, FuncDefine second)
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
		var typeName = this.type.writtenName();
		var traitName = this.trait.nameToken.toText();

		var category = this.trait.traitCategory;
		if (category != null && category.keyToken.kind != this.type.keyToken.kind)
			throw new Compiler.Error($"`{traitName}` is a trait of `{(category.isEntity() ? "Entity" : "Object")}`, so only an `{category.keyToken.toText()}` implements it, and `{typeName}` is declared as `{this.type.keyToken.toText()}`: {this.token.toError()}" + Compiler.guide("trait"));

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
						throw new Compiler.Error($"`{typeName}` already has `{describe(other)}` ({other.nameToken.toError()}), and `{traitName}` uses that function. Remove this one: {function.nameToken.toError()}" + Compiler.guide("trait"));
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
					if (this.type.nodeHost != null)
						throw new Compiler.Error($"The node `{typeName}` of `{this.type.nodeHost.nameToken.toText()}` takes `{traitName}` and has no `{describe(wanted)}`.{hint} Write the function in the node, or in `impl {typeName} {{ }}` inside an `impl {this.type.nodeHost.nameToken.toText()}`: {this.token.toError()}" + Compiler.guide("trait"));
					throw new Compiler.Error($"`{typeName}` does not implement `{traitName}`: it has no `{describe(wanted)}`.{hint} Write the function in `{typeName}` or in this `impl`: {this.token.toError()}" + Compiler.guide("trait"));
				}
				if (!hasSameResult(found, wanted))
					throw new Compiler.Error($"`{typeName}` does not implement `{traitName}`: `{found.nameToken.toText()}` must return what the trait declares, `{describe(wanted)}`: {found.nameToken.toError()}" + Compiler.guide("trait"));
				this.functions[wanted] = found;
			}
		}

		foreach (var function in this.written)
		{
			if (this.functions.ContainsValue(function)) continue;
			throw new Compiler.Error($"`{describe(function)}` is not a function of the trait `{traitName}`. An `impl ... as {traitName}` writes the functions of the trait only; put this one in `impl {typeName} {{ }}`: {function.nameToken.toError()}" + Compiler.guide("trait"));
		}
	}
}

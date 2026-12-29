namespace Ez;

using System.Collections.Generic;

// An entity is destroyed as the type its binding names: nothing is dispatched at run time. Freeing a derived
// entity through a base-typed parameter would remove a slot from the base type's storage and skip the derived `fini`.
// This keeps one fact per function and parameter, "may `free` what this parameter refers to", solved over the calls,
// and rejects every call that passes a derived entity into such a parameter.
// The facts are recorded by the ownership analysis (`TakeAction`) as it visits each `free` and each call.
internal static class BaseFreeAnalysis
{
	private const int meIndex = -1;
	private const int noIndex = -2;

	// Why a parameter may be freed: a `free` of it, or a call that passes it to a parameter that may be freed.
	private sealed class Cause
	{
		public TypeDefine? trait; // Set when the cause is a conversion to this trait.
		public Token token;
		public FuncDefine? callee;
		public int calleeIndex;
	}

	private sealed class Pass
	{
		public int index;
		public FuncDefine callee = null!;
		public int calleeIndex;
		public Token token;
	}

	private sealed class Upcast
	{
		public FuncDefine callee = null!;
		public int calleeIndex;
		public TypeDefine derived = null!;
		public TypeDefine baseType = null!;
		public Token token;
	}

	private sealed class Facts
	{
		public readonly Dictionary<int, Cause> frees = new();
		public readonly List<Pass> passes = new();
		public readonly HashSet<(Call call, int index)> seen = new();
	}

	// A `free` of an entity whose exact type is not known: it came from a field, a global or a call result.
	private sealed class StoredFree
	{
		public TypeDefine? trait; // Set when the entity is not freed but converted to this trait.
		public TypeDefine type = null!;
		public Token name;
		public Token token;
	}

	private static readonly List<StoredFree> storedFrees = new();
	private static readonly HashSet<FreeAction> seenFrees = new();
	private static readonly Dictionary<FuncDefine, Facts> functions = new();
	private static readonly List<Upcast> upcasts = new();
	private static readonly HashSet<(Call call, int index)> seenUpcasts = new();

	internal static void begin()
	{
		functions.Clear();
		upcasts.Clear();
		seenUpcasts.Clear();
		storedFrees.Clear();
		seenFrees.Clear();
	}

	private static Facts factsOf(FuncDefine function)
	{
		if (!functions.TryGetValue(function, out var facts))
		{
			facts = new Facts();
			functions.Add(function, facts);
		}
		return facts;
	}

	private static Node unwrap(Node node)
	{
		while (node is Parentheses parentheses) node = parentheses.node;
		return node;
	}

	// Which parameter of `function` the expression refers to: its index, `meIndex`, or `noIndex`.
	// A `ref` local set from a parameter stands for that parameter.
	private static int parameterOf(FuncDefine function, Node node)
	{
		for (var depth = 0; depth < 8; ++depth)
		{
			node = unwrap(node);
			if (node is not Name name || name is TypeName) return noIndex;
			if (name.isMe) return function.meToken != null || function.keyToken.kind == Token.Kind.FiniKeyword ? meIndex : noIndex;
			if (name.define is ParamDefine parameter)
			{
				if (function.parameters == null) return noIndex;
				for (var i = 0; i < function.parameters.Length; ++i)
					if (function.parameters[i] == parameter) return i;
				return noIndex;
			}
			if (name.define is VarDefine local && local.isLocal() && local.isRef() && local.assignment != null)
			{
				node = local.assignment.node;
				continue;
			}
			return noIndex;
		}
		return noIndex;
	}

	// True when the expression is known to refer to an instance of exactly its static type:
	// the variable of an `all` loop, or a local that holds what a constructor of that type built here.
	private static bool hasExactType(FuncDefine function, Node node, TypeDefine type)
	{
		for (var depth = 0; depth < 8; ++depth)
		{
			node = unwrap(node);
			if (node is FailHandler failHandler) { node = failHandler.node; continue; }
			if (node is FaultHandler faultHandler) { node = faultHandler.node; continue; }
			if (node is Call call)
			{
				var built = call.funcDefine;
				if (built == null || built.keyToken.kind != Token.Kind.InitKeyword || built.ownDefine is not TypeDefine owner) return false;
				return (owner.getTypeDefine() ?? owner) == type;
			}
			if (node is not Name name || name is TypeName) return false;
			// An `all` loop visits the storage of one exact type.
			if (name.define is VarDefine { isAllBinding: true }) return true;
			if (name.define is VarDefine local && local.isLocal() && local.assignment != null)
			{
				node = local.assignment.node;
				continue;
			}
			return false;
		}
		return false;
	}

	private static TypeDefine? entityOf(TypeName? typeName)
	{
		if (typeName == null || typeName.hasPointerMarks()) return null;
		var define = typeName.getTypeDefine();
		var actual = define?.getTypeDefine() ?? define;
		if (actual == null || actual is GenericDefine || !actual.isEntity() || InitDefault.isHeaderType(actual)) return null;
		return actual;
	}

	private static bool derivesFrom(TypeDefine derived, TypeDefine baseType)
	{
		if (derived == baseType) return false;
		var type = derived.getBaseDefine();
		while (type != null)
		{
			if (type == baseType) return true;
			type = type.getBaseDefine();
		}
		return false;
	}

	internal static void recordFree(FuncDefine? function, FreeAction free)
	{
		if (function == null || free.keyToken.isGenerated()) return;
		var index = parameterOf(function, free.node);
		if (index == noIndex)
		{
			var freed = entityOf(unwrap(free.node).getTypeName());
			if (freed == null || hasExactType(function, free.node, freed) || !seenFrees.Add(free)) return;
			var stored = new StoredFree();
			stored.type = freed;
			stored.token = free.keyToken;
			stored.name = unwrap(free.node) is Name freedName ? freedName.token : free.keyToken;
			storedFrees.Add(stored);
			return;
		}
		var facts = factsOf(function);
		if (facts.frees.ContainsKey(index)) return;
		var cause = new Cause();
		cause.token = free.keyToken;
		facts.frees.Add(index, cause);
	}

	// An entity given to a binding of trait type. The binding carries the functions and the destructors of the
	// entity's static type, so this counts as a `free` of it: the instance must be exactly that type.
	internal static void recordConversion(FuncDefine? function, Node value, TypeName? target, Token token)
	{
		if (function == null || token.isGenerated() || target == null || target.hasPointerMarks()) return;
		var targetDefine = target.getTypeDefine();
		var trait = targetDefine?.getTypeDefine() ?? targetDefine;
		if (trait == null || !trait.isTrait()) return;
		var source = entityOf(unwrap(value).getTypeName());
		if (source == null) return;

		var impl = source.findTraitImpl(trait);
		if (impl != null && impl.type != source) TraitImpl.inheritedUses.Add(new TraitImpl.InheritedUse(source, impl, token));

		var index = parameterOf(function, value);
		if (index == noIndex)
		{
			if (hasExactType(function, value, source)) return;
			var stored = new StoredFree();
			stored.trait = trait;
			stored.type = source;
			stored.token = token;
			stored.name = unwrap(value).findTail<Name>()?.token ?? token;
			storedFrees.Add(stored);
			return;
		}
		var facts = factsOf(function);
		if (facts.frees.ContainsKey(index)) return;
		var cause = new Cause();
		cause.trait = trait;
		cause.token = token;
		facts.frees.Add(index, cause);
	}

	internal static void recordCall(FuncDefine? function, Call call)
	{
		var callee = call.funcDefine;
		if (function == null || callee == null || call.openToken.isGenerated()) return;

		// The receiver of a function declared with `me`.
		if (callee.meToken != null && callee.keyToken.kind != Token.Kind.InitKeyword && callee.ownDefine is TypeDefine declaring)
		{
			var declaringType = declaring.getTypeDefine() ?? declaring;
			if (call.node is DotOperator dot && !dot.nodeA.isTypeName())
			{
				recordArgument(function, call, dot.nodeA, dot.nodeA.getTypeName(), callee, meIndex, declaringType);
			}
			else if (call.node is Name && function.meToken != null && function.ownDefine is TypeDefine own)
			{
				// An unqualified call inside a member function runs on `me`.
				recordReceiverMe(function, call, own.getTypeDefine() ?? own, callee, declaringType);
			}
		}

		if (callee.parameters == null || call.arguments == null) return;
		for (var i = 0; i < callee.parameters.Length && i < call.arguments.Length; ++i)
		{
			recordConversion(function, call.arguments[i], callee.parameters[i].getTypeName(), call.openToken);
			var parameterType = entityOf(callee.parameters[i].getTypeName());
			if (parameterType == null) continue;
			recordArgument(function, call, call.arguments[i], call.arguments[i].getTypeName(), callee, i, parameterType);
		}
	}

	private static void recordReceiverMe(FuncDefine function, Call call, TypeDefine own, FuncDefine callee, TypeDefine declaring)
	{
		var facts = factsOf(function);
		if (!facts.seen.Add((call, meIndex))) return;
		var pass = new Pass();
		pass.index = meIndex;
		pass.callee = callee;
		pass.calleeIndex = meIndex;
		pass.token = call.openToken;
		facts.passes.Add(pass);
		if (own.isEntity() && declaring.isEntity() && derivesFrom(own, declaring)) addUpcast(call, callee, meIndex, own, declaring);
	}

	private static void recordArgument(FuncDefine function, Call call, Node argument, TypeName? argumentType, FuncDefine callee, int calleeIndex, TypeDefine targetType)
	{
		var facts = factsOf(function);
		if (facts.seen.Add((call, calleeIndex)))
		{
			var index = parameterOf(function, argument);
			if (index != noIndex)
			{
				var pass = new Pass();
				pass.index = index;
				pass.callee = callee;
				pass.calleeIndex = calleeIndex;
				pass.token = call.openToken;
				facts.passes.Add(pass);
			}
		}

		if (!targetType.isEntity()) return;
		var source = entityOf(argumentType);
		if (source != null && derivesFrom(source, targetType)) addUpcast(call, callee, calleeIndex, source, targetType);
	}

	private static void addUpcast(Call call, FuncDefine callee, int calleeIndex, TypeDefine derived, TypeDefine baseType)
	{
		if (!seenUpcasts.Add((call, calleeIndex))) return;
		var upcast = new Upcast();
		upcast.callee = callee;
		upcast.calleeIndex = calleeIndex;
		upcast.derived = derived;
		upcast.baseType = baseType;
		upcast.token = call.openToken;
		upcasts.Add(upcast);
	}

	private static string parameterName(FuncDefine function, int index)
	{
		if (index == meIndex) return "me";
		return function.parameters![index].nameToken.toText();
	}

	private static string functionName(FuncDefine function)
	{
		var name = function.nameToken.toText();
		if (function.ownDefine is TypeDefine owner && function.meToken != null) return owner.nameToken.toText() + "." + name;
		return name;
	}

	// "`kill` frees `animal` (line 13 ...)", or "`outer` passes `animal` to `kill` (line 9 ...), `kill` frees `animal` (line 13 ...)".
	private static string describeChain(FuncDefine function, int index)
	{
		var text = "";
		for (var depth = 0; depth < 6; ++depth)
		{
			if (!functions.TryGetValue(function, out var facts) || !facts.frees.TryGetValue(index, out var cause)) break;
			if (text.Length > 0) text += ", ";
			if (cause.callee == null)
			{
				if (cause.trait != null) text += $"`{functionName(function)}` gives `{parameterName(function, index)}` to a binding of the trait `{cause.trait.nameToken.toText()}` ({cause.token.toError()})";
				else text += $"`{functionName(function)}` frees `{parameterName(function, index)}` ({cause.token.toError()})";
				return text;
			}
			text += $"`{functionName(function)}` passes `{parameterName(function, index)}` to `{functionName(cause.callee)}` ({cause.token.toError()})";
			function = cause.callee;
			index = cause.calleeIndex;
		}
		return text;
	}

	// A call whose body the compiler cannot see is assumed to free what it is given.
	private static bool isUnseen(FuncDefine callee)
	{
		return callee.hasAttribute<CAttribute>() && callee.definition is not CodeScope;
	}

	internal static void finish()
	{
		bool changed;
		do
		{
			changed = false;
			foreach (var entry in functions)
			{
				var facts = entry.Value;
				foreach (var pass in facts.passes)
				{
					if (facts.frees.ContainsKey(pass.index)) continue;
					if (!functions.TryGetValue(pass.callee, out var calleeFacts) || !calleeFacts.frees.ContainsKey(pass.calleeIndex)) continue;
					var cause = new Cause();
					cause.token = pass.token;
					cause.callee = pass.callee;
					cause.calleeIndex = pass.calleeIndex;
					facts.frees.Add(pass.index, cause);
					changed = true;
				}
			}
		} while (changed);

		foreach (var stored in storedFrees)
		{
			// Whether a type has derived types is known only now, with every module loaded.
			TypeDefine? derivedType = null;
			foreach (var entity in Compiler.entityDefines)
			{
				var actual = entity.getTypeDefine() ?? entity;
				if (!derivesFrom(actual, stored.type)) continue;
				derivedType = actual;
				break;
			}
			if (derivedType == null) continue;
			var name = stored.type.nameToken.toText();
			var derived = derivedType.nameToken.toText();
			if (stored.trait != null)
				throw new Compiler.Error($"`{stored.name.toText()}` may refer to a `{derived}` ({derivedType.nameToken.toError()}), and a binding of the trait `{stored.trait.nameToken.toText()}` would treat it as `{name}`. Convert an entity where its exact type is known: a parameter, a local that holds what `{name}(...)` built, or the variable of an `all` loop: {stored.token.toError()}" + Compiler.guide("free"));
			throw new Compiler.Error($"`{stored.name.toText()}` may refer to a `{derived}` ({derivedType.nameToken.toError()}), which this `free` would destroy as `{name}`. Free an entity through a binding of its exact type: a parameter, an `all` loop variable, or the local it was built into: {stored.token.toError()}" + Compiler.guide("free"));
		}

		// A derived entity used through a trait its base implements: the base's functions receive it as `me`.
		foreach (var use in TraitImpl.inheritedUses)
		{
			if (!use.type.isEntity()) continue;
			foreach (var target in use.impl.functions.Values)
			{
				if (!functions.TryGetValue(target, out var targetFacts) || !targetFacts.frees.ContainsKey(meIndex)) continue;
				var derived = use.type.nameToken.toText();
				var name = use.impl.type.nameToken.toText();
				var trait = use.impl.trait.nameToken.toText();
				throw new Compiler.Error($"`{derived}` implements `{trait}` through its base `{name}`, and {describeChain(target, meIndex)}, so the entity would be destroyed as `{name}`, not as `{derived}`: {use.token.toError()}" + Compiler.guide("free"));
			}
		}

		foreach (var upcast in upcasts)
		{
			var derived = upcast.derived.nameToken.toText();
			var name = upcast.baseType.nameToken.toText();
			if (isUnseen(upcast.callee))
			{
				throw new Compiler.Error($"`{derived}` cannot be passed as its base `{name}` to `{functionName(upcast.callee)}`: the compiler cannot see whether that function frees it, and the entity would be destroyed as `{name}`, not as `{derived}`: {upcast.token.toError()}" + Compiler.guide("free"));
			}
			if (!functions.TryGetValue(upcast.callee, out var facts) || !facts.frees.ContainsKey(upcast.calleeIndex)) continue;
			var chain = describeChain(upcast.callee, upcast.calleeIndex);
			throw new Compiler.Error($"`{derived}` cannot be passed as its base `{name}` here: {chain}, so the entity would be destroyed as `{name}`, not as `{derived}`: {upcast.token.toError()}" + Compiler.guide("free"));
		}
	}
}

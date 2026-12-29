namespace Ez;

using System.Collections.Concurrent;

public enum DefineContext
{
	Member,
	Parameter,
	Function,
	Generic
}

// ---

public abstract class NamedDefine : AttributedNode
{
	public Token keyToken;
	public Token? meToken;
	public Token nameToken;
	internal CodeScope? extensionScope;
	internal CodeScope? traitScope; // A default body of a trait: the scope of the trait, whose names the body may use.

	internal Node nameNode;

	public NamedDefine(
		Module? ownModule,
		KeyDefine? ownDefine,
		Scope? ownScope,
		Token? keyToken,
		Token? meToken,
		Token nameToken,
		Attribute[]? attributes
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		attributes)
	{
		this.keyToken = keyToken ?? default;
		this.meToken = meToken;
		this.nameToken = nameToken;

		this.nameNode = new Name(this.nameToken);

		if (NameIndex.parsed != null) NameIndex.parsed.Add(this); // `ez find` reads the definitions of a parse.
	}

	public bool hasKeyToken() { return this.keyToken.kind != Token.Kind.None; }
	public bool isLocal() { return this.ownDefine is FuncDefine; }
	public bool isMember() { return this.meToken != null; }
	public bool isGlobal() { return !this.isMember() && !this.isLocal(); }

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{ }

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{ }

	public bool isVarOrFunc()
	{
		return
			this is VarDefine ||
			this is EnumValueDefine || (
				this is FuncDefine fd && (
					fd.keyToken.kind != Token.Kind.InitKeyword ||
					fd.nameToken.kind == Token.Kind.LowerCaseWord
				)
			);
	}
}

// ---

public class UsedGenerics
{
	public readonly Generic[] arguments;
	private bool?[]? owningArguments;
	private readonly ConcurrentDictionary<(KeyDefine owner, TypeName type), TypeName> boundTypes = new();

	public UsedGenerics(Generic[] arguments)
	{
		this.arguments = arguments;
	}

	internal bool argumentMayOwn(int index)
	{
		this.owningArguments ??= new bool?[this.arguments.Length];
		if (this.owningArguments[index] is bool cached) return cached;
		
		var argument = this.arguments[index].typeName?.getTypeDefine();
		var actual = argument?.getTypeDefine() ?? argument;
		bool mayOwn = actual == null || actual is GenericDefine || actual.isOwningModifierAllowed();
		this.owningArguments[index] = mayOwn;
		return mayOwn;
	}

	internal TypeName bindType(KeyDefine owner, TypeName typeName)
	{
		return this.boundTypes.GetOrAdd((owner, typeName), key => key.type.substituteGenerics(key.owner, this));
	}

	internal TypeName getBoundType(KeyDefine owner, TypeName typeName)
	{
		if (this.boundTypes.TryGetValue((owner, typeName), out var bound)) return bound;
		if (!typeName.dependsOn(owner)) return typeName;

		throw new Compiler.Error($"Missing prepared generic binding for {typeName.token.toError()}");
	}

	internal static bool argumentsMatch(Generic a, Generic b)
	{
		if (a.value != null || b.value != null) return a.value == b.value;
		return a.typeName != null && b.typeName != null && typeNamesMatch(a.typeName, b.typeName);
	}

	public static bool typeNamesMatch(TypeName a, TypeName b)
	{
		return typeNamesMatch(a, b, false);
	}

	// `a` is the target of an assignment from `b`. An optional (`?`) target also accepts the unmarked type,
	// and a weak (`!`) target accepts the type under any mark.
	public static bool assignmentMatches(TypeName a, TypeName b)
	{
		var ignoreMark = false;
		if (a.isWeak()) ignoreMark = true;
		else if (a.hasQuestionMark() && b.markToken == null) ignoreMark = true;
		return typeNamesMatch(a, b, ignoreMark);
	}

	private static bool typeNamesMatch(TypeName a, TypeName b, bool ignoreMark)
	{
		if (a == b) return true;
		if (!ignoreMark && a.markToken?.kind != b.markToken?.kind) return false;
		if (a.isConst() != b.isConst()) return false;
		
		int pointerCount = a.pointerTokens?.Length ?? 0;
		if (pointerCount != (b.pointerTokens?.Length ?? 0)) return false;
		for (int i = 0; i < pointerCount; ++i)
		{
			if (a.pointerTokens![i].kind != b.pointerTokens![i].kind) return false;
		}

		var aDef = a.getTypeDefine();
		var bDef = b.getTypeDefine();
		if (aDef == null || bDef == null || aDef != bDef) return false;

		if (a.usedGenerics != null && a.usedGenerics == b.usedGenerics) return true;

		var aHasGen = (a.genericArgs != null && a.genericArgs.Length > 0);
		var bHasGen = (b.genericArgs != null && b.genericArgs.Length > 0);
		if (aHasGen != bHasGen) return false;

		if (aHasGen && bHasGen)
		{
			if (a.genericArgs!.Length != b.genericArgs!.Length) return false;
			for (int i = 0; i < a.genericArgs.Length; ++i)
			{
				if (!argumentsMatch(a.genericArgs[i], b.genericArgs[i])) return false;
			}
		}

		return true;
	}

	public static UsedGenerics? findOrAdd(ref UsedGenerics[]? generics, TypeName typeName)
	{
		if (typeName.usedGenerics != null)
		{
			var cached = typeName.usedGenerics;
			if (generics == null)
			{
				generics = [cached];
			}
			else if (generics.Find(g => g == cached) == null)
			{
				generics = generics.Add(cached);
			}
			return cached;
		}

		if (typeName.genericArgs == null || !typeName.hasConcreteGenericArgs()) return null;

		// Look for existing used generics which match TypeName's set.
		UsedGenerics? foundGenerics = null;
		if (generics != null)
		{
			var typeNameGenericsCount = typeName.genericArgs.Length;

			foreach (var usedGenerics in generics)
			{
				// Skip if TypeName generics counts don't match UsedGeneric.
				if (typeNameGenericsCount != usedGenerics.arguments.Length)
				{
					continue;
				}

				var isMatch = true;

				// Check each type in generics against the other for match.
				for (int i = 0; i < typeNameGenericsCount; ++i)
				{
					if (!argumentsMatch(typeName.genericArgs[i], usedGenerics.arguments[i]))
					{
						isMatch = false;
						break;
					}
				}

				if (isMatch)
				{
					foundGenerics = usedGenerics;
					break;
				}
			}
		}

		// If we didn't find a match, add the generics to used as new.
		if (foundGenerics == null)
		{
			foundGenerics = new UsedGenerics(typeName.genericArgs);

			// Add to used generics list.
			generics = (generics == null) ? [foundGenerics] : generics.Add(foundGenerics);
		}

		typeName.usedGenerics = foundGenerics;
		return foundGenerics;
	}
}

public class UsedDefine<T> where T : NamedDefine
{
	public T define;
	public UsedGenerics[]? generics;

	public UsedDefine(T define, UsedGenerics[]? generics)
	{
		this.define = define;
		this.generics = generics;
	}

	public UsedGenerics? findOrAddGenerics(TypeName typeName)
	{
		if (this.define is TypeDefine owner && owner.findOrAddGenerics(typeName) == null) return null;
		return UsedGenerics.findOrAdd(ref this.generics, typeName);
	}
}

// ---

public abstract class KeyDefine : NamedDefine
{
	public Definition? definition;

	public KeyDefine(
		Module? ownModule,
		KeyDefine? ownDefine,
		CodeScope? ownScope,
		Token keyToken,
		Token? meToken,
		Token nameToken,
		Attribute[]? attributes
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		keyToken,
		meToken,
		nameToken,
		attributes
	) { }

	public override void injectPreResolve(Module? ownModule, CodeScope? ownScope, Node? context)
	{
		//base.injectPreResolve(ownModule, scope);
		this.definition?.injectPreResolve(ownModule, ownScope);
	}

	public override void injectPostResolve(Module? ownModule, CodeScope? ownScope, Node? context)
	{
		//base.injectPostResolve(ownModule, scope);
		this.definition?.injectPostResolve(ownModule, ownScope);
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		base.resolveStructure(ownModule, ownScope, context);

		this.definition?.resolveStructure(ownModule, ownScope);
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		base.resolveStatements(ownModule, ownScope, context, caller);

		this.definition?.resolveStatements(ownModule, ownScope);
	}

	internal CodeScope getOrCreateCodeScope()
	{
		if (this.definition is CodeScope scope) return scope;
		if (this.definition != null)
			throw new Compiler.Error($"Expected a code scope for {this.nameToken.toError()}");
		scope = new CodeScope();
		this.setDefinition(scope);
		return scope;
	}

	public void setDefinition(Definition? definition)
	{
		if (definition == null)
		{
			// Allocate a empty scope to generated syntax can be injected anywhere.
			definition = new LocalScope()
			{
				openToken = Token.OpenBrace,
				closeToken = Token.CloseBrace,
				nodes = new Node[] { }
			};
		}

		this.definition = definition;

		if (definition is CodeScope defScope)
		{
			defScope.owner = this;
		}
	}

	public Module findModule(string name)
	{
		if (this.definition is CodeScope defScope)
		{
			return defScope.findModule(name);
		}

		throw new Compiler.Error($"Failed to find Module by name: {name}");
	}

	public TypeDefine findTypeDefine(string name)
	{
		if (this.definition is CodeScope defScope)
		{
			return defScope.findTypeDefine(name);
		}

		throw new Compiler.Error($"Failed to find TypeDefine by name: {name}");
	}

	//public FuncDefine findFuncDefine(string name, List<Parameter> parameters)
	//{
	//	if (this.definition is Scope defScope)
	//	{
	//		return defScope.findFuncDefine(name, parameters);
	//	}
	//	
	//	throw new Compiler.Error($"Failed to find FuncDefine by name: {name}");
	//}

	// The unnamed `init` that matches the call's arguments, or null. Leaves no failure notes on the call.
	internal FuncDefine? tryFindInit(Call call)
	{
		if (this.definition is not CodeScope defScope || defScope.funcDefines == null) return null;

		FuncDefine? best = null;
		var bestFit = -1;
		foreach (var funcDefine in defScope.funcDefines)
		{
			if (funcDefine.keyToken.kind != Token.Kind.InitKeyword || funcDefine.nameToken.kind == Token.Kind.LowerCaseWord) continue;
			if (!ExtensionAccess.allows(funcDefine)) continue;
			if (!funcDefine.hasMatchingParameters(call)) continue;
			var fit = funcDefine.numericFit(call);
			if (fit > bestFit)
			{
				best = funcDefine;
				bestFit = fit;
			}
		}
		call.pointerKindError = null;
		call.temporaryArgumentParameter = null;
		return best;
	}

	public FuncDefine findFuncDefine(Call call, bool isInit = false)
	{
		// `Name()` of a `@flags` enum is its empty set: the one constructor the compiler declares for it.
		var defScope = this.definition as CodeScope ?? (this as TypeDefine)?.flagsScope;
		if (defScope == null) throw new Compiler.Error($"Definition is not CodeScope: {nameToken.toText()}");
		if (defScope.funcDefines == null) throw new Compiler.Error($"Definition scope has no functions: {nameToken.toText()}");

		// Among the constructors that match, one whose numeric parameters have exactly the argument types wins,
		// then one with types of the same layout, then the first that matches.
		FuncDefine? best = null;
		var bestFit = -1;
		foreach (var funcDefine in defScope.funcDefines)
		{
			if (isInit && (funcDefine.keyToken.kind != Token.Kind.InitKeyword || funcDefine.nameToken.kind == Token.Kind.LowerCaseWord)) continue;
			if (!ExtensionAccess.allows(funcDefine)) continue;
			if (!funcDefine.hasMatchingParameters(call)) continue;
			var fit = funcDefine.numericFit(call);
			if (fit > bestFit)
			{
				best = funcDefine;
				bestFit = fit;
			}
			if (fit == 2) break;
		}
		if (best != null)
		{
			// A later candidate may have left its own failure notes on the call.
			call.pointerKindError = null;
			call.temporaryArgumentParameter = null;
			return best;
		}

		if (call.pointerKindError != null) throw new Compiler.Error($"{call.pointerKindError}: {call.openToken.toError()}");
		if (isInit)
		{
			// Name the constructors the type does have, so the caller can pick one.
			var listed = "";
			var count = 0;
			foreach (var funcDefine in defScope.funcDefines)
			{
				if (funcDefine.keyToken.kind != Token.Kind.InitKeyword || funcDefine.nameToken.kind == Token.Kind.LowerCaseWord) continue;
				if (!ExtensionAccess.allows(funcDefine)) continue;
				var text = "";
				if (funcDefine.parameters != null)
				{
					foreach (var parameter in funcDefine.parameters)
					{
						if (text.Length > 0) text += ", ";
						text += parameter.nameToken.toText();
						var parameterType = parameter.getTypeName();
						if (parameterType != null) text += " " + parameterType.token.toText();
					}
				}
				if (count > 0) listed += ", ";
				listed += $"`init({text})`";
				count++;
			}
			var typeText = this.nameToken.toText();
			if (count == 0) throw new Compiler.Error($"`{typeText}` has no `init` to construct it with: {call.openToken.toError()}");
			throw new Compiler.Error($"`{typeText}` has no `init` that takes these arguments. It has {listed}: {call.openToken.toError()}");
		}
		throw new Compiler.Error($"Failed to find FuncDefine of Call {call.openToken.toError()}");
	}
}

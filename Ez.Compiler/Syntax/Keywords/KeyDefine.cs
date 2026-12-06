namespace Ez;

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
	public TypeName[] typeNames;
	public TypeDefine[] typeDefines;
	private readonly System.Collections.Concurrent.ConcurrentDictionary<(TypeDefine owner, TypeName type), TypeName> boundTypes = new();

	internal TypeName bindType(TypeDefine owner, TypeName typeName)
	{
		return this.boundTypes.GetOrAdd((owner, typeName), key => key.type.substituteGenerics(key.owner, this));
	}

	internal TypeName getBoundType(TypeDefine owner, TypeName typeName)
	{
		if (this.boundTypes.TryGetValue((owner, typeName), out var bound)) return bound;
		if (!typeName.dependsOn(owner)) return typeName;
		throw new Compiler.Error($"Missing prepared generic binding for {typeName.token.toError()}");
	}

	public UsedGenerics(TypeName[] typeNames, TypeDefine[] typeDefines)
	{
		this.typeNames = typeNames;
		this.typeDefines = typeDefines;
	}

	public static bool typeNamesMatch(TypeName a, TypeName b)
	{
		if (a == b) return true;
		if (a.markToken?.kind != b.markToken?.kind || a.isConst() != b.isConst()) return false;
		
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
				var aArg = a.genericArgs[i].typeName;
				var bArg = b.genericArgs[i].typeName;
				if (aArg == null || bArg == null) return false;
				if (!typeNamesMatch(aArg, bArg)) return false;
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
				if (typeNameGenericsCount != usedGenerics.typeNames.Length)
				{
					continue;
				}

				var isMatch = true;

				// Check each type in generics against the other for match.
				for (int i = 0; i < typeNameGenericsCount; ++i)
				{
					var genericTypeName = typeName.genericArgs[i].typeName;
					if (genericTypeName == null || !typeNamesMatch(genericTypeName, usedGenerics.typeNames[i]))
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
			var usedGenericNames = new TypeName[0];
			var usedGenericTypes = new TypeDefine[0];
			foreach (var typeGeneric in typeName.genericArgs)
			{
				var genTypeName = typeGeneric.typeName;
				if (genTypeName == null) throw new Compiler.Error($"Expected TypeName - {typeName.token.toText()}");

				var genTypeDef = genTypeName.getTypeDefine();
				if (genTypeDef == null) throw new Compiler.Error($"Expected TypeDefine - {typeName.token.toText()}");

				usedGenericNames = usedGenericNames.Add(genTypeName);
				usedGenericTypes = usedGenericTypes.Add(genTypeDef);
			}
			foundGenerics = new UsedGenerics(usedGenericNames, usedGenericTypes);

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

	public FuncDefine findFuncDefine(Call call, bool isInit = false)
	{
		if (this.definition is not CodeScope defScope) throw new Compiler.Error($"Definition is not CodeScope: {nameToken.toText()}");
		if (defScope.funcDefines == null) throw new Compiler.Error($"Definition scope has no functions: {nameToken.toText()}");

		foreach (var funcDefine in defScope.funcDefines)
		{
			if (isInit && (funcDefine.keyToken.kind != Token.Kind.InitKeyword || funcDefine.nameToken.kind == Token.Kind.LowerCaseWord)) continue;
			if (funcDefine.hasMatchingParameters(call)) return funcDefine;
		}

		throw new Compiler.Error($"Failed to find FuncDefine of Call {call.openToken.toError()}");
	}
}

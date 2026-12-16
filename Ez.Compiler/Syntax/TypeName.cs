namespace Ez;

internal sealed class GenericValueParameter(Token name, TypeName declaredType) : Name(name)
{
	internal readonly TypeName declaredType = declaredType;
}

// ---

// ---

public class Generic
{
	public Node typeNode;
	public TypeName? typeName;
	internal SpecializationValue? value;
	internal GenericDefine? valueParameter => (this.typeNode as Name)?.define is GenericDefine { valueType: not null } parameter ? parameter : null;

	public Generic(Node typeNode)
	{
		this.typeNode = typeNode;
		this.value = SpecializationValue.tryCreate(typeNode);
	}

	public void resolveStructure(Module? ownModule, Scope? ownScope)
	{
		if (this.typeNode is Name name and not TypeName) name.resolveGenericValue(ownModule, ownScope);
		this.typeNode.resolveStructure(ownModule, ownScope, null);
		this.typeName = this.typeNode.getTypeName();
	}

	public void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		this.typeNode.resolveStatements(ownModule, ownScope, null, caller);
		this.typeName = this.typeNode.getTypeName();
	}
}

// ---

public class TypeName : Name
{
	public Generic[]? genericArgs;
	public Token[]? qualifierTokens;
	public Token? markToken;
	public Token[]? pointerTokens;
	public TypeDefine? typeDefine;
	public UsedGenerics? usedGenerics;

	internal bool isConst() =>
		this.qualifierTokens != null;

	internal bool hasDecorations() =>
		this.markToken != null ||
		this.pointerTokens != null ||
		this.qualifierTokens != null;

	public TypeName(Token token, Generic[]? genericArgs, Token[]? pointerTokens, Token? markToken = null, Token[]? qualifierTokens = null) : base(token)
	{
		this.pointerTokens = pointerTokens;
		this.markToken = markToken;
		this.qualifierTokens = qualifierTokens;
		this.genericArgs = genericArgs;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		// Resolve generic arguments.
		if (this.genericArgs != null)
		{
			foreach (var generic in this.genericArgs)
			{
				generic.resolveStructure(ownModule, ownScope);
			}
		}

		//// Resolve name structure.
		//base.resolveStructure(ownModule, ownScope);

		// Resolve type-name defines during structure pass.
		this.resolveDefine(ownModule, ownScope, context, null);

		if (this.define is TypeDefine typeDef)
		{
			this.typeDefine = typeDef;
		}

		this.validateGenericArity();
		this.validateTypeMarks();
		this.registerConcreteSpecialization();
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		// Resolve generic arguments.
		if (this.genericArgs != null)
		{
			foreach (var generic in this.genericArgs)
			{
				generic.resolveStatements(ownModule, ownScope, context, caller);
			}
		}

		// Resolve name statements.
		base.resolveStatements(ownModule, ownScope, context, caller);

		if (this.typeDefine == null)
		{
			this.typeDefine = this.define as TypeDefine;
		}

		this.validateGenericArity();
		this.validateTypeMarks();
		this.registerConcreteSpecialization();
	}

	private void registerConcreteSpecialization()
	{
		if (!this.hasConcreteGenericArgs() || this.define is not TypeDefine owner) return;
		if (this.getTypeName() is TypeName resolved)
			resolved.getTypeDefine()?.findOrAddGenerics(resolved);
		// An alias's arguments bind the alias, not the expanded target.
		if (owner.isAlias() && owner.isGeneric()) owner.findOrAddGenerics(this);
	}

	internal void validateTypeMarks()
	{
		if (this.markToken == null) return;

		var actualTypeDef = this.getTypeDefine();
		if (actualTypeDef == null || actualTypeDef is GenericDefine) return;

		actualTypeDef = actualTypeDef.getTypeDefine() ?? actualTypeDef;
		if (this.hasQuestionMark() && actualTypeDef.isStoreInline()) return;
		if (!actualTypeDef.isStoreHeap())
		{
			throw new Compiler.Error($"Type marks require a heap type, except `?` on a `ref` inline type: {this.markToken.Value.toError()}");
		}
	}

	private void validateGenericArity()
	{
		var actualTypeDef = this.define as TypeDefine;
		if (actualTypeDef == null || actualTypeDef is GenericDefine) return;

		if (actualTypeDef.isGeneric())
		{
			var expectedCount = actualTypeDef.genericDefines!.Length;
			var actualCount = (this.genericArgs != null) ? this.genericArgs.Length : 0;
			if (actualCount != expectedCount)
			{
				throw new Compiler.Error($"Expected {expectedCount} generic argument(s) for `{actualTypeDef.nameToken.toText()}`, got {actualCount}: {this.token.toError()}");
			}
			for (int i = 0; i < actualCount; ++i)
			{
				var argument = this.genericArgs![i];
				var expected = actualTypeDef.genericDefines[i].valueType;
				if (expected == null && argument.typeNode is TypeName) continue;
				// A qualified type such as `C.Char`.
				if (expected == null && argument.typeNode is DotOperator qualified && qualified.findTail<TypeName>() != null) continue;
				if (expected != null && (argument.value != null || argument.valueParameter != null))
				{
					var target = expected.getTypeDefine();
					var source = argument.typeName?.getTypeDefine();
					if (target == null || source == null || target is GenericDefine || target == source || (target.isNumeric && source.isNumeric)) continue;
				}
				throw new Compiler.Error($"Invalid generic argument {i + 1} for `{actualTypeDef.nameToken.toText()}`: {this.token.toError()}");
			}
		}
		else if (this.genericArgs != null && this.genericArgs.Length > 0)
		{
			throw new Compiler.Error($"Type `{actualTypeDef.nameToken.toText()}` is not generic: {this.token.toError()}");
		}
	}

	public bool hasConcreteGenericArgs()
	{
		if (this.genericArgs == null || this.genericArgs.Length == 0) return false;

		foreach (var arg in this.genericArgs)
		{
			if (arg.value != null) continue;
			if (arg.valueParameter != null) return false;
			if (arg.typeName == null) return false;
			if (arg.typeName.getTypeDefine() is GenericDefine) return false;
			if (arg.typeName.genericArgs != null && !arg.typeName.hasConcreteGenericArgs()) return false;
		}

		return true;
	}

	public TypeName substituteGenerics(TypeName? contextTypeName)
	{
		if (contextTypeName == null || contextTypeName.genericArgs == null) return this;
		return this.substituteGenerics(contextTypeName.getTypeDefine(), contextTypeName.usedGenerics, contextTypeName);
	}

	internal bool dependsOn(KeyDefine owner)
	{
		if (this.define is GenericDefine parameter && parameter.ownDefine == owner) return true;
		if (this.genericArgs != null)
		{
			foreach (var argument in this.genericArgs)
			{
				if (argument.valueParameter?.ownDefine == owner) return true;
				if (argument.typeName?.dependsOn(owner) == true) return true;
			}
		}
		return false;
	}

	internal TypeDefine? findGenericOwner()
	{
		if (this.define is GenericDefine parameter) return parameter.ownDefine as TypeDefine;
		if (this.genericArgs != null)
		{
			foreach (var argument in this.genericArgs)
			{
				var owner = argument.typeName?.findGenericOwner();
				if (owner != null) return owner;
			}
		}
		return null;
	}

	internal TypeName substituteGenerics(KeyDefine? owner, UsedGenerics? bindings, TypeName? contextTypeName = null)
	{
		if (owner == null) return this;

		if (this.define is GenericDefine genDef)
		{
			if (genDef.ownDefine != owner) return this;

			TypeName? argTypeName = null;
			if (bindings != null && genDef.index < bindings.arguments.Length)
			{
				argTypeName = bindings.arguments[genDef.index].typeName;
			}
			else if (contextTypeName?.genericArgs is Generic[] arguments && genDef.index < arguments.Length)
			{
				argTypeName = arguments[genDef.index].typeName;
			}

			if (argTypeName != null)
			{
				return this.applyDecorations(argTypeName);
			}

			return this;
		}

		if (this.genericArgs != null)
		{
			// Fast-path: when substituting a type's own self TypeName (e.g. `init` returning `Box<T>`)
			// with a concrete context TypeName of the same type (`Box<Int>`) and no extra marks, reuse `contextTypeName` directly!
			if (contextTypeName?.genericArgs != null &&
				!this.hasDecorations() &&
				!contextTypeName.hasDecorations() &&
				this.getTypeDefine() == contextTypeName.getTypeDefine() &&
				this.genericArgs.Length == contextTypeName.genericArgs.Length)
			{
				var isDirectIdentityMap = true;
				for (int i = 0; i < this.genericArgs.Length; ++i)
				{
					if (this.genericArgs[i].typeName is not TypeName argument || argument.hasDecorations() ||
						argument.define is not GenericDefine gd || gd.ownDefine != owner || gd.index != i)
					{
						isDirectIdentityMap = false;
						break;
					}
				}

				if (isDirectIdentityMap) return contextTypeName;
			}

			Generic[]? newArgs = null;

			for (int i = 0; i < this.genericArgs.Length; ++i)
			{
				if (this.genericArgs[i].valueParameter is GenericDefine valueParameter && valueParameter.ownDefine == owner)
				{
					var replacement = bindings?.arguments[valueParameter.index] ?? contextTypeName?.genericArgs?[valueParameter.index];
					if (replacement != null)
					{
						newArgs ??= (Generic[])this.genericArgs.Clone();
						newArgs[i] = replacement;
					}
					continue;
				}
				if (this.genericArgs[i].value != null) continue;
				var origArgName = this.genericArgs[i].typeName;
				var subArgName = origArgName?.substituteGenerics(owner, bindings, contextTypeName);
				if (subArgName != null && subArgName != origArgName)
				{
					newArgs ??= (Generic[])this.genericArgs.Clone();
					newArgs[i] = new Generic(subArgName) { typeName = subArgName };
				}
			}

			if (newArgs != null)
			{
				var substituted = new TypeName(this.token, newArgs, this.pointerTokens, this.markToken, this.qualifierTokens)
				{
					define = this.define,
					typeDefine = this.typeDefine
				};

				var actualTypeDef = substituted.getTypeDefine();
				if (Compiler.canRegisterSpecializations && actualTypeDef != null && substituted.hasConcreteGenericArgs())
				{
					actualTypeDef.findOrAddGenerics(substituted);
				}

				return substituted;
			}
		}

		return this;
	}

	internal TypeName applyDecorations(TypeName argument)
	{
		if (!this.hasDecorations()) return argument;

		if (this.markToken is Token outer && argument.markToken is Token inner && outer.kind != inner.kind)
			throw new Compiler.Error($"Conflicting type marks in generic substitution: {outer.toError()}");
		
		var pointers = argument.pointerTokens ?? this.pointerTokens;
		if (argument.pointerTokens != null && this.pointerTokens != null)
			pointers = [.. argument.pointerTokens, .. this.pointerTokens];
		
		var result = new TypeName(
			argument.token,
			argument.genericArgs,
			pointers,
			this.markToken ?? argument.markToken,
			this.qualifierTokens ?? argument.qualifierTokens
		) {
			define = argument.define,
			typeDefine = argument.typeDefine,
			usedGenerics = argument.usedGenerics
		};

		result.validateTypeMarks();
		
		return result;
	}

	public override TypeName? getTypeName()
	{
		if (this.define is TypeDefine alias &&
			alias.aliasTargetTypeName is TypeName target && (
				alias.isGeneric() ||
				target.genericArgs != null
			))
		{
			var expanded = target.substituteGenerics(alias, null, this);
			return this.applyDecorations(expanded.getTypeName() ?? expanded);
		}
		return this;
	}

	public override bool isTypeName()
	{
		return true;
	}

	public override bool hasMemoryAddress()
	{
		return false; // Override Name's virtual cause TypeNames never hold Memory.
	}

	public override int getPointerDepth(DefineContext context, int depth)
	{
		var defaultCount = (this.typeDefine != null && this.typeDefine.isPointer(context)) ? 1 : 0;
		var typeMarksCount = this.pointerTokens?.Length ?? 0;
		return depth + defaultCount + typeMarksCount;
	}

	public bool isOptional()
	{
		return this.hasQuestionMark();
	}

	public bool hasQuestionMark()
	{
		return this.markToken?.kind == Token.Kind.QuestionMark;
	}

	public bool hasPointerMarks()
	{
		return this.pointerTokens != null;
	}

	public bool isPointerWhenMember()
	{
		if (this.typeDefine == null) throw new Compiler.Error($"TypeName's TypeDefine is null: {this.token.toText()}");
		if (this.typeDefine.isPointerWhenMember()) return true;
		return this.hasPointerMarks() || this.markToken != null;
	}

	public bool isPointerWhenPassed()
	{
		if (this.typeDefine == null) throw new Compiler.Error($"TypeName's TypeDefine is null: {this.token.toText()}");
		if (this.typeDefine.isPointerWhenPassed()) return true;
		return this.hasPointerMarks() || this.markToken != null;
	}

	public bool isEnum()
	{
		return (this.typeDefine != null && this.typeDefine.isEnum());
	}

	public bool isTextual()
	{
		if (this.typeDefine == Compiler.ezType_Text) return true;
		if (this.typeDefine == Compiler.cType_Char && this.hasPointerMarks()) return true;
		return false;
	}

	public bool isNilable()
	{
		if (this.typeDefine == Compiler.cType_Void) return true; // NOTE: `nil` literal sets TypeDefine as `void`.. might want to make a special `Nil` type for this in the future.
		return this.hasPointerMarks() || this.markToken != null;
	}

	public bool isWeak()
	{
		return this.markToken?.kind == Token.Kind.ExclamationMark;
	}
}

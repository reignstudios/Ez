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
	internal Node? constraintNode; // On a type parameter of a declaration, `<Item Drawable>`: what follows the name.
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

	// `Some.Path.Name<Args>`: what is written before the `.`, noted by the parser for a name with arguments.
	internal Node? pathPrefix;
	// For such a name: where it is written. The name is looked up through the path, and its arguments from here.
	internal Scope? argumentScope;

	public TypeName(Token token, Generic[]? genericArgs, Token[]? pointerTokens, Token? markToken = null, Token[]? qualifierTokens = null) : base(token)
	{
		this.pointerTokens = pointerTokens;
		this.markToken = markToken;
		this.qualifierTokens = qualifierTokens;
		this.genericArgs = genericArgs;
	}

	private bool isTraitMe;

	private static TypeDefine? findEnclosingTrait(Scope? scope)
	{
		while (scope != null)
		{
			var owner = scope.owner;
			if (owner is TypeDefine type) return type.isTrait() ? type : null;
			if (owner is KeyDefine { ownDefine: TypeDefine ownerType }) return ownerType.isTrait() ? ownerType : null;
			if (owner == null || owner.ownScope == scope) return null;
			scope = owner.ownScope;
		}
		return null;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		// Resolve generic arguments.
		if (this.genericArgs != null)
		{
			foreach (var generic in this.genericArgs)
			{
				generic.resolveStructure(ownModule, ownScope ?? this.argumentScope);
			}
		}

		//// Resolve name structure.
		//base.resolveStructure(ownModule, ownScope);

		// Resolve type-name defines during structure pass.
		// Inside a trait, `Me` is the type that implements it. It is held as the trait until an `impl` says which.
		var meTrait = this.genericArgs == null && context == null && this.token.toText() == "Me" ? findEnclosingTrait(ownScope) : null;
		if (meTrait != null)
		{
			this.define = meTrait;
			this.isTraitMe = true;
			meTrait.usesMe = true;
		}
		else if (!this.isPrebound) this.resolveDefine(ownModule, ownScope, context, null);

		if (this.define is Module { isTemplate: true } template) throw ModuleBinding.unbound(this, template);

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
				if (ownScope == null && this.argumentScope != null) generic.resolveStatements(ownModule, this.argumentScope, null, caller);
				else generic.resolveStatements(ownModule, ownScope, context, caller);
			}
		}

		// Resolve name statements. `Me` inside a trait is already bound to the trait.
		if (!this.isTraitMe) base.resolveStatements(ownModule, ownScope, context, caller);

		if (this.define is Module { isTemplate: true } template) throw ModuleBinding.unbound(this, template);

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
			throw new Compiler.Error($"Type marks require a heap type, except `?` on a `ref` inline type: {this.markToken.Value.toError()}" + Compiler.guide("ref"));
		}

		// A `memory` header has no generation ID to validate a weak reference against.
		if (this.isWeak() && actualTypeDef.isMemory())
		{
			throw new Compiler.Error($"A `memory` type cannot be weakly referenced: {this.markToken.Value.toError()}" + Compiler.guide("memory"));
		}
	}

	private void validateGenericArity()
	{
		var actualTypeDef = this.define as TypeDefine;
		if (actualTypeDef == null || actualTypeDef is GenericDefine) return;

		// `Pair<Int Num>`: two names without a `,` are a parameter and its constraint, which belong on a declaration.
		if (this.genericArgs != null)
		{
			foreach (var generic in this.genericArgs)
			{
				if (generic.typeNode is TypeName { constraintNode: Node constraint } constrained)
					throw new Compiler.Error($"Expected `,` between the type arguments `{constrained.token.toText()}` and `{constraint.findTail<TypeName>()?.token.toText()}`: {constrained.token.toError()}");
			}
		}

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
				if (expected == null) actualTypeDef.genericDefines[i].validateArgument(argument, actualTypeDef, this.token);
				if (expected == null && argument.typeNode is TypeName) continue;
				// A qualified type such as `C.Char`.
				if (expected == null && argument.typeNode is DotOperator qualified && qualified.findTail<TypeName>() != null) continue;
				if (expected != null && (argument.value != null || argument.valueParameter != null))
				{
					var target = expected.getTypeDefine();
					var source = argument.typeName?.getTypeDefine();
					if (target == null || source == null || target is GenericDefine || target == source || (target.isNumeric && source.isNumeric && BoolRules.sameKind(target, source))) continue;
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
		var defaultCount = (this.typeDefine != null && this.typeDefine.isPointer(context) && !this.isAspectArray()) ? 1 : 0;
		var typeMarksCount = this.pointerTokens?.Length ?? 0;
		return depth + defaultCount + typeMarksCount;
	}

	// `Aspect[]` is the inline storage of an entity type's aspects: its elements are the aspects themselves, not references.
	internal bool isAspectArray()
	{
		if (this.pointerTokens == null || this.pointerTokens[0].kind != Token.Kind.ArrayPtr || this.markToken != null) return false;
		var define = this.getTypeDefine();
		define = define?.getTypeDefine() ?? define;
		return define != null && define.isAspect();
	}

	// The position of the last `[]` mark, or -1. Every mark after it is an instance (`*`) mark.
	internal static int findLastArrayMark(Token[]? marks, int count)
	{
		if (marks == null) return -1;
		var index = count - 1;
		while (index >= 0 && marks[index].kind != Token.Kind.ArrayPtr) --index;
		return index;
	}

	// Instance (`*`) levels at the end are added or removed implicitly, so two mark lists agree when the rest is identical.
	private static bool pointerMarksAgree(Token[]? source, int sourceCount, Token[]? target, int targetCount)
	{
		var sourceCore = findLastArrayMark(source, sourceCount) + 1;
		var targetCore = findLastArrayMark(target, targetCount) + 1;
		if (sourceCore != targetCore) return false;
		for (int i = 0; i < sourceCore; ++i)
		{
			if (source![i].kind != target![i].kind) return false;
		}
		return true;
	}

	// A `Text` converts to a C string and nothing converts to a `Text` on its own. Returns the error text, or null when
	// neither side is a `Text` (`handled` false) or the conversion is allowed.
	private static string? findTextConversionError(TypeName target, TypeDefine targetDefine, int targetCount, Node source, TypeName sourceType, TypeDefine sourceDefine, int sourceCount, out bool handled)
	{
		var textDefine = Compiler.ezType_Text?.getTypeDefine();
		var sourceIsText = textDefine != null && sourceDefine == textDefine && sourceCount == 0;
		var targetIsText = textDefine != null && targetDefine == textDefine && targetCount == 0;
		handled = sourceIsText || targetIsText;
		if (!handled || (sourceIsText && targetIsText)) return null;

		if (sourceIsText)
		{
			// The characters, as they are: `string` is a NUL-terminated C string.
			if (targetDefine == Compiler.cType_Char && targetCount == 1)
			{
				if (!target.isConst() && source is not Literal)
					return $"Cannot convert `Text` to `{describeMarks(target, false)}`: the characters of a `Text` cannot be written. Declare the destination `const`";
				return null;
			}
			return $"Cannot convert `Text` to `{describeMarks(target, false)}`; a `Text` converts only to a `const C.Char*` or `const C.Char[]`";
		}

		if (sourceDefine == Compiler.cType_Char && sourceCount == 1)
			return $"Cannot convert `{describeMarks(sourceType, false)}` to `Text` implicitly, since a C string has no text header; write `Text(value)`, which copies it";
		return $"Cannot convert `{describeMarks(sourceType, false)}` to `Text`";
	}

	private static string describeMarks(TypeName type, bool flexible)
	{
		var text = type.token.toText();
		if (type.pointerTokens != null)
		{
			foreach (var mark in type.pointerTokens)
			{
				if (mark.kind == Token.Kind.ArrayPtr) text += Lexer.ArrayPointer;
				else text += "*";
			}
		}
		if (flexible) text += Lexer.ArrayPointer;
		return text;
	}

	// Checks the pointer marks of a conversion from `source` to `target`. Returns the error text, or null when allowed.
	// An array pointer (`[]`) only becomes an instance by indexing; an instance may be used as an array of one.
	internal static string? findPointerKindError(TypeName? target, Node source)
	{
		if (target == null) return null;
		source = TakeAction.unwrapParentheses(source);
		var sourceType = source.getTypeName();
		if (sourceType == null) return null;

		var targetDefine = target.getTypeDefine()?.getTypeDefine();
		var sourceDefine = sourceType.getTypeDefine()?.getTypeDefine();
		if (targetDefine == null || sourceDefine == null || targetDefine is GenericDefine || sourceDefine is GenericDefine) return null;
		if (targetDefine == Compiler.cType_Void || sourceDefine == Compiler.cType_Void) return null;
		if (AutoCastAttribute.allows(sourceType, target)) return null;

		var sourceMarks = sourceType.pointerTokens;
		var flexible = source.findTail<Name>()?.define is VarDefine { flexibleArrayToken: not null } && source is Name or DotOperator;
		if (flexible)
		{
			if (sourceMarks == null) sourceMarks = [Token.ArrayPointer];
			else sourceMarks = [.. sourceMarks, Token.ArrayPointer];
		}
		var sourceCount = sourceMarks == null ? 0 : sourceMarks.Length;
		var targetMarks = target.pointerTokens;
		var targetCount = targetMarks == null ? 0 : targetMarks.Length;

		var textError = findTextConversionError(target, targetDefine, targetCount, source, sourceType, sourceDefine, sourceCount, out var isTextConversion);
		if (isTextConversion) return textError;
		// C strings convert between `Char*` and `Char[]`.
		if (targetDefine == Compiler.cType_Char && sourceDefine == Compiler.cType_Char && targetCount == 1 && sourceCount == 1) return null;
		var agrees = pointerMarksAgree(sourceMarks, sourceCount, targetMarks, targetCount);
		if (!agrees)
		{
			var targetArray = findLastArrayMark(targetMarks, targetCount);
			agrees = targetArray >= 0 && pointerMarksAgree(sourceMarks, sourceCount, targetMarks, targetArray);
		}
		if (!agrees)
			return $"Cannot convert `{describeMarks(sourceType, flexible)}` to `{describeMarks(target, false)}`; an array pointer (`[]`) only becomes an instance by indexing, or cast with `Type::value`";

		// A pointer binds to existing storage; it never stores a value through itself or points at a hidden temporary.
		if (sourceCount < targetCount && !isAddressable(source))
			return $"Cannot bind `{describeMarks(target, false)}` to a value without an address; assign the value to a local first";
		return null;
	}

	private static bool isAddressable(Node source)
	{
		source = TakeAction.unwrapParentheses(source);
		if (source is Literal) return false;
		if (source is Call or CopyAction or TakeAction or UnaryOperator) return false;
		if (source is BinaryOperator binary) return binary.token.kind == Token.Kind.NilHandlerOperator && binary.hasMemoryAddress();
		if (source is Bracket { indexCall: not null }) return false;
		if (source is Bracket bracket) return isAddressable(bracket.node) || bracket.node.getTypeName()?.pointerTokens != null;
		if (source is DotOperator dot)
		{
			if (dot.implicitInitializer != null || dot.memoryLayoutType != null) return false;
			return dot.nodeB is Name { define: VarDefine field } && !field.isDef();
		}
		if (source is Name name)
		{
			if (name.implicitInitializer != null) return false;
			if (name.define is ParamDefine) return true; // A parameter is storage for the length of the call.
			return name.define is VarDefine variable && !variable.isDef();
		}
		return source.hasMemoryAddress();
	}

	// `const` protects content, so the protection must survive a conversion: a `const` source cannot be bound by a
	// destination that is not `const`. `binds` is false when the destination receives a copy of the value.
	// Returns the error text, or null when allowed.
	internal static string? findConstDropError(TypeName? target, Node source, bool binds)
	{
		if (target == null || target.isConst()) return null;
		if (!binds && !target.hasPointerMarks()) return null;
		source = TakeAction.unwrapParentheses(source);
		if (source is Literal or CopyAction) return null;
		if (source is BinaryOperator { token.kind: Token.Kind.CastOperator }) return null; // An explicit cast may drop `const`.
		if (source is Call { producesOwnerResult: true }) return null;
		if (!BinaryOperator.isConstTarget(source)) return null;

		// A value read out of `const` storage is a copy, unless the destination points at it.
		var sourceType = source.getTypeName();
		if (sourceType == null) return null;
		var sourceDefine = sourceType.getTypeDefine();
		sourceDefine = sourceDefine?.getTypeDefine() ?? sourceDefine;
		if (sourceDefine is GenericDefine) return null;
		return $"Cannot convert `const {describeMarks(sourceType, false)}` to `{describeMarks(target, false)}`: the conversion drops `const`. Declare the destination `const`";
	}

	internal static void validateConst(TypeName? target, Node source, bool binds, Token token)
	{
		var error = findConstDropError(target, source, binds);
		if (error != null) throw new Compiler.Error($"{error}: {token.toError()}");
	}

	internal static void validatePointerKinds(TypeName? target, Node source, Token token)
	{
		var error = findPointerKindError(target, source);
		if (error != null) throw new Compiler.Error($"{error}: {token.toError()}");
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

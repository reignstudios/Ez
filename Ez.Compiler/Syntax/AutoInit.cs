namespace Ez;

// Implicit conversions: a constructor marked `@autoInit` takes one value and is called without being written
// wherever its type is expected and a value of its parameter's type is given.
internal static class AutoInit
{
	private static TypeDefine? actual(TypeDefine? define)
	{
		return define?.getTypeDefine() ?? define;
	}

	private static bool isPlain(TypeName typeName)
	{
		return !typeName.hasPointerMarks() && !typeName.isWeak() && !typeName.hasQuestionMark();
	}

	// The conversion from the type of `source` to `target`, or null. `hidden` receives one that exists but is not in view.
	internal static FuncDefine? find(TypeName? target, Node source, out FuncDefine? hidden)
	{
		hidden = null;
		if (target == null || !isPlain(target)) return null;
		var targetDefine = actual(target.getTypeDefine());
		if (targetDefine == null || targetDefine is GenericDefine || targetDefine.definition is not CodeScope scope || scope.funcDefines == null) return null;

		source = TakeAction.unwrapParentheses(source);
		if (source is Literal { token.kind: Token.Kind.NoneLiteral } || (source is not Call && source.isTypeName())) return null;
		var sourceType = source is Literal literal ? literal.getInferredTypeName() : source.getTypeName();
		if (sourceType == null || !isPlain(sourceType)) return null;
		var sourceAlias = sourceType.getTypeDefine();
		var sourceDefine = actual(sourceAlias);
		if (sourceDefine == null || sourceDefine is GenericDefine) return null;
		if (sourceDefine == targetDefine || sourceDefine.isSameOrDerivedFrom(targetDefine)) return null;

		// A parameter of exactly the value's type wins over one of a type that only shares its layout.
		FuncDefine? layoutMatch = null;
		foreach (var function in scope.funcDefines)
		{
			if (function.keyToken.kind != Token.Kind.InitKeyword || !function.hasAttribute<AutoInitAttribute>()) continue;
			if (function.parameters == null || function.parameters.Length != 1) continue;
			var parameterType = function.parameters[0].getTypeName();
			if (parameterType == null || !isPlain(parameterType)) continue;
			var parameterAlias = parameterType.getTypeDefine();
			if (actual(parameterAlias) != sourceDefine) continue;
			if (!ExtensionAccess.allows(function))
			{
				hidden = function;
				continue;
			}
			if (parameterAlias == sourceAlias) return function;
			if (layoutMatch == null) layoutMatch = function;
		}
		if (layoutMatch != null)
		{
			hidden = null;
			return layoutMatch;
		}

		// An integer of another width converts through the 32 or 64 bit conversion of its sign.
		var wider = widerInteger(sourceType, sourceAlias, sourceDefine);
		if (wider == null || wider == sourceDefine) return null;
		foreach (var function in scope.funcDefines)
		{
			if (function.keyToken.kind != Token.Kind.InitKeyword || !function.hasAttribute<AutoInitAttribute>()) continue;
			if (function.parameters == null || function.parameters.Length != 1) continue;
			var parameterType = function.parameters[0].getTypeName();
			if (parameterType == null || !isPlain(parameterType)) continue;
			var parameterAlias = parameterType.getTypeDefine();
			if (actual(parameterAlias) != wider) continue;
			if (!ExtensionAccess.allows(function))
			{
				hidden = function;
				continue;
			}
			hidden = null;
			return function;
		}
		return null;
	}

	private static TypeDefine? widerInteger(TypeName sourceType, TypeDefine? sourceAlias, TypeDefine sourceDefine)
	{
		// A `Bool` is not a number, so it does not widen to one.
		if (sourceDefine.isBoolean) return null;
		var integer = sourceDefine.getAttribute<IntegerAttribute>();
		if (integer == null) return null;
		var size = MemoryLayout.resolve(sourceType).size;
		TypeDefine? target;
		if (integer.signed) target = size <= 4 ? Compiler.ezType_Int32 : Compiler.ezType_Int64;
		else target = size <= 4 ? Compiler.ezType_UInt32 : Compiler.ezType_UInt64;
		return actual(target);
	}

	internal static bool exists(TypeName? target, Node source)
	{
		return find(target, source, out _) != null;
	}

	// ` A conversion ... is not in view`, for the error of a value that was not converted.
	internal static string describeHidden(FuncDefine? hidden)
	{
		if (hidden?.ownModule == null) return "";
		var path = hidden.ownModule.textPath();
		return $" A conversion is written in module `{path}`, which is not in view here: add `using {path}`.";
	}

	// `source` as it is, or wrapped in the conversion to `target` when one is in view.
	internal static Node convert(Node source, TypeName? target, Module? ownModule, Scope? ownScope, Token where)
	{
		var saved = ExtensionAccess.enter(ownScope, null);
		FuncDefine? conversion;
		FuncDefine? hidden;
		try
		{
			conversion = find(target, source, out hidden);
		}
		finally
		{
			ExtensionAccess.leave(saved);
		}

		if (conversion == null)
		{
			// Nothing else turns a value into a piece or tuple of another type, so say so here.
			var targetDefine = target == null || !isPlain(target) ? null : actual(target.getTypeDefine());
			if (targetDefine != null && targetDefine is not GenericDefine && takesOnlyItsOwn(targetDefine) && isUnrelatedTo(source, targetDefine) &&
				!AutoCastAttribute.allows(TakeAction.unwrapParentheses(source).getTypeName(), target))
			{
				var plain = TakeAction.unwrapParentheses(source);
				var name = (plain is Literal literal ? literal.getInferredTypeName() : plain.getTypeName())!.token.toText();
				var targetName = targetDefine.nameToken.toText();
				throw new Compiler.Error($"Cannot convert `{name}` to `{targetName}`: no conversion from `{name}` is in view.{describeHidden(hidden)} Write one as `impl {targetName} {{ init(value {name}) @autoInit {{ ... }} }}`: {where.toError()}" + Compiler.guide("autoInit"));
			}
			return source;
		}

		var owner = (TypeDefine)conversion.ownDefine!;
		var typeName = new Name(owner.nameToken) { define = owner, isPrebound = true };
		var call = new Call(typeName, where, where, new[] { source })
		{
			funcDefine = conversion,
			isImplicitInitializer = true
		};
		if (ownModule != null)
		{
			ownModule.addUsedFuncDefine(conversion);
			if (conversion.ownModule != ownModule) conversion.isUsedByOtherModules = true;
		}
		call.resolveStatements(ownModule, ownScope, null, null);
		return call;
	}

	// True for a value of a known plain type that is not `target` or derived from it.
	// A type whose values come only from the type itself or from one derived from it: a `piece`, a `tuple`,
	// an `object`, an `entity`, and a `struct` of the program. A number type of C takes other numbers.
	private static bool takesOnlyItsOwn(TypeDefine target)
	{
		if (target.isOwningInlineType()) return true;
		if (target.hasAttribute<CAttribute>() || target.isNumeric || target.isBoolean || target.isTrait()) return false;
		return target.isStruct() || target.isEntity() || target.keyToken.kind == Token.Kind.ObjectKeyword;
	}

	private static bool isUnrelatedTo(Node source, TypeDefine target)
	{
		source = TakeAction.unwrapParentheses(source);
		if (source.getTypeDefine() is TypeDefine given && (actual(given)?.isTrait() == true)) return false;
		if (source is Literal { token.kind: Token.Kind.NoneLiteral } || (source is not Call && source.isTypeName())) return false;
		var type = source.getTypeName();
		if (type == null || type.hasPointerMarks()) return false;
		var define = actual(type.getTypeDefine());
		if (define == null || define is GenericDefine || define == Compiler.cType_Void) return false;
		return define != target && !define.isSameOrDerivedFrom(target);
	}

	internal static void validate(FuncDefine function)
	{
		if (!function.hasAttribute<AutoInitAttribute>()) return;
		if (function.keyToken.kind != Token.Kind.InitKeyword)
			throw new Compiler.Error($"`@autoInit` marks a constructor (`init`): {function.nameToken.toError()}" + Compiler.guide("autoInit"));
		if (function.parameters == null || function.parameters.Length != 1)
			throw new Compiler.Error($"An `@autoInit` constructor takes exactly one parameter, the value it converts: {function.keyToken.toError()}" + Compiler.guide("autoInit"));
	}
}

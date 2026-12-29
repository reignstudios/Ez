namespace Ez;

public class CopyAction : KeyAction
{
	public Node node;
	internal Call? call;
	internal bool isMemberCopy;
	internal bool isAutomatic; // Written by the compiler for an `@autoCopy` type.
	internal bool hasValidatedBindingKind;
	internal Token.Kind validatedBindingKind = Token.Kind.None;

	public CopyAction(
		Module? ownModule,
		KeyDefine? ownDefine,
		CodeScope? ownScope,
		Token keyToken,
		Node node,
		bool isMemberCopy = false
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		keyToken
	)
	{
		this.node = node;
		this.isMemberCopy = isMemberCopy;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		this.node.resolveStructure(ownModule, ownScope, null);
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		TakeAction.validateOwnershipOperand(this.node, this.keyToken);
		this.node.resolveStatements(ownModule, ownScope, null, caller);

		if (this.node.isTypeName() || (this.node is Literal lit && lit.token.kind == Token.Kind.NoneLiteral))
		{
			throw new Compiler.Error($"`copy` requires a value, `object`, `entity`, or `tuple` instance target: {this.keyToken.toError()}" + Compiler.guide("copy"));
		}

		var nodeTypeName = this.node.getTypeName();
		var nodeTypeDef = this.node.getTypeDefine();
		if (nodeTypeName == null || nodeTypeDef == null)
		{
			throw new Compiler.Error($"Failed to resolve target type of `copy`: {this.keyToken.toError()}");
		}

		validateTargetType(nodeTypeName, nodeTypeDef, this.isMemberCopy, this.keyToken);

		var actualTypeDef = nodeTypeDef.getTypeDefine() ?? nodeTypeDef;
		if (!nodeTypeName.hasPointerMarks() && actualTypeDef.definition is CodeScope typeScope && typeScope.varDefines != null)
		{
			foreach (var field in typeScope.varDefines)
			{
				if (field.flexibleArrayToken != null)
					throw new Compiler.Error($"Cannot copy a flexible array instance without its tail size: {this.keyToken.toError()}" + Compiler.guide("copy"));
			}
		}
		if (findEnclosingGenericType(this.ownDefine) is TypeDefine ownerGenericType &&
			containsGenericParameter(nodeTypeName))
		{
			ownerGenericType.registerGenericCopyAction(this);
		}

		if (!nodeTypeName.isWeak() &&
			!nodeTypeName.hasPointerMarks() &&
			actualTypeDef is not GenericDefine &&
			actualTypeDef.copyFuncDefine != null)
		{
			var copyFunc = actualTypeDef.copyFuncDefine;
			var copyFuncName = new Name(TypeDefine._copy_NameToken)
			{
				define = copyFunc
			};

			ownModule?.addUsedFuncDefine(copyFunc);
			if (copyFunc.ownModule != ownModule)
			{
				copyFunc.isUsedByOtherModules = true;
			}

			registerConcreteGenericCopyDeps(actualTypeDef, nodeTypeName);

			this.call = new Call(
				new DotOperator(
					Token.DotOperator,
					this.node,
					copyFuncName
				),
				Token.OpenParameter,
				Token.CloseParameter
			)
			{
				funcDefine = copyFunc
			};
		}
	}

	internal static TypeDefine? findEnclosingGenericType(KeyDefine? define)
	{
		var current = define;
		while (current != null)
		{
			if (current is TypeDefine typeDef && typeDef.isGeneric())
			{
				return typeDef;
			}
			current = current.ownDefine;
		}
		return null;
	}

	internal static bool containsGenericParameter(TypeName? typeName)
	{
		if (typeName == null) return false;
		if (typeName.getTypeDefine() is GenericDefine) return true;

		if (typeName.genericArgs != null)
		{
			foreach (var arg in typeName.genericArgs)
			{
				if (containsGenericParameter(arg.typeName)) return true;
			}
		}

		return false;
	}

	internal static void registerConcreteGenericCopyDeps(TypeDefine genericOwner, TypeName instantiatedTypeName)
	{
		if (instantiatedTypeName.genericArgs == null) return;

		foreach (var arg in instantiatedTypeName.genericArgs)
		{
			var argTypeName = arg.typeName;
			if (argTypeName == null || argTypeName.isWeak() || argTypeName.hasPointerMarks()) continue;

			var argTypeDef = argTypeName.getTypeDefine();
			if (argTypeDef == null || argTypeDef is GenericDefine) continue;

			var actualArgTypeDef = argTypeDef.getTypeDefine() ?? argTypeDef;
			if (actualArgTypeDef.copyFuncDefine != null)
			{
				genericOwner.ownModule?.addUsedFuncDefine(actualArgTypeDef.copyFuncDefine);
				if (actualArgTypeDef.copyFuncDefine.ownModule != genericOwner.ownModule)
				{
					actualArgTypeDef.copyFuncDefine.isUsedByOtherModules = true;
				}
			}

			registerConcreteGenericCopyDeps(actualArgTypeDef, argTypeName);
		}
	}

	internal static void validateTargetType(TypeName resolvedTypeName, TypeDefine resolvedTypeDef, bool isMemberCopy, Token errorToken)
	{
		if (isMemberCopy) return;

		if (resolvedTypeName.isWeak())
		{
			throw new Compiler.Error($"`copy` cannot be used on weak `!` bindings: {errorToken.toError()}" + Compiler.guide("copy"));
		}

		if (resolvedTypeName.hasPointerMarks())
		{
			throw new Compiler.Error($"`copy` cannot be used on raw pointer `*` types: {errorToken.toError()}" + Compiler.guide("copy"));
		}

		var actualTypeDef = resolvedTypeDef.getTypeDefine() ?? resolvedTypeDef;
		if (actualTypeDef is GenericDefine) return;

		if (actualTypeDef.isTrait())
		{
			throw new Compiler.Error($"Cannot copy a binding of the trait `{actualTypeDef.nameToken.toText()}`: a trait does not say how the instance is copied: {errorToken.toError()}" + Compiler.guide("copy"));
		}

		if (actualTypeDef.ownsRawMemory())
		{
			throw new Compiler.Error($"Cannot copy `{actualTypeDef.nameToken.toText()}`: it owns raw memory (a pointer field released by a `fini`), which the copy would share: {errorToken.toError()}" + Compiler.guide("copy"));
		}

		switch (actualTypeDef.keyToken.kind)
		{
			case Token.Kind.ObjectKeyword:
			case Token.Kind.EntityKeyword:
			case Token.Kind.TupleKeyword:
				break;
			case Token.Kind.PieceKeyword:
				if (actualTypeDef.nodeHost != null)
					throw new Compiler.Error($"{actualTypeDef.describePinned()} cannot be copied: {errorToken.toError()}" + Compiler.guide("copy"));
				if (actualTypeDef.hasAspectMembers() || actualTypeDef.hasAttribute<CAttribute>())
					throw new Compiler.Error($"Cannot copy a `piece` containing `aspect` fields or using external storage: {errorToken.toError()}" + Compiler.guide("piece"));
				break;

			case Token.Kind.EnumKeyword:
			case Token.Kind.UnionKeyword:
			case Token.Kind.StructKeyword:
			case Token.Kind.TraitKeyword:
				if (resolvedTypeName.hasQuestionMark())
				{
					throw new Compiler.Error($"`copy` is not supported on optional (`?`) value types: {errorToken.toError()}" + Compiler.guide("copy"));
				}
				break;

			default:
				throw new Compiler.Error($"`copy` is only valid on `object`, `entity`, `piece`, `tuple`, and value types: {errorToken.toError()}" + Compiler.guide("copy"));
		}
	}

	internal static Node unwrapParentheses(Node expr)
	{
		while (expr is Parentheses paren)
		{
			expr = paren.node;
		}
		return expr;
	}

	internal static void validateOwningTarget(Node? expr, Token.Kind targetBindingKind)
	{
		if (expr == null) return;
		var unwrapped = unwrapParentheses(expr);
		if (unwrapped is not CopyAction copyAction) return;

		if (targetBindingKind != Token.Kind.None || !copyAction.hasValidatedBindingKind)
		{
			copyAction.hasValidatedBindingKind = true;
			copyAction.validatedBindingKind = targetBindingKind;
		}

		validateOwningTargetForType(copyAction, copyAction.getTypeName(), copyAction.getTypeDefine(), copyAction.validatedBindingKind);
	}

	internal static void validateOwningTargetForType(CopyAction copyAction, TypeName? typeName, TypeDefine? typeDef, Token.Kind targetBindingKind)
	{
		if (typeName == null || typeDef == null || typeName.isWeak() || typeName.hasPointerMarks()) return;

		var actualTypeDef = typeDef.getTypeDefine() ?? typeDef;
		if (actualTypeDef is GenericDefine) return;

		if (actualTypeDef.isOwningModifierAllowed())
		{
			var isOwning = targetBindingKind == Token.Kind.VarKeyword ||
				targetBindingKind == Token.Kind.OutKeyword ||
				targetBindingKind == Token.Kind.InKeyword;
			if (!isOwning)
			{
				throw new Compiler.Error($"`copy` of `{actualTypeDef.keyToken.toText()}` produces an owned instance and must be bound to an owning target (`var`, `out`, or `in`), not `ref`: {copyAction.keyToken.toError()}" + Compiler.guide("copy"));
			}
		}
	}

	public override TypeName? getTypeName() { return this.node.getTypeName(); }
	public override TypeDefine? getTypeDefine() { return this.node.getTypeDefine(); }
	public override bool isTypeName() { return false; }
	public override bool hasMemoryAddress() { return false; }

	public override int getPointerDepth(DefineContext context, int depth)
	{
		var typeName = this.getTypeName();
		return (typeName != null) ? typeName.getPointerDepth(context, depth) : depth;
	}
}

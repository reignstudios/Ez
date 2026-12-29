namespace Ez;

public abstract class DataDefine : NamedDefine
{
	protected Node? typeNode;
	protected TypeName? typeName;
	protected TypeDefine? typeDefine;
	public Assignment? assignment;
	internal System.Collections.Generic.List<DataDefine>? borrowSources; // The locals and parameters whose storage a `ref` of an inline type has been aimed at.
	internal bool refersToLiteral; // A `ref` that has been aimed at a text literal, which nothing may write.
	internal Call? borrowedCall; // A `ref` bound to (a part of) what this call returned by reference.
	internal VarDefine? readOnlySource; // A `ref` bound to a place its module may not write: the field that forbids it.

	public DataDefine(
		Module? ownModule,
		KeyDefine? ownDefine,
		Scope? ownScope,
		Token? keyToken,
		Token? meToken,
		Token nameToken,
		Node? typeNode,
		Attribute[]? attributes,
		Assignment? assignment
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		keyToken,
		meToken,
		nameToken,
		attributes)
	{
		this.typeNode = typeNode;
		this.assignment = assignment;
	}

	internal Node? writtenTypeNode => this.typeNode; // The type as it is written, for `NameIndex`.

	public bool isDef() { return this.keyToken.kind == Token.Kind.DefKeyword; }
	public bool isVar() { return this.keyToken.kind == Token.Kind.VarKeyword; }
	public bool isRef() { return this.keyToken.kind == Token.Kind.RefKeyword; }
	public bool isIn() { return this.keyToken.kind == Token.Kind.InKeyword; }
	public bool isOut() { return this.keyToken.kind == Token.Kind.OutKeyword; }

	// `in` and `out` on a type that is a generic parameter move an owner where the specialization has one.
	// A specialization with a value type (or a weak or raw pointer) passes it by value instead.
	internal bool hasGenericOwnership()
	{
		return (this.isIn() || this.isOut()) && this.typeDefine is GenericDefine { valueType: null };
	}

	internal bool movesOwner(TypeName? resolvedTypeName)
	{
		if (!this.isIn() && !this.isOut()) return false;
		if (!this.hasGenericOwnership() || resolvedTypeName == null) return true;
		if (resolvedTypeName.isWeak() || resolvedTypeName.hasPointerMarks()) return false;

		var resolved = resolvedTypeName.getTypeDefine();
		resolved = resolved?.getTypeDefine() ?? resolved;
		if (resolved == null || resolved is GenericDefine) return true;
		return resolved.isOwningModifierAllowed();
	}

	public Token.Kind getEffectiveKeyKind(TypeDefine? resolvedTypeDef = null)
	{
		if (this.hasKeyToken() && resolvedTypeDef != null && this.hasGenericOwnership())
		{
			var resolved = resolvedTypeDef.getTypeDefine() ?? resolvedTypeDef;
			if (resolved is not GenericDefine && !resolved.isOwningModifierAllowed()) return Token.Kind.VarKeyword;
		}
		if (this.hasKeyToken()) return this.keyToken.kind;

		var checkTypeDef = (resolvedTypeDef ?? this.typeDefine)?.getTypeDefine() ?? (resolvedTypeDef ?? this.typeDefine);
		if (checkTypeDef != null && checkTypeDef.isPointerWhenPassed())
		{
			return Token.Kind.RefKeyword;
		}

		return Token.Kind.VarKeyword;
	}

	// True when this binding refers to the storage of the value it is given, instead of holding a copy of it.
	internal bool bindsToSource(TypeName? resolvedTypeName)
	{
		var checkTypeName = resolvedTypeName ?? this.typeName;
		if (checkTypeName == null) return false;
		if (checkTypeName.hasPointerMarks()) return true;
		if (this.isIndirectRef(checkTypeName)) return true;

		var checkTypeDef = checkTypeName.getTypeDefine() ?? this.typeDefine;
		checkTypeDef = checkTypeDef?.getTypeDefine() ?? checkTypeDef;
		if (checkTypeDef == null || checkTypeDef is GenericDefine || !checkTypeDef.isPointerWhenMember()) return false;
		return this.getEffectiveKeyKind(checkTypeDef) == Token.Kind.RefKeyword;
	}

	public override TypeName? getTypeName() { return this.typeName?.getTypeName(); }
	public override TypeDefine? getTypeDefine() { return this.typeDefine; }

	public override bool hasMemoryAddress() { return true; }

	public bool isIndirectRef(TypeName? resolvedTypeName = null)
	{
		var checkTypeName = resolvedTypeName ?? this.typeName;
		if (checkTypeName == null) return false;

		var checkTypeDef = checkTypeName.getTypeDefine() ?? this.typeDefine;
		if (checkTypeDef != null && checkTypeDef.isPointerWhenMember()) return false;

		if (this.isRef()) return true;
		if (checkTypeName.hasPointerMarks()) return false;

		// Default (unmarked) parameters of pass-by-reference value-layout types (`piece`, `tuple`)
		// are passed as non-owning borrows (`ref`) per Ez.Design/Specification/Bindings.md.
		if (this is ParamDefine && !this.hasKeyToken() && checkTypeDef != null && checkTypeDef.isPointerWhenPassed())
		{
			return true;
		}

		// An unmarked `piece` or `tuple` return is a borrow as well.
		if (this is ReturnDefine && !this.hasKeyToken() && !this.nameToken.isGenerated() && this.nameToken.kind != Token.Kind.InitKeyword && checkTypeDef != null && checkTypeDef is not GenericDefine && checkTypeDef.isPointerWhenPassed())
		{
			return true;
		}

		return false;
	}

	public override int getPointerDepth(DefineContext context, int depth)
	{
		var baseDepth = (this.typeName != null) ? this.typeName.getPointerDepth(context, depth) : depth;
		var typeDef = this.typeName?.getTypeDefine() ?? this.typeDefine;
		if (typeDef != null && typeDef.isPointer(context)) return baseDepth;
		return baseDepth + (this.isIndirectRef() ? 1 : 0);
	}

	// A field that a trait gives to a type: the scope and module of the trait, where the type of the field is named.
	internal Scope? declaredScope;
	internal Module? declaredModule;

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		base.resolveStructure(ownModule, ownScope, context);

		if (this.typeNode != null)
		{
			if (this.declaredScope != null) this.typeNode.resolveStructure(this.declaredModule, this.declaredScope, null);
			else this.typeNode.resolveStructure(ownModule, ownScope, null);
			this.typeName = this.typeNode.getTypeName();
			this.typeDefine = this.typeName!.getTypeDefine();
		}

		if (this.assignment != null)
		{
			this.assignment.resolveStructure(ownModule, ownScope);
		}
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		base.resolveStatements(ownModule, ownScope, context, caller);

		if (this.typeNode != null)
		{
			if (this.declaredScope != null) this.typeNode.resolveStatements(this.declaredModule, this.declaredScope, null, caller);
			else this.typeNode.resolveStatements(ownModule, ownScope, null, caller);
		}

		if (this.assignment != null)
		{
			if (this.isDef() && TakeAction.unwrapParentheses(this.assignment.node) is BinaryOperator { isFormattedText: true })
				throw new Compiler.Error($"A `def` is a compile-time value, and a text literal with backticks around a value is built when it runs; write it as `r\"...\"` or `p\"...\"`, or use a `var`: {this.nameToken.toError()}" + Compiler.guide("def"));
			this.assignment.resolveStatements(ownModule, ownScope);
			if (this.typeName != null && !this.nameToken.isGenerated())
				this.assignment.node = AutoInit.convert(this.assignment.node, this.typeName, ownModule, ownScope, this.nameToken);
			if (this.getEffectiveKeyKind() is Token.Kind.VarKeyword or Token.Kind.OutKeyword or Token.Kind.InKeyword)
				this.assignment.node = AutoCopy.wrap(this.assignment.node, this.typeName ?? this.assignment.node.getTypeName(), ownModule, ownScope, this.nameToken);
			DecimalLiteral.validateConversion(this.assignment.node, this.typeName, this.nameToken);
			if (this.typeName != null) BoolRules.validateConversion(this.typeName, this.assignment.node, this.nameToken);
			if (this.typeName != null) TraitImpl.validateConversion(this.typeName, this.assignment.node, this.nameToken);

			if (this.typeName != null) validateNilAssignment(this.typeName, this.assignment.node, this.nameToken);
			if (this.typeName != null) TypeName.validatePointerKinds(this.typeName, this.assignment.node, this.nameToken);
			if (this.typeName != null && !this.nameToken.isGenerated())
				TypeName.validateConst(this.typeName, this.assignment.node, this.bindsToSource(this.typeName), this.nameToken);

			// Lookup type name and define from assignment if it's not explicitly provided.
			if (this.typeName == null)
			{
				var initializer = TakeAction.unwrapParentheses(this.assignment.node);
				this.typeName = initializer is Literal literal ? literal.getInferredTypeName() : initializer.getTypeName();
				if (this.typeName == null) throw new Compiler.Error("Failed to get TypeName of DataDefine assignment.");
			}

			if (this.typeDefine == null)
			{
				this.typeDefine = this.typeName.getTypeDefine();
				if (this.typeDefine == null) throw new Compiler.Error("Failed to get TypeDefine of DataDefine assignment.");
			}
		}
	}

	internal static void validateNilAssignment(TypeName target, Node value, Token token)
	{
		if (!target.isNilable() && TakeAction.unwrapParentheses(value) is Literal { token.kind: Token.Kind.NoneLiteral })
			throw new Compiler.Error($"Cannot assign `nil` to a non-optional type: {token.toError()}");
	}

	internal virtual void validateResolvedType(TypeName? resolvedTypeName, TypeDefine? resolvedTypeDef)
	{ }

	// A weak (`!`) binding never owns, so it is declared with `ref`. This checks the binding's own type:
	// a `var` of a generic type `T` may still receive a weak type argument.
	protected void validateWeakBinding(Token errorToken)
	{
		if (this.typeName == null || !this.typeName.isWeak() || this.isRef()) return;

		throw new Compiler.Error($"A weak `!` binding must be declared with `ref`: {errorToken.toError()}" + Compiler.guide("ref"));
	}

	protected void validateQuestionMark(TypeName resolvedTypeName, TypeDefine actualTypeDef, string kindLabel, Token errorToken)
	{
		// A binding of trait type refers to any implementing instance through a vtable. Only the static use exists so far.
		if (!resolvedTypeName.hasQuestionMark()) return;

		if (actualTypeDef.isStoreInline() &&
			(!this.isRef() || (this is not ParamDefine && (this is not VarDefine local || local.isMember()))))
		{
			throw new Compiler.Error($"Optional inline types require a `ref` local or parameter: {resolvedTypeName.token.toError()}" + Compiler.guide("ref"));
		}
	}

	protected void validateOwnedObjectModifier(Token.Kind modifierKind, string modifierText, string kindLabel, TypeName resolvedTypeName, TypeDefine actualTypeDef, Token errorToken)
	{
		if (this.hasGenericOwnership()) return;
		if (this.keyToken.kind == modifierKind &&
			(resolvedTypeName.isWeak() || resolvedTypeName.hasPointerMarks() || !actualTypeDef.isOwningModifierAllowed()))
		{
			throw new Compiler.Error($"`{modifierText}` {kindLabel} can only be used with owned `object` or `tuple` types: {errorToken.toError()}" + Compiler.guide("object"));
		}
	}

	public bool isEntity() { return this.typeDefine!.isEntity(); }
	public bool isAspect() { return this.typeDefine!.isAspect(); }
	public bool isOptional() { return this.typeName!.isOptional(); }

	public string getItemsName() { return $"_{this.nameToken.toText()}Array"; }
}

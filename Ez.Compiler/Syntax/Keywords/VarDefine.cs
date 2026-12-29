namespace Ez;

public class VarDefine : DataDefine
{
	public Token? flexibleArrayToken;

	// `var me.x|y|z T`: the fields declared together, in order. Each of them holds the same list.
	internal System.Collections.Generic.List<VarDefine>? swizzleGroup;

	internal bool reportedUnset;
	internal bool needsNilInit; // An assignment tests whether it replaces an owner, so the local must start as nil.
	internal bool isCompilerGenerated;
	internal bool isThreadLocal; // Each thread has its own (a heap type's lists of freed and lost instances).
	internal bool isIteratorBinding;
	internal bool isAllBinding; // The variable of an `all` loop: one item of one entity type's storage.
	internal bool isConsumedByTake; // Some path ends this local with a consuming `take`, which leaves it nil.
	internal bool isFaultBinding; // The error a typed `!!` clause caught; it owns the error for the clause's block.

	public override int getPointerDepth(DefineContext context, int depth)
	{
		return base.getPointerDepth(context, depth + (this.flexibleArrayToken != null ? 1 : 0));
	}

	// `byRef`: the iterator yields `ref T`, so the loop variable names the yielded item itself.
	internal void setIteratorBindingType(TypeName type, bool byRef)
	{
		if (byRef) this.keyToken.kind = Token.Kind.RefKeyword;
		this.typeName = type;
		this.typeDefine = type.getTypeDefine();
		this.isIteratorBinding = true;
	}

	public VarDefine(
		Module? ownModule,
		KeyDefine? ownDefine,
		Scope? ownScope,
		Token keyToken,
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
		typeNode,
		attributes,
		assignment
	) { }

	public override bool hasMemoryAddress()
	{
		return !this.isDef();
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		if (this.meToken != null && this.nameToken.isText(Lexer.baseName))
			throw new Compiler.Error($"A member cannot be named `base`: `me.base` is the base part of a type: {this.nameToken.toError()}" + Compiler.guide("construction"));
		this.validatePlacement();
		// A value written on a field was passed to C as it stood. A field gets its value in an `init`.
		if (this.meToken != null && !this.isDef() && this.assignment != null)
			throw new Compiler.Error($"The field `{this.nameToken.toText()}` cannot be given a value where it is declared: assign it in an `init`: {this.nameToken.toError()}");
		if (this.isDef() && this.assignment != null && !this.assignment.node.isCompileTimeValue())
			throw new Compiler.Error($"A `def` initializer must be a compile-time value: {this.nameToken.toError()}" + Compiler.guide("def"));

		base.resolveStructure(ownModule, ownScope, context);

		if (this.isDef() && this.typeNode == null && this.assignment != null)
		{
			var initializer = TakeAction.unwrapParentheses(this.assignment.node);
			this.typeName = initializer is Literal literal ? literal.getInferredTypeName() : initializer.getTypeName();
			this.typeDefine = this.typeName?.getTypeDefine();
		}

		this.validateResolvedType(this.typeName, this.typeDefine);
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		base.resolveStatements(ownModule, ownScope, context, caller);

		if (this.typeName == null || this.typeDefine == null)
		{
			throw new Compiler.Error($"Failed to resolve type of `{this.keyToken.toText()}` define: {this.nameToken.toError()}");
		}

		this.validateResolvedType(this.typeName, this.typeDefine);

		var isNilAssignment = this.assignment != null &&
			this.assignment.node is Literal assignLit &&
			assignLit.token.kind == Token.Kind.NoneLiteral;

		// `ref x = a + b`: a hidden `var` in the same scope owns the new text, and `x` refers to it.
		if (this.isIndirectRef() && this.assignment != null && this.isLocal() && this.meToken == null &&
			BinaryOperator.isPlainText(this.typeName) && BinaryOperator.isFreshText(this.assignment.node))
		{
			this.needsHiddenOwner = true;
			return;
		}

		if (this.isIndirectRef() && this.assignment != null && !(isNilAssignment && this.typeName.hasQuestionMark()) && !this.assignment.node.hasMemoryAddress())
		{
			throw new Compiler.Error($"`ref` binding to a value type requires an addressable target: {this.nameToken.toError()}" + Compiler.guide("ref"));
		}

		if (this.assignment != null && this.isLocal() && !this.nameToken.isGenerated() && this.isIndirectRef())
		{
			BinaryOperator.recordBorrowSource(this, this.assignment.node);
			if (AccessAnalysis.refersToLiteral(this.assignment.node)) this.refersToLiteral = true;
		}

		if (this.assignment != null && this.isLocal() && !this.nameToken.isGenerated() && !this.typeName.isConst())
		{
			// A binding that refers to a place its module may not write.
			var user = AccessAnalysis.userModule(ownModule, ownScope);
			if (this.typeName.hasPointerMarks())
			{
				if (AccessAnalysis.takesAddress(this.typeName, this.assignment.node))
					AccessAnalysis.validateWrite(this.assignment.node, user, this.nameToken, "a writable pointer (declare it `const`)");
			}
			else if (this.isIndirectRef())
			{
				this.readOnlySource = AccessAnalysis.findBlocked(this.assignment.node, user);
				this.borrowedCall = AccessAnalysis.findBorrowedCall(this.assignment.node);
			}
		}

		if (this.assignment != null)
		{
			CopyAction.validateOwningTarget(this.assignment.node, this.getEffectiveKeyKind(this.typeDefine));
			if (Call.isOwningKind(this.getEffectiveKeyKind(this.typeDefine)) && !this.typeName.isWeak())
				Call.markOwnerConsumed(this.assignment.node);
			if (this.isLocal())
				this.assignment.node = TakeAction.moveFromOwningField(this.assignment.node, this, ownModule, this.ownDefine, ownScope as CodeScope, this.nameToken);
		}
	}

	internal bool needsHiddenOwner;
	private static int hiddenOwnerCount;

	// Splits `ref x = <new text>` into `var hidden = <new text>` and `ref x = hidden`. Returns the hidden `var`,
	// which goes in front of this declaration.
	internal VarDefine makeHiddenOwner(Module? ownModule, CodeScope scope)
	{
		this.needsHiddenOwner = false;
		var text = "ez_owner_" + (++hiddenOwnerCount);
		var nameToken = new Token(new Source(text)) { kind = Token.Kind.LowerCaseWord, index = 0, last = text.Length, line = this.nameToken.line };
		var textDefine = Compiler.ezType_Text!.getTypeDefine()!;
		var hidden = new VarDefine(ownModule, this.ownDefine, scope, Token.VarKeyword, null, nameToken, null, null, null);
		hidden.typeName = textDefine.getTypeName();
		hidden.typeDefine = textDefine;

		// The value is already resolved, so it is moved over as it is.
		hidden.assignment = this.assignment;
		Call.markOwnerConsumed(hidden.assignment!.node);
		var name = new Name(nameToken) { define = hidden, isPrebound = true };
		this.assignment = new Assignment(hidden.assignment.equalToken, name);
		BinaryOperator.recordBorrowSource(this, name);
		return hidden;
	}

	// `@hidden`, `@private` and `@public` set who may read and write a field or a module-level `var`.
	private void validateAccessAttributes()
	{
		if (this.attributes == null) return;
		int count = 0;
		foreach (var attribute in this.attributes)
		{
			if (attribute is HiddenAttribute or PrivateAttribute or PublicAttribute) ++count;
		}
		if (count == 0) return;
		if (count > 1)
			throw new Compiler.Error($"A declaration takes at most one of `@hidden`, `@private` and `@public`: {this.nameToken.toError()}" + Compiler.guide("hidden"));
		if (this.isDef() || this.isLocal())
			throw new Compiler.Error($"`@hidden`, `@private` and `@public` apply to a field or a module-level `var`: {this.nameToken.toError()}" + Compiler.guide("hidden"));
	}

	private void validatePlacement()
	{
		this.validateAccessAttributes();
		ThreadAnalysis.validateShared(this);
		if (this.flexibleArrayToken is { } arrayToken && (
			this.keyToken.kind != Token.Kind.VarKeyword ||
			this.meToken == null ||
			this.assignment != null ||
			this.typeNode == null ||
			this.ownDefine is not TypeDefine owner ||
				owner.getFlexibleVarDefine() != this
			)
		) throw new Compiler.Error($"A flexible array must be the final, uninitialized `var` field of a `memory` type: {arrayToken.toError()}" + Compiler.guide("memory"));

		if (this.isDef())
		{
			if (this.meToken != null)
			{
				throw new Compiler.Error($"Unexpected `me` on `def` constant: {this.nameToken.toError()}" + Compiler.guide("def"));
			}

			if (this.assignment == null && !this.hasAttribute<CAttribute>())
			{
				throw new Compiler.Error($"Expected assignment or `extern` attribute for `def` define: {this.nameToken.toError()}" + Compiler.guide("def"));
			}
		}
		else if (this.isRef() || this.isOut())
		{
			var isStackLocal = this.isLocal() && this.meToken == null;
			var isTupleField = this.isMember() && this.ownDefine is TypeDefine ownerType && ownerType.keyToken.kind == Token.Kind.TupleKeyword;

			// A weak (`!`) reference is a `ref` that can be stored anywhere.
			var isWeakRef = false;
			if (this.isRef() && this.typeNode != null)
			{
				var declaredType = this.typeNode.findTail<TypeName>();
				isWeakRef = declaredType != null && declaredType.isWeak();
			}

			if (!isStackLocal && !isTupleField && !isWeakRef)
			{
				throw new Compiler.Error($"`{this.keyToken.toText()}` binding is only valid on the stack (or `tuple` fields), unless it is a weak `ref T!`: {this.nameToken.toError()}");
			}
		}
	}

	internal override void validateResolvedType(TypeName? resolvedTypeName, TypeDefine? resolvedTypeDefine)
	{
		if (this.isCompilerGenerated || resolvedTypeName == null || resolvedTypeDefine == null) return;

		var actualTypeDef = resolvedTypeDefine.getTypeDefine() ?? resolvedTypeDefine;
		if (actualTypeDef is GenericDefine) return;
		ThreadAnalysis.validateSharedType(this, resolvedTypeName);

		if (this.isDef())
		{
			if (resolvedTypeName.isWeak())
			{
				throw new Compiler.Error($"`def` constant cannot use weak `!` binding: {this.nameToken.toError()}" + Compiler.guide("def"));
			}
			if (resolvedTypeName.hasQuestionMark())
			{
				throw new Compiler.Error($"`def` constant cannot use optional `?` binding: {this.nameToken.toError()}" + Compiler.guide("def"));
			}
			return;
		}

		this.validateWeakBinding(this.nameToken);
		this.validateQuestionMark(resolvedTypeName, actualTypeDef, "binding", this.nameToken);
		this.validateOwnedObjectModifier(Token.Kind.OutKeyword, "out", "binding", resolvedTypeName, actualTypeDef, this.nameToken);

		// Raw C pointer (`T*`) bindings bypass managed entity/aspect ownership restrictions.
		if (resolvedTypeName.hasPointerMarks()) return;

		if (this.isMember() && this.ownDefine is TypeDefine memberOwnerType)
		{
			var actualOwnerType = memberOwnerType.getTypeDefine() ?? memberOwnerType;
			switch (actualOwnerType.keyToken.kind)
			{
				case Token.Kind.StructKeyword:
					if (actualTypeDef.keyToken.kind != Token.Kind.EnumKeyword &&
						actualTypeDef.keyToken.kind != Token.Kind.UnionKeyword &&
						actualTypeDef.keyToken.kind != Token.Kind.StructKeyword)
					{
						throw new Compiler.Error($"`struct` types can only contain `enum`, `union`, or `struct` member fields: {this.nameToken.toError()}" + Compiler.guide("struct"));
					}
					break;

				// A union holds what a struct holds: plain values. Nothing in one is ever destroyed, so it cannot own.
				case Token.Kind.UnionKeyword:
					if (actualTypeDef.keyToken.kind != Token.Kind.EnumKeyword &&
						actualTypeDef.keyToken.kind != Token.Kind.UnionKeyword &&
						actualTypeDef.keyToken.kind != Token.Kind.StructKeyword)
					{
						throw new Compiler.Error($"`union` types can only contain `enum`, `union`, or `struct` member fields: {this.nameToken.toError()}" + Compiler.guide("union"));
					}
					break;

				case Token.Kind.TraitKeyword:
					throw new Compiler.Error($"`trait` types cannot declare member fields: {this.nameToken.toError()}" + Compiler.guide("trait"));
			}
		}

		if (actualTypeDef.keyToken.kind == Token.Kind.TupleKeyword)
		{
			if (this.isMember())
			{
				throw new Compiler.Error($"`tuple` types cannot be used as member fields: {this.nameToken.toError()}" + Compiler.guide("tuple"));
			}
			if (!this.isLocal())
			{
				throw new Compiler.Error($"`tuple` types can only be bound on the stack: {this.nameToken.toError()}" + Compiler.guide("tuple"));
			}
		}
		else if (actualTypeDef.keyToken.kind == Token.Kind.PieceKeyword)
		{
			if (this.isLocal())
			{
				if (!this.isRef() && actualTypeDef.isPinnedPiece())
				{
					throw new Compiler.Error($"{actualTypeDef.describePinned()} can only be borrowed (`ref {this.nameToken.toText()} = ...`), not held by a local: {this.nameToken.toError()}");
				}
			}
			else if (this.isMember())
			{
				if (actualTypeDef.hasAspectMembers() &&
					this.ownDefine is TypeDefine ownerType &&
					ownerType.keyToken.kind != Token.Kind.EntityKeyword &&
					ownerType.keyToken.kind != Token.Kind.ObjectKeyword &&
					ownerType.keyToken.kind != Token.Kind.PieceKeyword)
				{
					throw new Compiler.Error($"`piece` types containing `aspect` fields can only be used within `entity`, `object` and `piece` types: {this.nameToken.toError()}" + Compiler.guide("piece"));
				}
			}
			else if (actualTypeDef.hasAspectMembers())
			{
				throw new Compiler.Error($"`piece` types containing `aspect` fields cannot be bound as global variables: {this.nameToken.toError()}" + Compiler.guide("piece"));
			}
		}
		else if (actualTypeDef.keyToken.kind == Token.Kind.EntityKeyword)
		{
			// A `var` of a generic type can still hold a weak entity type argument.
			var isValidEntityBinding = this.isRef() || (this.isVar() && resolvedTypeName.isWeak());
			if (!isValidEntityBinding)
			{
				throw new Compiler.Error($"`entity` types cannot be strongly owned; use `ref` on the stack or a weak `ref T!` binding: {this.nameToken.toError()}" + Compiler.guide("entity"));
			}
		}
		else if (actualTypeDef.keyToken.kind == Token.Kind.AspectKeyword)
		{
			if (this.isLocal())
			{
				if (!this.isRef())
				{
					throw new Compiler.Error($"`aspect` types on the stack can only be borrowed via `ref`: {this.nameToken.toError()}" + Compiler.guide("aspect"));
				}
			}
			else if (this.isMember())
			{
				var isEntityOrPieceOwner = this.isVar() &&
					this.ownDefine is TypeDefine ownerType &&
					(ownerType.keyToken.kind == Token.Kind.EntityKeyword || ownerType.keyToken.kind == Token.Kind.ObjectKeyword || ownerType.keyToken.kind == Token.Kind.PieceKeyword);
				var isTupleRef = this.isRef() && this.ownDefine is TypeDefine tupleType && tupleType.keyToken.kind == Token.Kind.TupleKeyword;
				if (!isEntityOrPieceOwner && !isTupleRef)
				{
					throw new Compiler.Error($"An `aspect` field belongs to an `entity`, an `object` or a `piece`: {this.nameToken.toError()}" + Compiler.guide("aspect"));
				}
			}
			else
			{
				throw new Compiler.Error($"`aspect` types cannot be bound as global variables: {this.nameToken.toError()}" + Compiler.guide("aspect"));
			}
		}
	}
}

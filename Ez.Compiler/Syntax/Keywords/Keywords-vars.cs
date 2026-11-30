using System.Linq;

namespace Ez;

public abstract class DataDefine : NamedDefine
{
	protected Node? typeNode;
	protected TypeName? typeName;
	protected TypeDefine? typeDefine;
	public Assignment? assignment;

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

	public bool isDef() { return this.keyToken.kind == Token.Kind.DefKeyword; }
	public bool isVar() { return this.keyToken.kind == Token.Kind.VarKeyword; }
	public bool isRef() { return this.keyToken.kind == Token.Kind.RefKeyword; }
	public bool isIn() { return this.keyToken.kind == Token.Kind.InKeyword; }
	public bool isOut() { return this.keyToken.kind == Token.Kind.OutKeyword; }

	public Token.Kind getEffectiveKeyKind(TypeDefine? resolvedTypeDef = null)
	{
		if (this.hasKeyToken()) return this.keyToken.kind;

		var checkTypeDef = (resolvedTypeDef ?? this.typeDefine)?.getTypeDefine() ?? (resolvedTypeDef ?? this.typeDefine);
		if (checkTypeDef != null && checkTypeDef.isPointerWhenPassed())
		{
			return Token.Kind.RefKeyword;
		}

		return Token.Kind.VarKeyword;
	}

	public override TypeName? getTypeName() { return this.typeName; }
	public override TypeDefine? getTypeDefine() { return this.typeDefine; }

	public bool isWeak() { return this.typeName!.isWeak(); }
	public bool isPointer() { return this.typeName!.hasPointerMarks(); }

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
		// are passed as non-owning borrows (`ref`) per SPEC.md.
		if (this is ParamDefine && !this.hasKeyToken() && checkTypeDef != null && checkTypeDef.isPointerWhenPassed())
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

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		base.resolveStructure(ownModule, ownScope, context);

		if (this.typeNode != null)
		{
			this.typeNode.resolveStructure(ownModule, ownScope, null);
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
			this.typeNode.resolveStatements(ownModule, ownScope, null, caller);
		}

		if (this.assignment != null)
		{
			this.assignment.resolveStatements(ownModule, ownScope);

			// Lookup type name and define from assignment if it's not explicitly provided.
			if (this.typeName == null)
			{
				this.typeName = this.assignment.node.getTypeName();
				if (this.typeName == null) throw new Compiler.Error("Failed to get TypeName of DataDefine assignment.");
			}

			if (this.typeDefine == null)
			{
				this.typeDefine = this.assignment.node.getTypeDefine();
				if (this.typeDefine == null) throw new Compiler.Error("Failed to get TypeDefine of DataDefine assignment.");
			}
		}
	}

	internal virtual void validateResolvedType(TypeName? resolvedTypeName, TypeDefine? resolvedTypeDef)
	{ }

	protected void validateRefUnownedMark(TypeName resolvedTypeName, string kindLabel, Token errorToken)
	{
		if (this.isRef() && resolvedTypeName.isWeak())
		{
			throw new Compiler.Error($"`ref` {kindLabel} cannot be combined with weak `!` mark: {errorToken.toError()}");
		}
	}

	protected void validateQuestionMark(TypeName resolvedTypeName, TypeDefine actualTypeDef, string kindLabel, Token errorToken)
	{
		if (!resolvedTypeName.hasQuestionMark()) return;

		if (actualTypeDef.isStoreInline() &&
			(!this.isRef() || (this is not ParamDefine && (this is not VarDefine local || local.isMember()))))
		{
			throw new Compiler.Error($"Optional inline types require a `ref` local or parameter: {resolvedTypeName.token.toError()}");
		}
	}

	protected void validateOwnedObjectModifier(Token.Kind modifierKind, string modifierText, string kindLabel, TypeName resolvedTypeName, TypeDefine actualTypeDef, Token errorToken)
	{
		if (this.keyToken.kind == modifierKind &&
			(resolvedTypeName.isWeak() || resolvedTypeName.hasPointerMarks() || !actualTypeDef.isOwningModifierAllowed()))
		{
			throw new Compiler.Error($"`{modifierText}` {kindLabel} can only be used with owned `object` or `tuple` types: {errorToken.toError()}");
		}
	}

	public bool isAspect()
	{
		if (this.typeDefine == null) throw new Compiler.Error("DataDefine must have typeDefine to check if Aspect.");
		return this.typeDefine.isAspect();
	}

	public bool isOptional()
	{
		if (this.typeName == null) throw new Compiler.Error("DataDefine must have TypeName to check if Optional.");
		return this.typeName.isOptional();
	}

	public string getAspectsName()
	{
		return this.nameToken.toText() + "Aspects";
	}
}

// ---

public class VarDefine : DataDefine
{
	public Token? flexibleArrayToken;

	public override int getPointerDepth(DefineContext context, int depth)
	{
		return base.getPointerDepth(context, depth + (this.flexibleArrayToken != null ? 1 : 0));
	}
	internal bool hasScopeExitCleanup;
	internal bool isCompilerGenerated;
	internal bool isIteratorBinding;
	internal void setIteratorBindingType(TypeName type)
	{
		this.typeName = type;
		this.typeDefine = type.getTypeDefine();
		this.isIteratorBinding = true;
	}
	private bool isResolvingDefAssignment;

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

	private void ensureDefTypeResolved()
	{
		if (!this.isDef() || this.typeName != null || this.assignment == null || this.isResolvingDefAssignment) return;

		this.isResolvingDefAssignment = true;
		try
		{
			this.assignment.resolveStatements(this.ownModule, this.ownScope);
			this.typeName = this.assignment.node.getTypeName();
			this.typeDefine = this.assignment.node.getTypeDefine();
		}
		finally
		{
			this.isResolvingDefAssignment = false;
		}
	}

	public override TypeName? getTypeName()
	{
		this.ensureDefTypeResolved();
		return base.getTypeName();
	}

	public override TypeDefine? getTypeDefine()
	{
		this.ensureDefTypeResolved();
		return base.getTypeDefine();
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		this.validatePlacement();

		base.resolveStructure(ownModule, ownScope, context);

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

		if (this.isIndirectRef() && this.assignment != null && !(isNilAssignment && this.typeName.hasQuestionMark()) && !this.assignment.node.hasMemoryAddress())
		{
			throw new Compiler.Error($"`ref` binding to a value type requires an addressable target: {this.nameToken.toError()}");
		}

		if (this.assignment != null)
		{
			CopyAction.validateOwningTarget(this.assignment.node, this.getEffectiveKeyKind(this.typeDefine));
		}
	}

	private void validatePlacement()
	{
		if (this.flexibleArrayToken is { } arrayToken && (
			this.keyToken.kind != Token.Kind.VarKeyword ||
			this.meToken == null ||
			this.assignment != null ||
			this.typeNode == null ||
			this.ownDefine is not TypeDefine owner ||
				owner.getFlexibleVarDefine() != this
			)
		) throw new Compiler.Error($"A flexible array must be the final, uninitialized `var` field of a `memory` type: {arrayToken.toError()}");

		if (this.isDef())
		{
			if (this.meToken != null)
			{
				throw new Compiler.Error($"Unexpected `me` on `def` constant: {this.nameToken.toError()}");
			}

			if (this.assignment == null && !this.hasAttribute<ExternAttribute>())
			{
				throw new Compiler.Error($"Expected assignment or `extern` attribute for `def` define: {this.nameToken.toError()}");
			}
		}
		else if (this.isRef() || this.isOut())
		{
			var isStackLocal = this.isLocal() && this.meToken == null;
			var isTupleField = this.isMember() && this.ownDefine is TypeDefine ownerType && ownerType.keyToken.kind == Token.Kind.TupleKeyword;

			if (!isStackLocal && !isTupleField)
			{
				throw new Compiler.Error($"`{this.keyToken.toText()}` binding is only valid on the stack (or `tuple` fields): {this.nameToken.toError()}");
			}
		}
	}

	internal override void validateResolvedType(TypeName? resolvedTypeName, TypeDefine? resolvedTypeDefine)
	{
		if (this.isCompilerGenerated || resolvedTypeName == null || resolvedTypeDefine == null) return;

		var actualTypeDef = resolvedTypeDefine.getTypeDefine() ?? resolvedTypeDefine;
		if (actualTypeDef is GenericDefine) return;

		if (this.isDef())
		{
			if (resolvedTypeName.isWeak())
			{
				throw new Compiler.Error($"`def` constant cannot use weak `!` binding: {this.nameToken.toError()}");
			}
			if (resolvedTypeName.hasQuestionMark())
			{
				throw new Compiler.Error($"`def` constant cannot use optional `?` binding: {this.nameToken.toError()}");
			}
			return;
		}

		this.validateRefUnownedMark(resolvedTypeName, "binding", this.nameToken);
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
						throw new Compiler.Error($"`struct` types can only contain `enum`, `union`, or `struct` member fields: {this.nameToken.toError()}");
					}
					break;

				case Token.Kind.UnionKeyword:
					if (actualTypeDef.keyToken.kind != Token.Kind.EnumKeyword &&
						actualTypeDef.keyToken.kind != Token.Kind.UnionKeyword &&
						actualTypeDef.keyToken.kind != Token.Kind.StructKeyword &&
						!actualTypeDef.isOwningHeapType() &&
						actualTypeDef.keyToken.kind != Token.Kind.TraitKeyword)
					{
						throw new Compiler.Error($"`union` types can only contain `enum`, `union`, `struct`, `object`, or `trait` member fields: {this.nameToken.toError()}");
					}
					break;

				case Token.Kind.TraitKeyword:
					throw new Compiler.Error($"`trait` types cannot declare member fields: {this.nameToken.toError()}");
			}
		}

		if (actualTypeDef.keyToken.kind == Token.Kind.TupleKeyword)
		{
			if (this.isMember())
			{
				throw new Compiler.Error($"`tuple` types cannot be used as member fields: {this.nameToken.toError()}");
			}
			if (!this.isLocal())
			{
				throw new Compiler.Error($"`tuple` types can only be bound on the stack: {this.nameToken.toError()}");
			}
		}
		else if (actualTypeDef.keyToken.kind == Token.Kind.PieceKeyword)
		{
			if (this.isLocal())
			{
				if (!this.isRef() && actualTypeDef.hasAspectMembers())
				{
					throw new Compiler.Error($"`piece` types containing `aspect` fields can only be borrowed on the stack: {this.nameToken.toError()}");
				}
			}
			else if (this.isMember())
			{
				if (actualTypeDef.hasAspectMembers() &&
					this.ownDefine is TypeDefine ownerType &&
					ownerType.keyToken.kind != Token.Kind.EntityKeyword &&
					ownerType.keyToken.kind != Token.Kind.PieceKeyword)
				{
					throw new Compiler.Error($"`piece` types containing `aspect` fields can only be used within `entity` types: {this.nameToken.toError()}");
				}
			}
			else
			{
				throw new Compiler.Error($"`piece` types cannot be bound as global variables: {this.nameToken.toError()}");
			}
		}
		else if (actualTypeDef.keyToken.kind == Token.Kind.EntityKeyword)
		{
			var isValidEntityBinding = this.isRef() || (this.isVar() && resolvedTypeName.isWeak());
			if (!isValidEntityBinding)
			{
				throw new Compiler.Error($"`entity` types cannot be strongly owned; use `ref` on the stack or weak `!` binding: {this.nameToken.toError()}");
			}
		}
		else if (actualTypeDef.keyToken.kind == Token.Kind.AspectKeyword)
		{
			if (this.isLocal())
			{
				if (!this.isRef())
				{
					throw new Compiler.Error($"`aspect` types on the stack can only be borrowed via `ref`: {this.nameToken.toError()}");
				}
			}
			else if (this.isMember())
			{
				var isEntityOrPieceOwner = this.isVar() &&
					this.ownDefine is TypeDefine ownerType &&
					(ownerType.keyToken.kind == Token.Kind.EntityKeyword || ownerType.keyToken.kind == Token.Kind.PieceKeyword);
				var isTupleRef = this.isRef() && this.ownDefine is TypeDefine tupleType && tupleType.keyToken.kind == Token.Kind.TupleKeyword;
				if (!isEntityOrPieceOwner && !isTupleRef)
				{
					throw new Compiler.Error($"`aspect` member fields can only be owned by `entity` types: {this.nameToken.toError()}");
				}
			}
			else
			{
				throw new Compiler.Error($"`aspect` types cannot be bound as global variables: {this.nameToken.toError()}");
			}
		}
	}
}

public class ParamDefine : DataDefine
{
	public ParamDefine(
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
		typeNode,
		attributes,
		assignment
	) { }

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		base.resolveStructure(ownModule, ownScope, context);
		this.validateResolvedType(this.typeName, this.typeDefine);
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		base.resolveStatements(ownModule, ownScope, context, caller);
		this.validateResolvedType(this.typeName, this.typeDefine);

		if (this.assignment != null)
		{
			CopyAction.validateOwningTarget(this.assignment.node, this.getEffectiveKeyKind(this.typeDefine));
		}
	}

	internal override void validateResolvedType(TypeName? resolvedTypeName, TypeDefine? resolvedTypeDef)
	{
		if (resolvedTypeName == null || resolvedTypeDef == null) return;

		var actualTypeDef = resolvedTypeDef.getTypeDefine() ?? resolvedTypeDef;
		if (actualTypeDef is GenericDefine) return;

		this.validateRefUnownedMark(resolvedTypeName, "parameter", this.nameToken);
		this.validateQuestionMark(resolvedTypeName, actualTypeDef, "parameter", this.nameToken);
		this.validateOwnedObjectModifier(Token.Kind.InKeyword, "in", "parameter", resolvedTypeName, actualTypeDef, this.nameToken);
	}
}

public class ReturnDefine : DataDefine
{
	public ReturnDefine(
		Module? ownModule,
		KeyDefine? ownDefine,
		Scope? ownScope,
		Token? keyToken,
		Token nameToken,
		Node typeNode
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		keyToken,
		null,
		nameToken,
		typeNode,
		null,
		null
	) { }

	public override bool hasMemoryAddress()
	{
		return this.isIndirectRef();
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		base.resolveStructure(ownModule, ownScope, context);
		this.validateResolvedType(this.typeName, this.typeDefine);
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		base.resolveStatements(ownModule, ownScope, context, caller);
		this.validateResolvedType(this.typeName, this.typeDefine);
	}

	internal override void validateResolvedType(TypeName? resolvedTypeName, TypeDefine? resolvedTypeDef)
	{
		if (resolvedTypeName == null || resolvedTypeDef == null) return;

		var actualTypeDef = resolvedTypeDef.getTypeDefine() ?? resolvedTypeDef;
		if (actualTypeDef is GenericDefine) return;

		var errToken = (this.ownDefine != null && this.ownDefine.nameToken.kind != Token.Kind.None)
			? this.ownDefine.nameToken
			: this.nameToken;

		this.validateRefUnownedMark(resolvedTypeName, "return", errToken);
		this.validateQuestionMark(resolvedTypeName, actualTypeDef, "return", errToken);
		this.validateOwnedObjectModifier(Token.Kind.OutKeyword, "out", "return", resolvedTypeName, actualTypeDef, errToken);
	}
}

// ---

public class EnumValueDefine : DataDefine
{
	public EnumValueDefine(
		Module? ownModule,
		KeyDefine? ownDefine,
		Scope? ownScope,
		Token nameToken,
		Attribute[]? attributes
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		null,
		null,
		nameToken,
		null,
		attributes,
		null
	) { }

	public override bool hasMemoryAddress() { return false; }

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		this.typeDefine = this.ownDefine as TypeDefine;
		if (this.typeDefine == null) throw new Compiler.Error($"Failed to resolve EnumValueDefine: Onwer is not a TypeDefine - {this.nameToken.toError()}");

		this.typeName = this.typeDefine.getTypeName();
		if (this.typeName == null) throw new Compiler.Error($"Failed to resolve EnumValueDefine: TypeName is null - {this.nameToken.toError()}");
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{ }
}

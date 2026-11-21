namespace Ez;

public abstract class DataDefine : NamedDefine
{
	public Assignment? assignment;

	public DataDefine(
		Module? ownModule,
		KeyDefine? ownDefine,
		Scope? ownScope,
		Token? meToken,
		Token nameToken,
		Node? typeNode,
		Attribute[]? attributes,
		Assignment? assignment
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		meToken,
		nameToken,
		typeNode,
		attributes)
	{
		this.assignment = assignment;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		base.resolveStructure(ownModule, ownScope, context);

		if (this.assignment != null)
		{
			this.assignment.resolveStructure(ownModule, ownScope);
		}
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		base.resolveStatements(ownModule, ownScope, context, caller);

		if (this.assignment != null)
		{
			this.assignment.resolveStatements(ownModule, ownScope);

			// Lookup type name and define from assignment if it's not explictly provided.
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

	public override bool hasMemoryAddress() { return true; }

	public virtual bool isIndirectRef() { return false; }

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
	public Token keyToken;
	internal bool isCompilerGenerated;
	private bool isResolvingDefAssignment;

	public bool isDef() { return this.keyToken.kind == Token.Kind.DefKeyword; }
	public bool isVar() { return this.keyToken.kind == Token.Kind.VarKeyword; }
	public bool isRef() { return this.keyToken.kind == Token.Kind.RefKeyword; }
	public bool isOut() { return this.keyToken.kind == Token.Kind.OutKeyword; }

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
		meToken,
		nameToken,
		typeNode,
		attributes,
		assignment
	)
	{
		this.keyToken = keyToken;
	}

	public override bool hasMemoryAddress()
	{
		return !this.isDef();
	}

	public override bool isIndirectRef()
	{
		if (!this.isRef() || this.typeName == null) return false;
		if (this.typeName.isPointerWhenPassed() || this.typeName.hasPointerMarks()) return false;
		return true;
	}

	public override int getPointerDepth(DefineContext context, int depth)
	{
		return base.getPointerDepth(context, depth) + (this.isIndirectRef() ? 1 : 0);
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

		if (this.typeName != null && this.typeDefine != null)
		{
			validateBindingType(this, this.typeName, this.typeDefine);
		}
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		base.resolveStatements(ownModule, ownScope, context, caller);

		if (this.typeName == null || this.typeDefine == null)
		{
			throw new Compiler.Error($"Failed to resolve type of `{this.keyToken.toText()}` define: {this.nameToken.toError()}");
		}

		validateBindingType(this, this.typeName, this.typeDefine);

		if (this.isIndirectRef() && this.assignment != null && !this.assignment.node.hasMemoryAddress())
		{
			throw new Compiler.Error($"`ref` binding to a value type requires an addressable target: {this.nameToken.toError()}");
		}
	}

	private void validatePlacement()
	{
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

	internal static void validateBindingType(VarDefine varDef, TypeName resolvedTypeName, TypeDefine resolvedTypeDefine)
	{
		if (varDef.isCompilerGenerated) return;

		var actualTypeDef = resolvedTypeDefine.getTypeDefine() ?? resolvedTypeDefine;
		if (actualTypeDef is GenericDefine) return;

		if (varDef.isDef())
		{
			if (resolvedTypeName.isUnowned())
			{
				throw new Compiler.Error($"`def` constant cannot use weak `!` binding: {varDef.nameToken.toError()}");
			}
			return;
		}

		if (varDef.isRef() && resolvedTypeName.isUnowned())
		{
			throw new Compiler.Error($"`ref` binding cannot be combined with weak `!` mark: {varDef.nameToken.toError()}");
		}

		if (varDef.isOut())
		{
			if (actualTypeDef.keyToken.kind != Token.Kind.ObjectKeyword ||
				resolvedTypeName.isUnowned() ||
				resolvedTypeName.hasPointerMarks())
			{
				throw new Compiler.Error($"`out` binding can only be used with owned `object` types: {varDef.nameToken.toError()}");
			}
		}

		// Raw C pointer (`T*`) bindings bypass managed entity/aspect ownership restrictions.
		if (resolvedTypeName.hasPointerMarks()) return;

		if (actualTypeDef.keyToken.kind == Token.Kind.EntityKeyword)
		{
			var isValidEntityBinding = varDef.isRef() || (varDef.isVar() && resolvedTypeName.isUnowned());
			if (!isValidEntityBinding)
			{
				throw new Compiler.Error($"`entity` types cannot be strongly owned; use `ref` on the stack or weak `!` binding: {varDef.nameToken.toError()}");
			}
		}
		else if (actualTypeDef.keyToken.kind == Token.Kind.AspectKeyword)
		{
			if (varDef.isLocal())
			{
				if (!varDef.isRef())
				{
					throw new Compiler.Error($"`aspect` types on the stack can only be borrowed via `ref`: {varDef.nameToken.toError()}");
				}
			}
			else if (varDef.isMember())
			{
				var isEntityOwner = varDef.isVar() && varDef.ownDefine is TypeDefine ownerType && ownerType.keyToken.kind == Token.Kind.EntityKeyword;
				var isTupleRef = varDef.isRef() && varDef.ownDefine is TypeDefine tupleType && tupleType.keyToken.kind == Token.Kind.TupleKeyword;
				if (!isEntityOwner && !isTupleRef)
				{
					throw new Compiler.Error($"`aspect` member fields can only be owned by `entity` types: {varDef.nameToken.toError()}");
				}
			}
			else
			{
				throw new Compiler.Error($"`aspect` types cannot be bound as global variables: {varDef.nameToken.toError()}");
			}
		}
	}
}

public class Parameter : DataDefine
{
	public Token? keyToken;

	public bool isRef() { return this.keyToken?.kind == Token.Kind.RefKeyword; }
	public bool isIn() { return this.keyToken?.kind == Token.Kind.InKeyword; }

	public Parameter(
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
		meToken,
		nameToken,
		typeNode,
		attributes,
		assignment
	)
	{
		this.keyToken = keyToken;
	}

	public override bool isIndirectRef()
	{
		if (!this.isRef() || this.typeName == null) return false;
		if (this.typeName.isPointerWhenPassed() || this.typeName.hasPointerMarks()) return false;
		return true;
	}

	public static bool isIndirectRefType(bool isRefModifier, TypeName? resolvedTypeName)
	{
		if (!isRefModifier || resolvedTypeName == null) return false;
		if (resolvedTypeName.isPointerWhenPassed() || resolvedTypeName.hasPointerMarks()) return false;
		return true;
	}

	public override int getPointerDepth(DefineContext context, int depth)
	{
		return base.getPointerDepth(context, depth) + (this.isIndirectRef() ? 1 : 0);
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		base.resolveStructure(ownModule, ownScope, context);
		validateParameterType(this, this.typeName, this.typeDefine);
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		base.resolveStatements(ownModule, ownScope, context, caller);
		validateParameterType(this, this.typeName, this.typeDefine);
	}

	internal static void validateParameterType(Parameter param, TypeName? resolvedTypeName, TypeDefine? resolvedTypeDef)
	{
		if (resolvedTypeName == null || resolvedTypeDef == null || resolvedTypeDef is GenericDefine) return;

		var actualTypeDef = resolvedTypeDef.getTypeDefine() ?? resolvedTypeDef;

		if (param.isRef() && resolvedTypeName.isUnowned())
		{
			throw new Compiler.Error($"`ref` parameter cannot be combined with weak `!` mark: {param.nameToken.toError()}");
		}

		if (param.isIn() &&
			(resolvedTypeName.isUnowned() || resolvedTypeName.hasPointerMarks() || actualTypeDef.keyToken.kind != Token.Kind.ObjectKeyword))
		{
			throw new Compiler.Error($"`in` parameter can only be used with owned `object` types: {param.nameToken.toError()}");
		}
	}
}

// ---

public class EnumValueDefine : VarDefine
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
		new Token(),
		null,
		nameToken,
		null,
		attributes,
		null
	)
	{
		this.isCompilerGenerated = true;
	}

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
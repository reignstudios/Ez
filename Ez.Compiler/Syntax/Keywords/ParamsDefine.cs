namespace Ez;

public class ParamDefine : DataDefine
{
	internal GenericDefine? typeParameter;
	internal bool isUp; // In an `all` loop: `up parent Place`, bound to the nearest node above.
	internal bool isOwnNode; // `craft Craft` in an `all` loop: the node of the row itself, as a trait it implements.
	internal bool isOptionalUp; // `up parent Place?`: nil where no node above has the aspect.
	internal Node? constraintNode; // For a type parameter: the constraint written after its name.
	internal bool isInferred; // A type parameter declared by the parameter after it, `shape <T Shape>`: a call leaves it out.
	internal void takeOptionalUp()
	{
		if (this.typeNode is not TypeName upType || upType.markToken == null) return;
		if (upType.markToken.Value.kind != Token.Kind.QuestionMark || upType.pointerTokens != null || upType.qualifierTokens != null) return;
		upType.markToken = null;
		this.isOptionalUp = true;
	}
	internal bool isTypeParameter => this.nameToken.kind == Token.Kind.UpperCaseWord && this.typeNode == null && !this.hasKeyToken();
	internal bool isSpecializationParameter => this.isTypeParameter || this.keyToken.kind == Token.Kind.DefKeyword;
	public override TypeName? getTypeName() => this.typeParameter?.name ?? base.getTypeName();
	public override TypeDefine? getTypeDefine() => this.typeParameter ?? base.getTypeDefine();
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
	)
	{ }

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
			if (this.isIn()) Call.markOwnerConsumed(this.assignment.node);
		}
	}

	internal override void validateResolvedType(TypeName? resolvedTypeName, TypeDefine? resolvedTypeDef)
	{
		if (resolvedTypeName == null || resolvedTypeDef == null) return;

		var actualTypeDef = resolvedTypeDef.getTypeDefine() ?? resolvedTypeDef;
		if (actualTypeDef is GenericDefine) return;

		this.validateQuestionMark(resolvedTypeName, actualTypeDef, "parameter", this.nameToken);
		this.validateOwnedObjectModifier(Token.Kind.InKeyword, "in", "parameter", resolvedTypeName, actualTypeDef, this.nameToken);
	}
}

// The trailing `...` of an `@extern` C function: it has no name or type and accepts any remaining arguments.
public class VarArgsParamDefine : ParamDefine
{
	public VarArgsParamDefine(Module? ownModule, KeyDefine? ownDefine, Scope? ownScope, Token operToken)
		: base(ownModule, ownDefine, ownScope, null, null, operToken, null, null, null)
	{ }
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
	)
	{ }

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

		this.validateQuestionMark(resolvedTypeName, actualTypeDef, "return", errToken);
		this.validateOwnedObjectModifier(Token.Kind.OutKeyword, "out", "return", resolvedTypeName, actualTypeDef, errToken);
	}
}
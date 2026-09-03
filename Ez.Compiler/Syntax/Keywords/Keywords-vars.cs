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
		Token[]? genericTokens,
		Attribute[]? attributes,
		Assignment? assignment
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		meToken,
		nameToken,
		genericTokens,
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

	public VarDefine(
		Module? ownModule,
		KeyDefine? ownDefine,
		Scope? ownScope,
		Token keyToken,
		Token? meToken,
		Token nameToken,
		Node? typeNode,
		Token[]? genericTokens,
		Attribute[]? attributes,
		Assignment? assignment
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		meToken,
		nameToken,
		typeNode,
		genericTokens,
		attributes,
		assignment
	)
	{
		this.keyToken = keyToken;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		if (this.keyToken.kind == Token.Kind.DefKeyword)
		{
			// Defines MUST have either an assignment or extern attribute.
			if (this.assignment == null && !this.hasAttribute<ExternAttribute>())
			{
				throw new Compiler.Error($"Expected assignment or `extern` attribute for `def` define: {this.nameToken.toError()}");
			}
		}

		base.resolveStructure(ownModule, ownScope, context);
	}
}

public class Parameter : DataDefine
{
	public Parameter(
		Module? ownModule,
		KeyDefine? ownDefine,
		Scope? ownScope,
		Token? meToken,
		Token nameToken,
		Node? typeNode,
		Token[]? genericTokens,
		Attribute[]? attributes,
		Assignment? assignment
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		meToken,
		nameToken,
		typeNode,
		genericTokens,
		attributes,
		assignment
	)
	{ }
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
		null,
		attributes,
		null
	)
	{ }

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
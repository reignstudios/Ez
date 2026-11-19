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

public class DefDefine : DataDefine
{
	public Token keyToken;
	private TypeDefine? externTypeDefine;

	public bool isTypeAlias => (this.nameToken.kind == Token.Kind.UpperCaseWord);
	public bool isValueConstant => (this.nameToken.kind == Token.Kind.LowerCaseWord);

	public DefDefine(
		Module? ownModule,
		KeyDefine? ownDefine,
		CodeScope? ownScope,
		Token keyToken,
		Token nameToken,
		Node? typeNode,
		Attribute[]? attributes,
		Assignment? assignment
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		null,
		nameToken,
		typeNode,
		attributes,
		assignment
	)
	{
		this.keyToken = keyToken;

		// For UpperCase `@extern` type defines without an assignment (e.g. `def Size @extern("size_t")`),
		// synthesize an underlying TypeDefine so C type resolution and pointer semantics work seamlessly.
		if (this.isTypeAlias && this.assignment == null && this.hasAttribute<ExternAttribute>())
		{
			var defTypeName = new TypeName(this.nameToken, null, null);
			this.externTypeDefine = new TypeDefine(
				ownModule,
				ownDefine,
				ownScope,
				Token.StructKeyword,
				null,
				defTypeName,
				null,
				attributes
			);
		}
	}

	public override bool hasMemoryAddress() { return false; }

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		if (this.assignment == null && !this.hasAttribute<ExternAttribute>())
		{
			throw new Compiler.Error($"Expected assignment or `extern` attribute for `def` define: {this.nameToken.toError()}");
		}

		if (this.isTypeAlias)
		{
			if (this.typeNode != null)
			{
				throw new Compiler.Error($"Unexpected type annotation on UpperCase `def` type alias: {this.nameToken.toError()}");
			}

			if (this.assignment != null)
			{
				this.assignment.resolveStructure(ownModule, ownScope);

				this.typeName = this.assignment.node.getTypeName();
				if (this.typeName == null) throw new Compiler.Error($"Failed to resolve `def` type alias: Assignment has no TypeName - {this.nameToken.toError()}");

				this.typeDefine = this.assignment.node.getTypeDefine();
				if (this.typeDefine == null) throw new Compiler.Error($"Failed to resolve `def` type alias: Assignment is not a TypeDefine - {this.nameToken.toError()}");
			}
			else if (this.externTypeDefine != null)
			{
				this.externTypeDefine.resolveStructure(ownModule, ownScope, context);
				this.typeName = this.externTypeDefine.getTypeName();
				this.typeDefine = this.externTypeDefine;
			}
		}
		else
		{
			base.resolveStructure(ownModule, ownScope, context);
		}
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		if (this.isTypeAlias)
		{
			if (this.assignment != null)
			{
				this.assignment.resolveStatements(ownModule, ownScope);
			}
		}
		else
		{
			base.resolveStatements(ownModule, ownScope, context, caller);
		}
	}
}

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
		attributes,
		null
	)
	{ }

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
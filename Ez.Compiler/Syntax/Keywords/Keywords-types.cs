namespace Ez;

public class TypeDefine : KeyDefine
{
	public TypeName? name;
	private TypeDefine? aliasTypeDefine;

	public bool isNumeric;

	public TypeDefine(
		Module? ownModule,
		KeyDefine? ownDefine,
		CodeScope? ownScope,
		Token keyToken,
		Token? meToken,
		Token nameToken,
		Token[]? genericTokens,
		Node? typeNode,
		Attribute[]? attributes
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		keyToken,
		meToken,
		nameToken,
		genericTokens,
		typeNode,
		attributes
	) {
		// Create a new TypeName associated with TypeDefine.
		this.name = new TypeName(nameToken, null, null); // TODO: How to handle generics?
		this.name.define = this;
		this.name.typeDefine = this;
		//this.typeDefine = this;

		//// Assign base type token.
		//this.baseNode = baseNode;

		// Flag as numeric if marked.
		if (this.hasAttribute<NumericAttribute>())
		{
			this.isNumeric = true;
		}

		// Add `entity` types to global static list for `all` statements.
		if (keyToken.kind == Token.Kind.EntityKeyword)
		{
			Compiler.addEntityDefine(this);
		}
	}

	public override void injectPreResolve(Module? ownModule, CodeScope? ownScope, Node? context)
	{
		// Inject entity specifics into type definition.
		if (this.keyToken.kind == Token.Kind.EntityKeyword)
		{
			if (this.ownModule != null && this.definition is CodeScope codeDef)
			{
				// TODO: Use `Compiler.literalType_Size` once it's available.
				var sizeTypeNameToken = Compiler.literalType_Int!.nameToken;
				var indexTypeNameToken = Compiler.literalType_Int!.nameToken;

				// Inject `entityIndex` as member variable.
				codeDef.injectVarDefine("entityIndex", indexTypeNameToken, null, this.ownModule, this, false);

				// Inject `entityArray` and `entityCount` as global variables.
				var ptrToken = new Token(nameToken.source) { kind = Token.Kind.MultiplyOperator };
				var ptrMarks = new TypeMarks(null, [new TypeMark(ptrToken, null)]);
				codeDef.injectVarDefine("entityArray", this.nameToken, ptrMarks, this.ownModule, this, true);
				codeDef.injectVarDefine("entityCount", sizeTypeNameToken, null, this.ownModule, this, true);
			}
		}

		base.injectPreResolve(ownModule, ownScope, context);
	}

	public override void injectPostResolve(Module? ownModule, CodeScope? ownScope, Node? context)
	{
		// Inject entity specifics into type definition.
		if (this.keyToken.kind == Token.Kind.EntityKeyword)
		{
			if (this.ownModule != null && this.definition is CodeScope codeDef)
			{
				if (codeDef.varDefines != null)
				{
					// Inject a "global list" reference for every `aspect` member.
					// This list is where the actual `aspect` instance will be allocated.
					foreach (var varDef in codeDef.varDefines)
					{
						var varTypeDef = varDef.getTypeDefine();
						if (varTypeDef == null) continue;
						if (varTypeDef.keyToken.kind == Token.Kind.AspectKeyword)
						{
							//var ptrToken = new Token(nameToken.source, Token.Kind.MultiplyOperator);
							//var typeMarks = new TypeMark[] { new TypeMark(ptrToken, null) };

							var aspectsVarName = varDef.getAspectsName();
							var aspectsVarDef = codeDef.injectVarDefine(aspectsVarName, varTypeDef.nameToken, null, this.ownModule, this, true);
							aspectsVarDef.resolveStructure(this.ownModule, codeDef, null);
						}
					}
				}
			}
		}

		base.injectPostResolve(ownModule, ownScope, context);
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		base.resolveStructure(ownModule, ownScope, context);

		// Handle type aliases.
		if (this.definition is Assignment assignDef)
		{
			this.aliasTypeDefine = assignDef.node.getTypeDefine();
			if (this.aliasTypeDefine == null) throw new Compiler.Error($"Failed to resolve type alias: Assignment is not a TypeDefine {this.nameToken.toText()}");

			//throw new Compiler.Error($"----> {this.assignTypeDefine.nameToken.toText()}");
		}
	}

	public bool isAlias() { return this.definition is Assignment; }

	//public override TypeName? getTypeName() { return this.name; }
	//public override TypeDefine? getTypeDefine() { return this; } // Override NamedDefine's function to get this Type directly!
	public override TypeName? getTypeName() { return (this.aliasTypeDefine != null) ? this.aliasTypeDefine.getTypeName() : this.name; }
	public override TypeDefine? getTypeDefine() { return (this.aliasTypeDefine != null) ? this.aliasTypeDefine.getTypeDefine() : this; }
	public TypeDefine? getBaseDefine() { return this.typeDefine; }
	
	public bool isEnum()
	{
		return (this.keyToken.kind == Token.Kind.EnumKeyword);
	}

	public override int getPointerDepth(DefineContext context, int depth)
	{
		return this.isPointer(context) ? depth + 1 : depth;
	}

	public bool isPointer(DefineContext context)
	{
		switch (context)
		{
			case DefineContext.Member:
				return this.isPointerWhenMember();

			case DefineContext.Function:
			case DefineContext.Parameter:
				return this.isPointerWhenPassed();
		}

		return false;
	}

	public bool isPointerWhenMember()
	{
		switch (this.keyToken.kind)
		{
			case Token.Kind.AspectKeyword:
			case Token.Kind.ObjectKeyword:
			case Token.Kind.EntityKeyword: return true;
		}

		return false;
	}

	public bool isPointerWhenPassed()
	{
		switch (this.keyToken.kind)
		{
			case Token.Kind.AspectKeyword:
			case Token.Kind.ObjectKeyword:
			case Token.Kind.EntityKeyword: return true;
		}

		return false;
	}
}
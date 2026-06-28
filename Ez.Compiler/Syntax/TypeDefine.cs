namespace Ez;

public class TypeDefine : KeyDefine
{
	//public TypeName typeName;
	public bool isNumeric;

	public TypeDefine(
		Module? ownModule,
		KeyDefine? ownDefine,
		CodeScope? ownScope,
		Token keyToken,
		Token? meToken,
		Token nameToken,
		Token[]? genericTokens,
		Attribute[]? attributes
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		keyToken,
		meToken,
		nameToken,
		genericTokens,
		attributes
	)
	{
		// Create a new TypeName associated with TypeDefine.
		this.typeName = new TypeName(nameToken, null, null, null); // TODO: How to handle generics?
		this.typeName.define = this;
		this.typeName.typeDefine = this;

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
				codeDef.injectVarDefine("entityIndex", indexTypeNameToken, null, null, this.ownModule, this, false);

				// Inject `entityArray` and `entityCount` as global variables.
				var ptrToken = new Token(nameToken.source) { kind = Token.Kind.MultiplyOperator };
				var typeMarks = new TypeMark[] { new TypeMark(ptrToken, null) };
				codeDef.injectVarDefine("entityArray", this.nameToken, null, typeMarks, this.ownModule, this, true);
				codeDef.injectVarDefine("entityCount", sizeTypeNameToken, null, null, this.ownModule, this, true);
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
						if (varDef.typeDefine == null) continue;
						if (varDef.typeDefine.keyToken.kind == Token.Kind.AspectKeyword)
						{
							//var ptrToken = new Token(nameToken.source, Token.Kind.MultiplyOperator);
							//var typeMarks = new TypeMark[] { new TypeMark(ptrToken, null) };

							var aspectsVarName = varDef.getAspectsName();
							var aspectsVarDef = codeDef.injectVarDefine(aspectsVarName, varDef.typeDefine.nameToken, null, null, this.ownModule, this, true);
							aspectsVarDef.resolveStructure(this.ownModule, codeDef, null);
						}
					}
				}
			}
		}

		base.injectPostResolve(ownModule, ownScope, context);
	}

	//public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	//{
	//	// Inject entity specifics into type definition.
	//	if (this.keyToken.kind == Token.Kind.EntityKeyword)
	//	{
	//		//var ptrToken = new Token(nameToken.source, Token.Kind.MultiplyOperator);
	//		//var typeMarks = new TypeMark[] { new TypeMark(ptrToken, null) };
	//		//ownScope!.injectVarDefine("all", nameToken, null, typeMarks, ownModule!, this);

	//		var codeScope = this.definition as CodeScope;
	//		var intTypeToken = Compiler.literalType_Int!.nameToken;
	//		codeScope!.injectVarDefine("test", intTypeToken, null, null, ownModule!, this);
	//	}

	//	base.resolveStructure(ownModule, ownScope, context);
	//}

	//public override TypeName? getTypeName() { return this.typeName; }
	public override TypeDefine? getTypeDefine() { return this; } // Override NamedDefine's function to get this Type directly!
	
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
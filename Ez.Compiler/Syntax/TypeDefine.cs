namespace Ez;

using System.Collections.Generic;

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
		List<Token>? genericTokens,
		List<Attribute>? attributes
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
	}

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
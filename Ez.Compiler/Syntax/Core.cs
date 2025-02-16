namespace Ez;

using System;
using System.Collections.Generic;

// ---

public abstract class Node
{
	public Node()
	{
	}

	public abstract void resolve(Scope? scope, Scope? subScope);
}

// ---

public class Name : Node
{
	public Token token;
	public NamedDefine? define;

	public Name(Token token) : base()
	{
		this.token = token;
	}

	public override void resolve(Scope? scope, Scope? subScope)
	{
		this.token.write();

		var s = (subScope == null) ? scope : subScope;

		if (s != null)
		{
			switch (this.token.kind)
			{
				case Token.Kind.MeKeyword:
					this.define = s.findMeDefine();
					break;

				case Token.Kind.LowerCaseWord:
				case Token.Kind.UpperCaseWord:
					this.define = s.findNameDefine(this, subScope == null);
					break;
			}

			if (this.define == null) Console.Write("!");
		}

		Console.WriteLine();
	}
}

public abstract class GenericName : Name
{
	public List<TypeName>? generics;

	public GenericName(Token token, List<TypeName>? generics) : base(token)
	{
		this.generics = generics;
	}

	public override void resolve(Scope? scope, Scope? subScope)
	{
		base.resolve(scope, subScope);

		if (this.generics != null)
		{
			foreach (var generic in this.generics)
			{
				generic.resolve(scope, subScope);
			}
		}
	}
}

public class TypeName : GenericName
{
	public Token? typeMarkToken;

	public TypeName(Token token, List<TypeName>? generics, Token? typeMarkToken) : base(token, generics)
	{
		this.typeMarkToken = typeMarkToken;
	}
}

public class Call : GenericName
{
	public List<Node>? arguments;

	public Call(Token token, List<TypeName>? generics, List<Node>? arguments) : base(token, generics)
	{
		this.arguments = arguments;
	}

	public override void resolve(Scope? scope, Scope? subScope)
	{
		base.resolve(scope, subScope);

		if (this.arguments != null)
		{
			foreach (var argument in this.arguments)
			{
				argument.resolve(scope, null);
			}
		}
	}
}

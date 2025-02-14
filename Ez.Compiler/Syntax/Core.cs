namespace Ez;

using System;
using System.Collections.Generic;

// ---

public abstract class Node
{
	//public Scope? scope; // !
	//public int index = -1;

	public Node()
	{
	}

	public abstract void resolve(Scope? scope, bool lookUp = true);
}

// ---

public class Name : Node
{
	public Token token;
	public KeyType? define;

	public Name(Token token) : base()
	{
		this.token = token;
	}

	public override void resolve(Scope? scope, bool lookUp = true)
	{
		Console.Write("'");
		this.token.write();
		Console.Write("'");

		if (scope != null)
		{
			this.define = scope.resolveName(this, lookUp);
			if (this.define != null) Console.Write(" - FOUND!");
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

	public override void resolve(Scope? scope, bool lookUp = true)
	{
		base.resolve(scope, lookUp);

		if (this.generics != null)
		{
			foreach (var generic in this.generics)
			{
				generic.resolve(scope);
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

	public override void resolve(Scope? scope, bool lookUp = true)
	{
		//Console.Write("Type ");
		base.resolve(scope, lookUp);
	}
}

public class Call : GenericName
{
	public List<Node>? arguments;

	public Call(Token token, List<TypeName>? generics, List<Node>? arguments) : base(token, generics)
	{
		this.arguments = arguments;
	}

	public override void resolve(Scope? scope, bool lookUp = true)
	{
		//Console.Write("Call ");
		base.resolve(scope, lookUp);
	}
}

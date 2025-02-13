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

	public abstract void resolve(Node? context);
}

// ---

public class Name : Node
{
	public Token token;

	public Name(Token token) : base()
	{
		this.token = token;
	}

	public override void resolve(Node? context)
	{
		Console.WriteLine("Resolve Name");
	}
}

public abstract class GenericName : Name
{
	public List<TypeName>? generics;

	public GenericName(Token token) : base(token)
	{
	}

	public void addGeneric(TypeName generic)
	{
		if (this.generics == null) this.generics = new List<TypeName>();

		//generic.scope = this.scope;
		//generic.index = -1;

		this.generics.Add(generic);
	}
}

public class TypeName : GenericName
{
	public Token? typeMarkToken;

	public TypeName(Token token) : base(token)
	{
	}

	public override void resolve(Node? context)
	{
		Console.WriteLine("Resolve TypeName");
	}
}

public class Call : GenericName
{
	public List<Node>? parameters;

	public Call(Token token) : base(token)
	{
	}

	public void addParameter(Node node)
	{
		if (this.parameters == null) this.parameters = new List<Node>();

		//node.scope = this.scope;
		//node.index = -1;

		this.parameters.Add(node);
	}

	public override void resolve(Node? context)
	{
		Console.WriteLine("Resolve Call");
	}
}

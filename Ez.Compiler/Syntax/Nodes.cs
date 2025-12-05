namespace Ez;

using System.Collections.Generic;

// ---

public abstract class Node
{
	//public Node() {}

	public abstract void resolveStructure(Module? ownModule, Scope? ownScope);
	public abstract void resolveStatements(Module? ownModule, Scope? ownScope, Name? context, Call? caller);

	public virtual TypeDefine? getTypeDefine() { return null; }

	public T? getAs<T>() where T : Node
	{
		if (this is T name) return name;
		if (this is Operator oper)
		{
			if (oper.token.kind != Token.Kind.DotOperator) return null;
			if (oper.nodeB is T operName) return operName;
		}

		return null;
	}

	public bool isTypedArgument()
	{
		if (this is Name) return true;
		if (this is Operator oper)
		{
			if (oper.token.kind != Token.Kind.DotOperator)
			{
				return false; // TODO: Get from operator function reference.
			}

			return oper.nodeB.isTypedArgument();
		}
		return false;
	}

	public bool isPointerArgument()
	{
		if (this is Name argName)
		{
			if (argName.define is not TypedDefine argTyped)
			{
				return false;
			}

			return argTyped.isPointerLocalVariable();
		}
		else if (this is Operator argOper)
		{
			if (argOper.token.kind != Token.Kind.DotOperator)
			{
				return false; // TODO: Get from operator function reference.
			}

			return argOper.nodeB.isPointerArgument();
		}

		return false;
	}
}

// ---

public abstract class ScopedNode : Node
{
	public Module? ownModule; // !
	public KeyDefine? ownDefine; // !
	public Scope? ownScope; // !

	public ScopedNode(Module? ownModule, KeyDefine? ownDefine, Scope? ownScope) : base()
	{
		this.ownModule = ownModule;
		this.ownDefine = ownDefine;
		this.ownScope = ownScope;
	}
}

public abstract class AttributedNode : ScopedNode
{
	public List<Attribute>? attributes;

	public AttributedNode(Module? ownModule, KeyDefine? ownDefine, Scope? ownScope, List<Attribute>? attributes) : base(ownModule, ownDefine, ownScope)
	{
		this.attributes = attributes;
	}

	public bool hasAttribute<T>() where T : Attribute
	{
		return this.getAttribute<T>() != null;
	}

	public T? getAttribute<T>() where T : Attribute
	{
		if (this.attributes == null) return null;

		foreach (var attribute in this.attributes)
		{
			if (attribute is T externAttr) return externAttr;
		}

		return null;
	}

	// TODO: Need to resolve `attributes` here in the future (when Custom Attributes are a thing).
}

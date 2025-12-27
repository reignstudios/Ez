namespace Ez;

using System.Collections.Generic;

// ---

public abstract class Node
{
	//public Node() {}

	public abstract void resolveStructure(Module? ownModule, Scope? ownScope, Node? context);
	public abstract void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller);

	public virtual bool hasMemoryAddress() { return false; }
	public virtual TypeName? getTypeName() { return null; }
	public virtual TypeDefine? getTypeDefine() { return null; }

	// ---

	public T? findTail<T>() where T : Node
	{
		var t = this as T;
		if (t != null) return t;
		//if (this is T t) return t;

		if (this is Bracket bracket) return bracket.node.findTail<T>();
		if (this is Parentheses paren) return paren.node.findTail<T>();
		if (this is UniaryOperator uoper) return uoper.node.findTail<T>();

		if (this is Operator oper)
		{
			if (oper.token.kind != Token.Kind.DotOperator) return null;
			return oper.nodeB.findTail<T>();
		}

		return null;
	}

	public Node? findMeNode()
	{
		// NOTE: Me node can NOT be a TypeName.
		//if (this is Name/* && this is not TypeName*/) return this;

		if (this is Bracket bracket) return bracket.node.findMeNode();
		if (this is Parentheses paren) return paren.node.findMeNode();
		if (this is UniaryOperator uoper) return uoper.node.findMeNode();

		if (this is Operator oper)
		{
			if (oper.token.kind == Token.Kind.DotOperator)
			{
				var x = oper.nodeA.findTail<TypeName>();
				if (x != null) return null;
				//if (oper.nodeA is TypeName) return null;
				return oper.nodeA; // NOTE: Me of Call is Node A!
			}
			//else
			//{
			//	oper.nodeB.findMeNode();

			//	//var meName = oper.nodeA.findTail<Name>();
			//	//if (meName == null) return null;//throw new Compiler.Error($"Failed to get call's Me name: {oper.token.toError()}");

			//	//if (meName.isMe) return oper.nodeA;
			//	//if (meName.define is TypedDefine) return oper.nodeA;
			//}
		}

		return null;
	}

	public Scope findScope()
	{
		if (this is Name name)
		{
			//return name.getDefineScope();

			// Modules and Types.
			if (name.define is KeyDefine nameKeyDefine)
			{
				if (nameKeyDefine.definition is Scope nameKeyScope) return nameKeyScope;
				throw new Compiler.Error($"Failed to get Name define's scope: KeyDefine has no Scope - {name.token.toError()}");
			}

			// Variables and Parameters.
			var typeName = name.getTypeName();
			if (typeName == null) throw new Compiler.Error($"Failed to get Name define's scope: TypeName is null - {name.token.toError()}");
			if (typeName.define is not KeyDefine keyTypedDefine) throw new Compiler.Error($"Failed to get Name define's scope: TypeName define is not KeyDefine - {name.token.toError()}");
			if (keyTypedDefine.definition is not Scope keyTypedScope) throw new Compiler.Error($"Failed to get Name define's scope: TypeName define has no Scope - {name.token.toError()}");

			return keyTypedScope;
		}

		if (this is Bracket bracket) { return bracket.node.findScope(); }
		if (this is Parentheses paren) { return paren.node.findScope(); }
		if (this is UniaryOperator uoper) { return uoper.node.findScope(); }

		if (this is KeyDefine keyDef)
		{
			if (keyDef.definition is Scope keyScope) return keyScope;

			throw new Compiler.Error("Failed to find node scope - KeyDefine's definition is not a Scope.");
		}

		if (this is DataDefine dataDef)
		{
			if (dataDef.typeDefine!.definition is Scope typeScope) return typeScope;

			throw new Compiler.Error("Failed to find node scope - TypeDefine's definition is not a Scope.");
		}

		if (this is Operator oper)
		{
			if (oper.token.kind == Token.Kind.DotOperator)
			{
				return oper.nodeB.findScope();
			}

			return oper.funcDefine!.typeDefine!.findScope();
		}

		throw new Compiler.Error("Failed to find node scope.");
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

namespace Ez;

using System;
using System.Collections.Generic;
using System.Xml.Linq;

// ---

public abstract class Node
{
	//public Node() {}

	public abstract void resolveStructure(Module? ownModule, Scope? ownScope, Node? context);
	public abstract void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller);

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

	public TypeName findTypeName()
	{
		// NOTE: Put Name AFTER TypeName as it's inherited.
		if (this is TypeName typeName) { return typeName; }
		if (this is Name name) { return name.getTypeName(); }

		if (this is TypeMark typeMark) { return typeMark.node.findTypeName(); }
		if (this is Bracket bracket) { return bracket.node.findTypeName(); }
		if (this is Parentheses paren) { return paren.node.findTypeName(); }
		if (this is UniaryOperator uoper) { return uoper.node.findTypeName(); }

		//if (this is DefinedDefine keyDef)
		//{
		//	return keyDef.typeName;
		//}

		if (this is DataDefine dataDef)
		{
			var varTypeName = dataDef.typeDefine?.typeName;
			if (varTypeName == null) throw new Compiler.Error("Failed to find TypeName of TypedDefine.");

			return varTypeName;
		}

		if (this is Operator oper)
		{
			if (oper.token.kind == Token.Kind.DotOperator)
			{
				return oper.nodeB.findTypeName();
			}
			else
			{
				var operTypeName = oper.funcDefine?.typeDefine?.typeName;
				if (operTypeName == null) throw new Compiler.Error("Failed to find node scope - Func Definition doesn't return a type.");

				return operTypeName;
			}
		}

		throw new Compiler.Error("Failed to find TypeName of Node.");
	}

	public Scope findScope()
	{
		if (this is Name name) { return name.getDefineScope(); }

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
			//var typeDef = dataDef.typeDefine;
			//if (typeDef == null) throw new Compiler.Error("Failed to find node scope - Type Definition is null.");

			if (dataDef.typeDefine?.definition is Scope typeScope) return typeScope;

			throw new Compiler.Error("Failed to find node scope - TypeDefine's definition is not a Scope.");
		}

		if (this is Operator oper)
		{
			if (oper.token.kind == Token.Kind.DotOperator)
			{
				return oper.nodeB.findScope();
			}
			else
			{
				var funcDef = oper.funcDefine;
				if (funcDef == null) throw new Compiler.Error("Failed to find node scope - Func Definition is null.");
				if (funcDef.typeDefine == null) throw new Compiler.Error("Failed to find node scope - Func Definition doesn't return a type.");

				return funcDef.typeDefine.findScope();
			}
		}

		throw new Compiler.Error("Failed to find node scope.");
	}

	//public NamedDefine? findNamedDefine()
	//{
	//	//var namedDefine = this as NamedDefine;
	//	//if (namedDefine != null) return namedDefine;

	//	var name = this as Name;
	//	if (name != null) { return name.getTypeDefine(); }

	//	if (this is TypeMark typeMark) { return typeMark.node.findNamedDefine(); }
	//	if (this is Bracket bracket) { return bracket.node.findNamedDefine(); }
	//	if (this is Parentheses paren) { return paren.node.findNamedDefine(); }
	//	if (this is UniaryOperator uoper) { return uoper.node.findNamedDefine(); }

	//	if (this is Operator oper)
	//	{
	//		if (oper.token.kind == Token.Kind.DotOperator)
	//		{
	//			return oper.nodeB.findNamedDefine();
	//		}
	//		else
	//		{
	//			if (oper.funcDefine != null) return oper.funcDefine.typeDefine;

	//			return oper.nodeA.findNamedDefine();
	//		}
	//	}

	//	return null;
	//}

	// ---

	//public bool isTypedArgument()
	//{
	//	if (this is Name) return true;

	//	if (this is Operator oper)
	//	{
	//		if (oper.token.kind != Token.Kind.DotOperator)
	//		{
	//			return false; // TODO: Get from operator function reference.
	//		}

	//		return oper.nodeB.isTypedArgument();
	//	}

	//	return false;
	//}

	public bool isPointerArgument()
	{
		//if (this is Bracket bracket) { return bracket.node.isPointerArgument(); }
		//if (this is Parentheses paren) { return paren.node.isPointerArgument(); }
		//if (this is UniaryOperator uoper) { return uoper.node.isPointerArgument(); }

		var namedDef = this as NamedDefine;
		if (namedDef != null)
		{
			//throw new Exception("TEST");
			if (namedDef.typeDefine != null) return namedDef.isPointerType();
		}

		if (this is Name name)
		{
			if (name.define == null) throw new Compiler.Error($"Failed to check PointerArgument: Name's define is null - {name.token.toError()}");
			return name.define.isPointerArgument();
		}

		if (this is Operator oper)
		{
			if (oper.funcDefine != null)
			{
				return oper.funcDefine.isPointerArgument();
				//if (oper.funcDefine.typeNode == null) throw new Compiler.Error($"Failed to check PointerArgument: Func has no TypeNode - {oper.token.toError()}");
				//return oper.funcDefine.typeNode.isPointerArgument();
			}

			return oper.nodeB.isPointerArgument();
		}

		var nameTypeDef = this.getTypeDefine();
		if (nameTypeDef == null) throw new Compiler.Error($"Failed to check PointerArgument.");
		return nameTypeDef.isPointerWhenPassed();
		//throw new Compiler.Error($"Failed to check PointerArgument - {this.GetType().Name}");




		//if (this is Name name)
		//{
		//	if (name.isMe)
		//	{
		//		var meTypeDef = name.getTypeDefine();
		//		if (meTypeDef == null) throw new Compiler.Error($"Failed to check PointerArgument: Name has no TypeNode - {name.token.toError()}");
		//		return meTypeDef.isPointerWhenPassed();
		//	}

		//	if (name.define is not DataDefine dataDef) return false;

		//	return dataDef.isPointerType();
		//}
		//else if (this is Operator oper)
		//{
		//	if (oper.funcDefine != null)
		//	{
		//		if (oper.funcDefine.typeNode == null) throw new Compiler.Error($"Failed to check PointerArgument: Func has no TypeNode - {oper.token.toError()}");
		//		return oper.funcDefine.typeNode.isPointerArgument();
		//	}

		//	return oper.nodeB.isPointerArgument();
		//}

		//return false;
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

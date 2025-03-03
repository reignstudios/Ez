namespace Ez;

using System;
using System.IO;
using System.Collections.Generic;

// ---

public abstract class Node
{
	public Node() {}

	public abstract void resolveStructure(Module? ownModule, Scope? scope, bool findName = false);
	public abstract void resolveStatements(Module? ownModule, Scope? scope, Scope? subScope);
}

// ---

public class Name : Node
{
	public Token token;
	public NamedNode? define;

	public Name(Token token) : base()
	{
		this.token = token;
	}

	public override void resolveStructure(Module? ownModule, Scope? scope, bool findName = false)
	{
		if (findName) this.resolveStatements(ownModule, scope, null);
	}

	public override void resolveStatements(Module? ownModule, Scope? scope, Scope? subScope)
	{
		this.token.write();

		var s = (subScope == null) ? scope : subScope;
		if (s == null)
		{
			Console.Write(" <-- FAIL: Scope is null. Line ");
			Console.WriteLine(this.token.line);
			return;
		}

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

		if (this.define != null)
		{
			if (ownModule == null)
			{
				Console.Write(" <-- FAIL: No owning module. Line ");
				Console.Write(this.token.line);
			}
			else
			{
				if (this.define is TypeDefine typeDefine) ownModule.addUsedTypeDefine(typeDefine);
				else if (this.define is FuncDefine funcDefine) ownModule.addUsedFuncDefine(funcDefine);
				else if (this.define is VarDefine varDefine && varDefine.isGlobal()) ownModule.addUsedVarDefine(varDefine); // NOTE: We only add "global vars" to used var defines since that's what's needed for C extern output rn.
			}
		}
		else
		{
			Console.Write(" <-- FAIL: Line ");
			Console.Write(this.token.line);
		}

		Console.WriteLine();
	}
}

public abstract class GenericName : Name
{
	public List<Node>? generics;

	public GenericName(Token token, List<Node>? generics) : base(token)
	{
		this.generics = generics;
	}

	public override void resolveStructure(Module? ownModule, Scope? scope, bool findName = false)
	{
		base.resolveStructure(ownModule, scope, findName);

		if (this.generics != null)
		{
			foreach (var generic in this.generics)
			{
				generic.resolveStructure(ownModule, scope, true);
			}
		}
	}

	public override void resolveStatements(Module? ownModule, Scope? scope, Scope? subScope)
	{
		base.resolveStatements(ownModule, scope, subScope);

		if (this.generics != null)
		{
			foreach (var generic in this.generics)
			{
				generic.resolveStatements(ownModule, scope, subScope);
			}
		}
	}
}

public class TypeName : GenericName
{
	public Token? typeMarkToken;

	public TypeName(Token token, List<Node>? generics, Token? typeMarkToken) : base(token, generics)
	{
		this.typeMarkToken = typeMarkToken;
	}

	public static TypeName? fromTypeNode(Node typeNode)
	{
		if (typeNode is TypeName tn)
		{
			return tn;
		}
		else if (typeNode is Operator o)
		{
			if (o.token.kind != Token.Kind.DotOperator)
			{
				Console.WriteLine("ERROR - Failed to get TypedNode's typeName: Invalid operator.");
				return null;
			}

			if (o.nodeB is TypeName otn) return otn;
		}

		return null;
	}
}

// ---

public class Call : Node
{
	public Node node;
	public List<Node>? arguments;

	public Call(Node node, List<Node>? arguments) : base()
	{
		this.node = node;
		this.arguments = arguments;
	}

	public override void resolveStructure(Module? ownModule, Scope? scope, bool findName = false)
	{
		// NOTE: We EXPLICITLY IGNORE calling `base.resolveStructure()` here BECAUSE calls aren't evaluated during structure resovle.
		//this.node.resolveStructure(ownModule, scope);

		if (this.arguments != null)
		{
			foreach (var argument in this.arguments)
			{
				argument.resolveStructure(ownModule, scope);
			}
		}
	}

	public override void resolveStatements(Module? ownModule, Scope? scope, Scope? subScope)
	{
		this.node.resolveStatements(ownModule, scope, subScope);

		if (this.arguments != null)
		{
			foreach (var argument in this.arguments)
			{
				argument.resolveStatements(ownModule, scope, null);
			}
		}
	}
}

//public class Call : GenericName
//{
//	public List<Node>? arguments;

//	public Call(Token token, List<TypeName>? generics, List<Node>? arguments) : base(token, generics)
//	{
//		this.arguments = arguments;
//	}

//	public override void resolveStructure(Module? ownModule, Scope? scope, bool findName = false)
//	{
//		// NOTE: We EXPLICITLY IGNORE calling `base.resolveStructure()` here BECAUSE calls aren't evaluated during structure resovle.
//		//base.resolveStructure(ownModule, scope);

//		if (this.arguments != null)
//		{
//			foreach (var argument in this.arguments)
//			{
//				argument.resolveStructure(ownModule, scope);
//			}
//		}
//	}

//	public override void resolveStatements(Module? ownModule, Scope? scope, Scope? subScope)
//	{
//		base.resolveStatements(ownModule, scope, subScope);

//		if (this.arguments != null)
//		{
//			foreach (var argument in this.arguments)
//			{
//				argument.resolveStatements(ownModule, scope, null);
//			}
//		}
//	}
//}

// ---

public abstract class ScopedNode : Node
{
	public Scope? scope; // !

	public ScopedNode(Scope? scope) : base()
	{
		this.scope = scope;
	}
}

public abstract class NamedNode : ScopedNode
{
	public Token nameToken;

	public NamedNode(Scope? scope, Token nameToken) : base(scope)
	{
		this.nameToken = nameToken;
	}

	//public void printPath(char separator = '_')
	//{
	//	void printFrom(Scope scope)
	//	{
	//		var scopeOwnerScope = scope.owner?.scope;
	//		var scopeOwnerNamed = scope.ownerNamed();

	//		if (scopeOwnerScope != null)
	//		{
	//			printFrom(scopeOwnerScope);
	//			Console.Write(separator);
	//		}

	//		if (scopeOwnerNamed != null)
	//		{
	//			scopeOwnerNamed.nameToken.write();
	//		}
	//	}

	//	if (this.scope != null)
	//	{
	//		printFrom(this.scope);
	//		Console.Write(separator);
	//	}

	//	this.nameToken.write();
	//}

	//public string textPath(char separator = '.')
	//{
	//	var result = "";

	//	string printFrom(Scope scope)
	//	{
	//		var result = "";

	//		var scopeOwnerScope = scope.owner?.scope;
	//		var scopeOwnerNamed = scope.ownerNamed();

	//		if (scopeOwnerScope != null)
	//		{
	//			result += printFrom(scopeOwnerScope);
	//			result += separator;
	//		}

	//		if (scopeOwnerNamed != null)
	//		{
	//			result += scopeOwnerNamed.nameToken.toText();
	//		}

	//		return result;
	//	}

	//	if (this.scope != null)
	//	{
	//		result += printFrom(this.scope);
	//		result += separator;
	//	}

	//	result += this.nameToken.toText();

	//	return result;
	//}
}

public abstract class TypedNode : NamedNode
{
	//public TypeName? typeName;
	public Node? typeNode; // TODO: Rename to `typeNode`
	public List<Attribute>? attributes;

	public TypedNode(Scope? scope, Token nameToken, Node? typeName, List<Attribute>? attributes) : base(scope, nameToken)
	{
		this.nameToken = nameToken;
		this.typeNode = typeName;
		this.attributes = attributes;
	}

	public override void resolveStructure(Module? ownModule, Scope? scope, bool findName = false)
	{
		this.typeNode?.resolveStructure(ownModule, scope, true);
	}

	public override void resolveStatements(Module? ownModule, Scope? scope, Scope? subScope)
	{
		this.typeNode?.resolveStatements(ownModule, scope, null);
	}

	public ExternAttribute? externAttribute()
	{
		if (this.attributes == null) return null;

		foreach (var attribute in this.attributes)
		{
			if (attribute is ExternAttribute externAttr) return externAttr;
		}

		return null;
	}
}

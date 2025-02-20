namespace Ez;

using System;
using System.IO;
using System.Collections.Generic;

// ---

public abstract class Node
{
	public Node()
	{
	}

	public abstract void resolve(Module? ownModule, Scope? scope, Scope? subScope);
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

	public override void resolve(Module? ownModule, Scope? scope, Scope? subScope)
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

			if (this.define != null)
			{
				if (this.define is TypeDefine typeDefine) ownModule?.addUsedTypeDefine(typeDefine);
				else if (this.define is FuncDefine funcDefine) ownModule?.addUsedFuncDefine(funcDefine);
			}
			else Console.Write('!');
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

	public override void resolve(Module? ownModule, Scope? scope, Scope? subScope)
	{
		base.resolve(ownModule, scope, subScope);

		if (this.generics != null)
		{
			foreach (var generic in this.generics)
			{
				generic.resolve(ownModule, scope, subScope);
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

	public override void resolve(Module? ownModule, Scope? scope, Scope? subScope)
	{
		base.resolve(ownModule, scope, subScope);

		if (this.arguments != null)
		{
			foreach (var argument in this.arguments)
			{
				argument.resolve(ownModule, scope, null);
			}
		}
	}
}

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

	public string textPath(char separator = '.')
	{
		var result = "";

		string printFrom(Scope scope)
		{
			var result = "";

			var scopeOwnerScope = scope.owner?.scope;
			var scopeOwnerNamed = scope.ownerNamed();

			if (scopeOwnerScope != null)
			{
				result += printFrom(scopeOwnerScope);
				result += separator;
			}

			if (scopeOwnerNamed != null)
			{
				result += scopeOwnerNamed.nameToken.toText();
			}

			return result;
		}

		if (this.scope != null)
		{
			result += printFrom(this.scope);
			result += separator;
		}

		result += this.nameToken.toText();

		return result;
	}
}

public abstract class TypedNode : NamedNode
{
	public TypeName? typeName;

	public TypedNode(Scope? scope, Token nameToken, TypeName? typeName) : base(scope, nameToken)
	{
		this.nameToken = nameToken;
		this.typeName = typeName;
	}

	public override void resolve(Module? ownModule, Scope? scope, Scope? subScope)
	{
		this.typeName?.resolve(ownModule, scope, null);
	}
}

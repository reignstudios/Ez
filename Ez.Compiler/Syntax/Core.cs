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

	public Name? asName()
	{
		if (this is Name name) return name;
		if (this is Operator oper)
		{
			if (oper.token.kind != Token.Kind.DotOperator) return null;
			if (oper.nodeB is Name operName) return operName;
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
			if (argName.define is not TypedNode argTyped)
			{
				return false;
			}

			return argTyped.isPointerDefine();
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
		//if (findName) this.resolveStatements(ownModule, scope, null);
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

			default:
				Console.Write("ERROR - Failed ot resolve Name: Invalid name token `");
				this.token.write();
				Console.WriteLine("`");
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

	// ---

	public TypeName? getDefineTypeName()
	{
		if (this.define == null)
		{
			Console.Write("ERROR - Failed to get Name define's TypeName: Define is null - '");
			this.token.write();
			Console.WriteLine("'");
			return null;
		}

		var typedNode = this.define as TypedNode;
		if (typedNode == null)
		{
			Console.Write("ERROR - Failed to get Name define's TypeName: Define is not TypedNode - '");
			this.token.write();
			Console.WriteLine("'");
			return null;
		}

		var typeNode = typedNode.typeNode;
		if (typeNode == null)
		{
			Console.Write("ERROR - Failed to get Name define's TypeName: Define's typeNode is null - '");
			this.token.write();
			Console.WriteLine("'");
			return null;
		}

		var typeName = TypeName.fromTypeNode(typeNode);
		if (typeName == null)
		{
			Console.Write("ERROR - Failed to get Name define's TypeName: TypeName is null - '");
			this.token.write();
			Console.WriteLine("'");
			return null;
		}

		return typeName;
	}

	public Scope? getDefineScope()
	{
		// Modules and Types.
		if (this.define is KeyDefine nameKeyDefine && nameKeyDefine.definition is Scope nameKeyScope)
		{
			return nameKeyScope;
		}

		// Variables and Parameters.
		var typeName = this.getDefineTypeName();
		if (typeName == null)
		{
			Console.Write("ERROR - Failed to get Name define's scope: Typename is null - '");
			this.token.write();
			Console.WriteLine("'");
			return null;
		}

		if (typeName.define is not KeyDefine keyTypedDefine)
		{
			Console.Write("ERROR - Failed to get Name define's scope: TypeName define is not KeyDefine - '");
			this.token.write();
			Console.WriteLine("'");
			return null;
		}

		if (keyTypedDefine.definition is not Scope keyTypedScope)
		{
			Console.Write("ERROR - Failed to get Name define's scope: TypeName define is not KeyDefine - '");
			this.token.write();
			Console.WriteLine("'");
			return null;
		}

		return keyTypedScope;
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
		if (typeNode is TypeName typeName)
		{
			return typeName;
		}
		
		if (typeNode is Operator typeOper)
		{
			if (typeOper.token.kind != Token.Kind.DotOperator)
			{
				Console.WriteLine("ERROR - Failed to get TypedNode's typeName: Invalid operator.");
				return null;
			}

			if (typeOper.nodeB is TypeName operNodeBTypeName)
			{
				return operNodeBTypeName;
			}
		}

		Console.WriteLine("ERROR - Failed to get TypedNode's typeName.");
		return null;
	}
}

// ---

public class Call : Node
{
	public Node node;
	public FuncDefine? funcDefine;
	public List<Node>? arguments;

	public Call(Node node, List<Node>? arguments) : base()
	{
		this.node = node;
		this.arguments = arguments;
	}

	public override void resolveStructure(Module? ownModule, Scope? scope, bool findName = false)
	{
		// NOTE: We EXPLICITLY IGNORE calling `base.resolveStructure()` here BECAUSE calls aren't evaluated during structure resovle.
		// TODO: In the future we WILL need to detect if the node is a `func` lambda parameter.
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
		this.funcDefine = this.nodeAsFuncDefine();

		if (this.arguments != null)
		{
			foreach (var argument in this.arguments)
			{
				argument.resolveStatements(ownModule, scope, null);
			}
		}
	}

	private FuncDefine? nodeAsFuncDefine()
	{
		var name = this.node.asName();
		if (name == null)
		{
			Console.WriteLine("ERROR - Failed to get FuncDefine from Call node: Node is not Name.");
			return null;
		}

		var funcDefine = name.define as FuncDefine;
		if (funcDefine == null)
		{
			Console.WriteLine("ERROR - Failed to get FuncDefine from Call node: Func is null.");
			return null;
		}

		return funcDefine;
	}
}

// ---

public abstract class ScopedNode : Node
{
	public Module? ownModule;
	public KeyDefine? ownDefine;
	public Scope? scope; // !

	public ScopedNode(Module? ownModule, KeyDefine? ownDefine, Scope? scope) : base()
	{
		this.ownModule = ownModule;
		this.ownDefine = ownDefine;
		this.scope = scope;
	}
}

public abstract class NamedNode : ScopedNode
{
	public Token? meToken;
	public Token nameToken;
	public List<Attribute>? attributes;

	public NamedNode(Module? ownModule, KeyDefine? ownDefine, Scope? scope, Token? meToken, Token nameToken, List<Attribute>? attributes) : base(ownModule, ownDefine, scope)
	{
		this.meToken = meToken;
		this.nameToken = nameToken;
		this.attributes = attributes;
	}

	public bool isGlobal()
	{
		return
			(this.meToken == null) &&
			(this.ownDefine is not FuncDefine);
	}

	public ExternAttribute? getExternAttribute()
	{
		if (this.attributes == null) return null;

		foreach (var attribute in this.attributes)
		{
			if (attribute is ExternAttribute externAttr) return externAttr;
		}

		return null;
	}

	// TODO: Need to resolve `attributes` here in the future (when Custom Attributes are a thing).
}

public abstract class TypedNode : NamedNode
{
	public Node? typeNode;
	public TypeDefine? typeDefine;
	public Assignment? assignment;

	public TypedNode(
		Module? ownModule,
		KeyDefine? ownDefine,
		Scope? scope,
		Token? meToken,
		Token nameToken,
		Node? typeNode,
		List<Attribute>? attributes,
		Assignment? assignment
	) : base(
		ownModule,
		ownDefine,
		scope,
		meToken,
		nameToken,
		attributes)
	{
		this.typeNode = typeNode;
		this.assignment = assignment;
	}

	public override void resolveStructure(Module? ownModule, Scope? scope, bool findName = false)
	{
		this.typeNode?.resolveStructure(ownModule, scope, true);
		this.assignment?.resolveStructure(ownModule, scope);
	}

	public override void resolveStatements(Module? ownModule, Scope? scope, Scope? subScope)
	{
		this.typeNode?.resolveStatements(ownModule, scope, null);
		this.typeDefine = this.typeNodeAsTypeDefine();
		this.assignment?.resolveStatements(ownModule, scope, null);
	}

	private TypeDefine? typeNodeAsTypeDefine()
	{
		if (this.typeNode == null)
		{
			return null;
		}

		var typeName = this.typeNode.asName();
		if (typeName == null)
		{
			Console.WriteLine("ERROR - Failed to get TypeDefine from TypedNode node: TypeNode is not Name.");
			return null;
		}

		var typeDefine = typeName.define as TypeDefine;
		if (typeDefine == null)
		{
			Console.WriteLine("ERROR - Failed to get TypeDefine from TypedNode node: Type is null.");
			return null;
		}

		return typeDefine;
	}

	public bool isPointerDefine()
	{
		if (this.typeNode == null)
		{
			Console.WriteLine("ERROR - Failed to check pointer argument: TypeNode is null.");
			return false;
		}

		if (this.typeDefine == null)
		{
			Console.WriteLine("ERROR - Failed to check pointer parameter: TypedNode's define is null.");
			return false;
		}

		// Handle based on type definition.
		switch (this.typeDefine.keyToken?.kind)
		{
			case Token.Kind.AspectKeyword:
			case Token.Kind.ObjectKeyword:
				return true;
		}

		// Check if type name has pointer marks.
		var argTypeName = TypeName.fromTypeNode(this.typeNode);
		if (argTypeName == null)
		{
			Console.WriteLine("ERROR - Failed to check pointer argument: TypeName is null.");
			return false;
		}

		if (argTypeName.typeMarkToken != null)
		{
			return true;
		}

		return false;
	}
}

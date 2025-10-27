namespace Ez;

using System;
using System.IO;
using System.Collections.Generic;

// ---

public abstract class Node
{
	//public Node() {}

	public abstract void resolveStructure(Module? ownModule, Scope? ownScope);
	public abstract void resolveStatements(Module? ownModule, Scope? ownScope, Scope? subScope, Call? caller);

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
			if (argName.define is not TypedNode argTyped)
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

public class Name : Node
{
	public Token token;
	public NamedNode? define;

	public bool isMe => (this.token.kind == Token.Kind.MeKeyword);

	public Name(Token token) : base()
	{
		this.token = token;
	}

	public bool isGlobal()
	{
		return (this is TypeName) || (this.define is NamedNode namedDefine && namedDefine.isGlobal());
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope)
	{ /* Do Nothing */ }

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Scope? subScope, Call? caller)
	{
		this.resolveDefine(ownModule, ownScope, subScope, caller);

		// Add to used types.
		if (ownModule != null)
		{
			if (this.define is TypeDefine typeDefine) ownModule.addUsedTypeDefine(typeDefine);
			else if (this.define is FuncDefine funcDefine) ownModule.addUsedFuncDefine(funcDefine);
			else if (this.define is VarDefine varDefine && varDefine.isGlobal()) ownModule.addUsedVarDefine(varDefine); // NOTE: We only add "global vars" to used var defines since that's what's needed for C extern output rn.
		}
	}

	protected void resolveDefine(Module? ownModule, Scope? ownScope, Scope? subScope, Call? caller)
	{
		this.token.write();

		if (ownModule == null)
		{
			Console.Write(" <-- FAIL: No owning Module. Line ");
			Console.WriteLine(this.token.line);
			return;
		}

		var noSubScope = (subScope == null);
		var searchScope = (noSubScope) ? ownScope : subScope;
		if (searchScope == null)
		{
			Console.Write(" <-- FAIL: No owning Scope. Line ");
			Console.WriteLine(this.token.line);
			return;
		}

		switch (this.token.kind)
		{
			case Token.Kind.MeKeyword:
				this.define = searchScope.findMeDefine();
				if (this.define == null) Console.Write(" <-- ERROR - Failed to resolve Name: Can't find me token");
				break;

			case Token.Kind.LowerCaseWord:
			case Token.Kind.UpperCaseWord:
				this.define = searchScope.findNamedDefine(this, caller, noSubScope);
				if (this.define == null) Console.Write(" <-- ERROR - Failed to resolve Name: Can't find name token");
				break;

			default:
				Console.Write(" <-- ERROR - Failed to resolve Name: Invalid name token `");
				this.token.write();
				Console.Write("`");
				break;
		}

		if (this.define == null)
		{
			Console.Write(" <-- FAIL: Line ");
			Console.WriteLine(this.token.line);
			return;
		}

		//// Add to used types.
		//if (this.define is TypeDefine typeDefine) ownModule.addUsedTypeDefine(typeDefine);
		//else if (this.define is FuncDefine funcDefine) ownModule.addUsedFuncDefine(funcDefine);
		//else if (this.define is VarDefine varDefine && varDefine.isGlobal()) ownModule.addUsedVarDefine(varDefine); // NOTE: We only add "global vars" to used var defines since that's what's needed for C extern output rn.

		Console.WriteLine();
	}

	// ---

	public override TypeDefine? getTypeDefine()
	{
		if (this.define == null)
		{
			Compiler.startError();
			Compiler.writeError("Failed to get Name's TypeDefine: Define is null - '");
			Compiler.writeError(this.token);
			Compiler.writeErrorLine("'");
			return null;
		}

		var typedNode = this.define as TypedNode;
		if (typedNode == null)
		{
			Compiler.startError();
			Compiler.writeError("Failed to get Name's TypeDefine: Define is not TypedNode - '");
			Compiler.writeError(this.token);
			Compiler.writeErrorLine("'");
			return null;
		}

		return typedNode.typeDefine;
	}

	public TypeName? getTypeName()
	{
		if (this.define == null)
		{
			Compiler.startError();
			Compiler.writeError("Failed to get Name's TypeName: Define is null - '");
			Compiler.writeError(this.token);
			Compiler.writeErrorLine("'");
			return null;
		}

		var typedNode = this.define as TypedNode;
		if (typedNode == null)
		{
			Compiler.startError();
			Compiler.writeError("Failed to get Name's TypeName: Define not TypedNode - '");
			Compiler.writeError(this.token);
			Compiler.writeErrorLine("'");
			return null;
		}

		var typeNode = typedNode.typeNode;
		if (typeNode == null)
		{
			Compiler.startError();
			Compiler.writeError("Failed to get Name's TypeName: TypeNode is null - '");
			Compiler.writeError(this.token);
			Compiler.writeErrorLine("'");
			return null;
		}

		var typeName = TypeName.fromTypeNode(typeNode);
		if (typeName == null)
		{
			Compiler.startError();
			Compiler.writeError("Failed to get Name's TypeName: TypeName is null - '");
			Compiler.writeError(this.token);
			Compiler.writeErrorLine("'");
			return null;
		}

		return typeName;
	}

	//public TypeDefine? getDefineType()
	//{
	//	// Types.
	//	if (this.define is TypeDefine defineTypeDefine)
	//	{
	//		return defineTypeDefine;
	//	}

	//	// Variables and Parameters.
	//	var typeName = this.getDefineTypeName();
	//	if (typeName == null)
	//	{
	//		Console.Write("ERROR - Failed to get Name define's TypeDefine: TypeName is null - '");
	//		this.token.write();
	//		Console.WriteLine("'");
	//		return null;
	//	}

	//	if (typeName.define is not TypeDefine keyTypedDefine)
	//	{
	//		Console.Write("ERROR - Failed to get Name define's TypeDefine: TypeName define is not TypeDefine - '");
	//		this.token.write();
	//		Console.WriteLine("'");
	//		return null;
	//	}

	//	return keyTypedDefine;
	//}

	public Scope? getDefineScope()
	{
		// Modules and Types.
		if (this.define is KeyDefine nameKeyDefine && nameKeyDefine.definition is Scope nameKeyScope)
		{
			return nameKeyScope;
		}

		// Variables and Parameters.
		var typeName = this.getTypeName();
		if (typeName == null)
		{
			Compiler.startError();
			Compiler.writeError("Failed to get Name define's scope: Typename is null - '");
			Compiler.writeError(this.token);
			Compiler.writeErrorLine("'");
			return null;
		}

		if (typeName.define is not KeyDefine keyTypedDefine)
		{
			Compiler.startError();
			Compiler.writeError("Failed to get Name define's scope: TypeName define is not KeyDefine - '");
			Compiler.writeError(this.token);
			Compiler.writeErrorLine("'");
			return null;
		}

		if (keyTypedDefine.definition is not Scope keyTypedScope)
		{
			Compiler.startError();
			Compiler.writeError("Failed to get Name define's scope: TypeName define is not KeyDefine - '");
			Compiler.writeError(this.token);
			Compiler.writeErrorLine("'");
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

	public override void resolveStructure(Module? ownModule, Scope? ownScope)
	{
		base.resolveStructure(ownModule, ownScope);

		if (this.generics != null)
		{
			foreach (var generic in this.generics)
			{
				generic.resolveStructure(ownModule, ownScope);
			}
		}
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Scope? subScope, Call? caller)
	{
		base.resolveStatements(ownModule, ownScope, subScope, caller);

		if (this.generics != null)
		{
			foreach (var generic in this.generics)
			{
				generic.resolveStatements(ownModule, ownScope, subScope, caller);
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

	public override void resolveStructure(Module? ownModule, Scope? ownScope)
	{
		this.resolveDefine(ownModule, ownScope, null, null); // Resolve type-name defines during structure pass.
		base.resolveStructure(ownModule, ownScope);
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
				Compiler.startError();
				Compiler.writeErrorLine("Failed to get TypedNode's typeName: Invalid operator.");
				return null;
			}

			if (typeOper.nodeB is TypeName operNodeBTypeName)
			{
				return operNodeBTypeName;
			}
		}

		Compiler.startError();
		Compiler.writeErrorLine("Failed to get TypedNode's typeName.");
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

	public override void resolveStructure(Module? ownModule, Scope? ownScope)
	{
		if (this.arguments != null)
		{
			foreach (var argument in this.arguments)
			{
				argument.resolveStructure(ownModule, ownScope);
			}
		}

		// NOTE: We EXPLICITLY IGNORE calling `base.resolveStructure()` here BECAUSE calls aren't evaluated during structure resovle.
		// TODO: In the future we WILL need to detect if the node is a `func` lambda parameter.
		//
		// this.node.resolveStructure(ownModule, ownScope); // DONT DO!
		//
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Scope? subScope, Call? caller)
	{
		// NOTE: Resolve arguments BEFORE name (for parameter matching).
		if (this.arguments != null)
		{
			foreach (var argument in this.arguments)
			{
				argument.resolveStatements(ownModule, ownScope, null, null);
			}
		}

		this.node.resolveStatements(ownModule, ownScope, subScope, this);
		this.resolveFuncDefine(ownModule);
	}

	private void resolveFuncDefine(Module? ownModule)
	{
		// Get name from node.
		var name = this.node.getAs<Name>();
		if (name == null)
		{
			Compiler.startError();
			Compiler.writeErrorLine("Failed to get FuncDefine from Call node: Node is not Name.");
			return;
		}

		if (name.define == null)
		{
			Compiler.startError();
			Compiler.writeErrorLine("Failed to get FuncDefine from Call node: Name define is null.'");
			return;
		}

		// Assign func define.
		if (name.define is FuncDefine funcDefine)
		{
			this.funcDefine = funcDefine;
		}
		else if (name.define is TypeDefine typeDefine)
		{
			this.funcDefine = typeDefine.findFuncDefine(this, true);
			if (this.funcDefine != null) ownModule?.addUsedFuncDefine(this.funcDefine);
		}
		else
		{
			Compiler.startError();
			Compiler.writeError("Failed to get FuncDefine from Call node: Func is unexpected name define - ");
			Compiler.writeErrorLine(name.define.GetType().Name);
			return;
		}

		// Handle external use flag.
		if (this.funcDefine != null && this.funcDefine.ownModule != ownModule)
		{
			this.funcDefine.isUsedByOtherModules = true;
		}
	}

	public override TypeDefine? getTypeDefine()
	{
		return this.funcDefine?.getTypeDefine();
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

public abstract class NamedNode : AttributedNode
{
	public Token? meToken;
	public Token nameToken;

	public NamedNode(
		Module? ownModule,
		KeyDefine? ownDefine,
		Scope? ownScope,
		Token? meToken,
		Token nameToken,
		List<Attribute>?
		attributes
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		attributes
	) {
		this.meToken = meToken;
		this.nameToken = nameToken;
	}

	public bool isGlobal()
	{
		return (this.meToken == null) && (this.ownDefine is not FuncDefine);
	}
}

public abstract class TypedNode : NamedNode
{
	public Node? typeNode;
	public TypeDefine? typeDefine;
	public Assignment? assignment;

	public TypedNode(
		Module? ownModule,
		KeyDefine? ownDefine,
		Scope? ownScope,
		Token? meToken,
		Token nameToken,
		Node? typeNode,
		List<Attribute>? attributes,
		Assignment? assignment
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		meToken,
		nameToken,
		attributes)
	{
		this.typeNode = typeNode;
		this.assignment = assignment;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope)
	{
		this.typeNode?.resolveStructure(ownModule, ownScope);
		this.typeDefine = TypeDefine.fromTypeNode(this.typeNode);

		this.assignment?.resolveStructure(ownModule, ownScope);
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Scope? subScope, Call? caller)
	{
		this.typeNode?.resolveStatements(ownModule, ownScope, null, caller);
		//this.typeDefine = TypeDefine.fromTypeNode(this.typeNode);

		this.assignment?.resolveStatements(ownModule, ownScope, null);
	}

	public override TypeDefine? getTypeDefine()
	{
		return this.typeDefine;
	}

	public bool isPointerLocalVariable()
	{
		if (this.typeNode == null)
		{
			Compiler.startError();
			Compiler.writeError("Failed to check pointer argument: TypeNode is null - ");
			Compiler.writeErrorLine(this.nameToken);
			return false;
		}

		if (this.typeDefine == null)
		{
			Compiler.startError();
			Compiler.writeError("Failed to check pointer parameter: TypedNode's define is null - ");
			Compiler.writeErrorLine(this.nameToken);
			return false;
		}

		// Handle based on type definition.
		switch (this.typeDefine.keyToken.kind)
		{
			case Token.Kind.AspectKeyword:
			case Token.Kind.ObjectKeyword:
			case Token.Kind.EntityKeyword:
				return true;
		}

		// Check if type name has pointer marks.
		var argTypeName = TypeName.fromTypeNode(this.typeNode);
		if (argTypeName == null)
		{
			Compiler.startError();
			Compiler.writeError("Failed to check pointer argument: TypeName is null - ");
			Compiler.writeErrorLine(this.nameToken);
			return false;
		}

		if (argTypeName.typeMarkToken != null)
		{
			return true;
		}

		return false;
	}
}

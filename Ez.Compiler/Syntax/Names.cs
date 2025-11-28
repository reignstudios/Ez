namespace Ez;

using System;
using System.Collections.Generic;

public class Name : Node
{
	public Token token;
	public NamedDefine? define;

	public bool isMe => (this.token.kind == Token.Kind.MeKeyword);

	public Name(Token token) : base()
	{
		this.token = token;
	}

	public bool isTypeOrField()
	{
		return (this is TypeName) || (this.define is NamedDefine namedDefine && namedDefine.isMember());
	}

	public bool isGlobal()
	{
		return (this is TypeName) || (this.define is NamedDefine namedDefine && namedDefine.isGlobal());
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope)
	{ /* Do Nothing */ }

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Name? context, Call? caller)
	{
		this.resolveDefine(ownModule, ownScope, context, caller);

		// Add to used types.
		if (ownModule != null)
		{
			if (this.define is TypeDefine typeDefine) ownModule.addUsedTypeDefine(typeDefine);
			else if (this.define is FuncDefine funcDefine) ownModule.addUsedFuncDefine(funcDefine);
			else if (this.define is VarDefine varDefine && varDefine.isGlobal()) ownModule.addUsedVarDefine(varDefine); // NOTE: We only add "global vars" to used var defines since that's what's needed for C extern output rn.
		}
	}

	protected void resolveDefine(Module? ownModule, Scope? ownScope, Name? context, Call? caller)
	{
		this.token.write();
		Console.WriteLine();

		if (ownModule == null)
		{
			Compiler.startError();
			Compiler.writeError("No owning Module. Token ");
			Compiler.writeErrorLine(this.token);
			return;
		}

		Scope? contextScope = null;
		if (context != null) contextScope = context.getDefineScope();

		var noSubScope = (contextScope == null);
		var searchScope = (noSubScope) ? ownScope : contextScope;
		if (searchScope == null)
		{
			Compiler.startError();
			Compiler.writeError("No owning Scope. Token ");
			Compiler.writeErrorLine(this.token);
			return;
		}

		switch (this.token.kind)
		{
			case Token.Kind.MeKeyword:
				this.define = searchScope.findMeDefine();
				if (this.define == null)
				{
					Compiler.startError();
					Compiler.writeErrorLine("Failed to resolve Name: Can't find me token");
				}
				break;

			case Token.Kind.LowerCaseWord:
			case Token.Kind.UpperCaseWord:
				this.define = searchScope.findNameDefine(this, context, caller);
				if (this.define == null)
				{
					Compiler.startError();
					Compiler.writeErrorLine("Failed to resolve Name: Can't find name token");
				}
				break;

			default:
				Compiler.startError();
				Compiler.writeError("Failed to resolve Name: Invalid name token ");
				Compiler.writeErrorLine(this.token);
				break;
		}

		if (this.define == null)
		{
			Compiler.startError();
			Compiler.writeError("Define is null. Token ");
			Compiler.writeErrorLine(this.token);
			return;
		}

		//// Add to used types.
		//if (this.define is TypeDefine typeDefine) ownModule.addUsedTypeDefine(typeDefine);
		//else if (this.define is FuncDefine funcDefine) ownModule.addUsedFuncDefine(funcDefine);
		//else if (this.define is VarDefine varDefine && varDefine.isGlobal()) ownModule.addUsedVarDefine(varDefine); // NOTE: We only add "global vars" to used var defines since that's what's needed for C extern output rn.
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

		var typedNode = this.define as TypedDefine;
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

		var typedNode = this.define as TypedDefine;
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

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Name? context, Call? caller)
	{
		base.resolveStatements(ownModule, ownScope, context, caller);

		if (this.generics != null)
		{
			foreach (var generic in this.generics)
			{
				generic.resolveStatements(ownModule, ownScope, context, caller);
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

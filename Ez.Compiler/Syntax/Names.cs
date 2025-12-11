namespace Ez;

using System;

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
		this.addToUsedDefines(ownModule);
	}

	protected void resolveDefine(Module? ownModule, Scope? ownScope, Name? context, Call? caller)
	{
		//this.token.write();
		//Console.WriteLine();

		if (ownModule == null)
		{
			throw new Compiler.Error($"No owning Module. Token {this.token.toError()}");
		}

		Scope? contextScope = null;
		if (context != null) contextScope = context.getDefineScope();

		var noSubScope = (contextScope == null);
		var searchScope = (noSubScope) ? ownScope : contextScope;
		if (searchScope == null) throw new Compiler.Error($"No owning Scope. Token {this.token.toError()}");

		switch (this.token.kind)
		{
			case Token.Kind.MeKeyword:
				this.define = searchScope.findMeDefine();
				//if (this.define == null) throw new Compiler.Error($"Failed to resolve Name: Can't find me token  {this.token.toError()}");
				break;

			case Token.Kind.LowerCaseWord:
			case Token.Kind.UpperCaseWord:
				this.define = searchScope.findNameDefine(this, context, caller);
				//if (this.define == null) throw new Compiler.Error($"Failed to resolve Name: Can't find name token {this.token.toError()}");
				break;

			default:
				throw new Compiler.Error($"Failed to resolve Name: Invalid name token {this.token.toError()}");
		}

		if (this.define == null)
		{
			throw new Compiler.Error($"Define is null. Token {this.token.toError()}");
		}

		//// Add to used types.
		//if (this.define is TypeDefine typeDefine) ownModule.addUsedTypeDefine(typeDefine);
		//else if (this.define is FuncDefine funcDefine) ownModule.addUsedFuncDefine(funcDefine);
		//else if (this.define is VarDefine varDefine && varDefine.isGlobal()) ownModule.addUsedVarDefine(varDefine); // NOTE: We only add "global vars" to used var defines since that's what's needed for C extern output rn.
	}

	protected void addToUsedDefines(Module? ownModule)
	{
		// Add to used types.
		if (ownModule == null)
		{
			throw new Compiler.Error("Failed to add Used Define: Owner module is null");
		}

		if (this.define is Module module)
		{
			// Skip.
		}
		else if (this.define is TypeDefine typeDefine)
		{
			var usedTypeDefine = ownModule.addUsedTypeDefine(typeDefine);
			if (usedTypeDefine == null) throw new Compiler.Error($"Failed to add Used TypeDefine - {typeDefine.nameToken.toError()}");

			if (this is TypeName typeName)
			{
				if (typeName.genericArgs != null)
				{
					var usedGenerics = usedTypeDefine.findOrAddGenerics(typeName);
					if (usedGenerics == null) throw new Compiler.Error($"Failed to find or add Used Generics - {typeName.token}");
				}
			}
		}
		else if (this.define is FuncDefine funcDefine)
		{
			ownModule.addUsedFuncDefine(funcDefine);
		}
		else if (this.define is VarDefine varDefine)
		{
			// NOTE: We only add "global vars" to used var defines since that's what's needed for C extern output rn.
			if (varDefine.isGlobal()) ownModule.addUsedVarDefine(varDefine);
		}
		else if (this.define is Parameter parameter)
		{
			// Skip.
		}
		else
		{
			var errorMessage = (define == null) ? "" : $"{define.nameToken} - {define.GetType().Name}";
			throw new Compiler.Error($"Failed to add Used Define - {errorMessage}");
		}
	}

	// ---

	public override TypeDefine? getTypeDefine()
	{
		if (this.define == null) throw new Compiler.Error($"Failed to get Name's TypeDefine: Define is null - '{this.token.toError()}'");

		var typedNode = this.define as TypedDefine;
		if (typedNode == null) throw new Compiler.Error($"Failed to get Name's TypeDefine: Define is not TypedNode - '{this.token.toError()}'");

		return typedNode.typeDefine;
	}

	public TypeName? getTypeName()
	{
		if (this.define == null) throw new Compiler.Error($"Failed to get Name's TypeName: Define is null - '{this.token.toError()}'");

		var typedNode = this.define as TypedDefine;
		if (typedNode == null) throw new Compiler.Error($"Failed to get Name's TypeName: Define not TypedNode - '{this.token.toError()}'");

		//var typeNode = typedNode.typeNode;
		//if (typeNode == null) throw new Compiler.Error($"Failed to get Name's TypeName: TypeNode is null - '{this.token.toError()}'");

		//var typeName = TypeName.fromTypeNode(typeNode);
		var typeName = typedNode.typeName;
		if (typeName == null) throw new Compiler.Error($"Failed to get Name's TypeName: TypeName is null - '{this.token.toError()}'");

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
		if (typeName == null) throw new Compiler.Error($"Failed to get Name define's scope: Typename is null - '{this.token.toError()}'");

		if (typeName.define is not KeyDefine keyTypedDefine)
		{
			throw new Compiler.Error($"Failed to get Name define's scope: TypeName define is not KeyDefine - '{this.token.toError()}'");
		}

		if (keyTypedDefine.definition is not Scope keyTypedScope)
		{
			throw new Compiler.Error($"Failed to get Name define's scope: TypeName define is not KeyDefine - '{this.token.toError()}'");
		}

		return keyTypedScope;
	}
}

// ---

public class GenericArg
{
	public Node typeNode;
	public TypeName? typeName;

	public GenericArg(Node typeNode)
	{
		this.typeNode = typeNode;
	}

	public void resolveStructure(Module? ownModule, Scope? ownScope)
	{
		this.typeNode.resolveStructure(ownModule, ownScope);
		//this.typeName = TypeName.fromTypeNode(this.typeNode);
	}

	public void resolveStatements(Module? ownModule, Scope? ownScope, Name? context, Call? caller)
	{
		this.typeNode.resolveStatements(ownModule, ownScope, context, caller);
		this.typeName = TypeName.fromTypeNode(this.typeNode);
	}
}

// ---

public class TypeName : Name
{
	public Token? typeMarkToken;
	public TypeDefine? typeDefine;
	public GenericArg[]? genericArgs;

	public TypeName(Token token, GenericArg[]? genericArgs, Token? typeMarkToken) : base(token)
	{
		this.typeMarkToken = typeMarkToken;
		this.genericArgs = genericArgs;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope)
	{
		// Resolve generic arguments.
		if (this.genericArgs != null)
		{
			foreach (var generic in this.genericArgs)
			{
				generic.resolveStructure(ownModule, ownScope);
			}
		}

		// Resolve type-name defines during structure pass.
		this.resolveDefine(ownModule, ownScope, null, null);

		if (this.define is TypeDefine typeDefine)
		{
			this.typeDefine = typeDefine;//TypeDefine.fromTypeName(this);
		}

		//// Resolve name structure.
		//base.resolveStructure(ownModule, ownScope);
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Name? context, Call? caller)
	{
		// Resolve generic arguments.
		if (this.genericArgs != null)
		{
			foreach (var generic in this.genericArgs)
			{
				generic.resolveStatements(ownModule, ownScope, context, caller);
			}
		}

		// Resolve name statements.
		base.resolveStatements(ownModule, ownScope, context, caller);

		//this.typeDefine = TypeDefine.fromTypeName(this);
		//this.addToUsedDefines(ownModule);
	}

	public static TypeName fromTypeNode(Node typeNode)
	{
		//if (typeNode == null) return null;
		if (typeNode is TypeName typeName) return typeName;

		if (typeNode is Operator typeOper)
		{
			if (typeOper.token.kind != Token.Kind.DotOperator)
			{
				throw new Compiler.Error("Failed to get TypeName from TypeNode: Invalid operator kind.");
			}

			if (typeOper.nodeB is TypeName operNodeBTypeName)
			{
				return operNodeBTypeName;
			}

			//return null;
			throw new Compiler.Error("Failed to get TypeName from TypeNode: Invalid operator.");
		}

		throw new Compiler.Error("Failed to get TypeName from TypeNode.");
	}

	public static TypeName? fromAssignment(Node? assignment)
	{
		if (assignment == null) return null;
		if (assignment is TypeName typeName) return typeName;
		if (assignment is Operator oper) return fromAssignment(oper.nodeB); // TODO: Treat operator as Call once operator overloading works.
		if (assignment is Call call)
		{
			if (call.funcDefine == null) return null;
			return call.funcDefine.typeName;
		}

		throw new Compiler.Error("Failed to get TypedNode's typeName.");
	}
}

using System;

namespace Ez;

//using System;

public class Name : Node
{
	public Token token;
	public NamedDefine? define;

	public Name(Token token) : base()
	{
		this.token = token;
	}

	public bool isMe => (this.token.kind == Token.Kind.MeKeyword);

	public bool isMember()
	{
		return (this.token.kind == Token.Kind.MeKeyword) || ((this is not TypeName) && (this.define is NamedDefine namedDefine && namedDefine.isMember()));
	}

	public bool isGlobal()
	{
		return (this.token.kind != Token.Kind.MeKeyword) && ((this is TypeName) || (this.define is NamedDefine namedDefine && namedDefine.isGlobal()));
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{ /* Do Nothing */ }

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		this.resolveDefine(ownModule, ownScope, context, caller);
		this.addToUsedDefines(ownModule);
	}

	protected void resolveDefine(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		//this.token.write();
		//Console.WriteLine();

		//if (ownModule == null)
		//{
		//	throw new Compiler.Error($"No owning Module. Token {this.token.toError()}");
		//}

		Scope? searchScope;

		if (context == null)
		{
			searchScope = ownScope;
		}
		else
		{
			searchScope = context.findScope();
			//searchScope = contextName.getDefineScope();
		}

		//var searchScope = hasContext ? ownScope : context.getDefineScope();
		if (searchScope == null) throw new Compiler.Error($"Failed to resolve define: No owning Scope - {this.token.toError()}");

		switch (this.token.kind)
		{
			case Token.Kind.MeKeyword:
				this.define = searchScope.findMeDefine();
				if (this.define == null) throw new Compiler.Error($"Failed to resolve Name: Can't find me token - {this.token.toError()}");
				break;

			case Token.Kind.LowerCaseWord:
			case Token.Kind.UpperCaseWord:
				if (context == null)
				{
					this.define = searchScope.findNameDefine(this.token, true, caller);
				}
				else
				{
					var contextName = context.findTail<Name>();
					var isGlobal = (contextName != null && contextName is TypeName);
					this.define = searchScope.findNameDefine(this.token, isGlobal, caller);
				}
				if (this.define == null) throw new Compiler.Error($"Failed to resolve Name: Can't find name token - {this.token.toError()}");
				break;

			default:
				throw new Compiler.Error($"Failed to resolve Name: Invalid name token - {this.token.toError()}");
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
			// SKIP: We do NOT need to add parameters to used defines.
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
		if (this.define == null) throw new Compiler.Error($"Failed to get Name's TypeDefine: Define is null - {this.token.toError()}");

		if (this.define is TypeDefine typeDef)
		{
			return typeDef;
		}

		var dataDef = this.define as DataDefine;
		if (dataDef == null) throw new Compiler.Error($"Failed to get Name's TypeDefine: Define is not DataDefine - {this.token.toError()}");

		return dataDef.typeDefine;

		//if (this.token.kind == Token.Kind.MeKeyword)
		//{
		//	var meTypeDef = this.define as TypeDefine;
		//	if (meTypeDef == null) throw new Compiler.Error($"Failed to get Me's TypeDefine: Define is not DataDefine - {this.token.toError()}");

		//	return meTypeDef;
		//}
		//else
		//{
		//	var dataDef = this.define as TypedDefine;
		//	if (dataDef == null) throw new Compiler.Error($"Failed to get Name's TypeDefine: Define is not DataDefine - {this.token.toError()}");

		//	return dataDef.typeDefine;
		//}
	}

	public TypeName getTypeName()
	{
		if (this.define == null) throw new Compiler.Error($"Failed to get Name's TypeName: Define is null - {this.token.toError()}");
		if (this.define is TypeDefine typeDef) return typeDef.typeName;

		var dataDef = this.define as DataDefine;
		if (dataDef == null) throw new Compiler.Error($"Failed to get Name's TypeName: Define not DataDefine - {this.token.toError()}");

		var typeName = dataDef.typeDefine?.typeName;
		if (typeName == null) throw new Compiler.Error($"Failed to get Name's TypeName: TypeName is null - {this.token.toError()}");

		return typeName;
	}

	public Scope getDefineScope()
	{
		// Modules and Types.
		if (this.define is KeyDefine nameKeyDefine && nameKeyDefine.definition is Scope nameKeyScope)
		{
			return nameKeyScope;
		}

		// Variables and Parameters.
		var typeName = this.getTypeName();
		if (typeName.define is not KeyDefine keyTypedDefine)
		{
			throw new Compiler.Error($"Failed to get Name define's scope: TypeName define is not KeyDefine - {this.token.toError()}");
		}

		if (keyTypedDefine.definition is not Scope keyTypedScope)
		{
			throw new Compiler.Error($"Failed to get Name define's scope: TypeName define has no Scope - {this.token.toError()}");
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
		this.typeNode.resolveStructure(ownModule, ownScope, null);
	}

	public void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		this.typeNode.resolveStatements(ownModule, ownScope, null, caller);
		this.typeName = this.typeNode.findTypeName();
	}
}

// ---

public class TypeName : Name
{
	//public Token? typeMarkToken;
	public TypeDefine? typeDefine;
	public GenericArg[]? genericArgs;

	public TypeName(Token token, GenericArg[]? genericArgs/*, Token? typeMarkToken*/) : base(token)
	{
		//this.typeMarkToken = typeMarkToken;
		this.genericArgs = genericArgs;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		// Resolve generic arguments.
		if (this.genericArgs != null)
		{
			foreach (var generic in this.genericArgs)
			{
				generic.resolveStructure(ownModule, ownScope);
			}
		}

		//// Resolve name structure.
		//base.resolveStructure(ownModule, ownScope);

		// Resolve type-name defines during structure pass.
		this.resolveDefine(ownModule, ownScope, context, null);

		if (this.define is TypeDefine typeDefine)
		{
			this.typeDefine = typeDefine;
		}
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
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
	}

	public static TypeName fromAssignment(Node assignment)
	{
		if (assignment is TypeName assignTypeName) return assignTypeName;
		if (assignment is Name assignName) return assignName.getTypeName(); // NOTE: Put Bracket AFTER TypeName since it's inherited.

		if (assignment is Operator assignOper)
		{
			if (assignOper.funcDefine != null)
			{
				var assignOperTypeName = assignOper.funcDefine.typeDefine?.typeName;
				if (assignOperTypeName == null) throw new Compiler.Error($"Failed to get TypedName from assignment: Operator FuncDefine's TypeName is null - {assignOper.token.toError()}.");

				return assignOperTypeName;
			}

			return fromAssignment(assignOper.nodeB);
		}

		if (assignment is Call call)
		{
			if (call.funcDefine == null) throw new Compiler.Error($"Failed to get TypedName from assignment: Call's FuncDefine is null - {call.openToken.toError()}.");

			var callTypeName = call.funcDefine.typeDefine?.typeName;
			if (callTypeName == null) throw new Compiler.Error($"Failed to get TypedName from assignment: Call FuncDefine's TypeName is null - {call.openToken.toError()}.");

			return callTypeName;
		}
		
		if (assignment is Bracket bracket) // NOTE: Put Bracket AFTER Call since it's inherited.
		{
			return fromAssignment(bracket.node);
			//if (bracket.node is TypeName bracketTypeName) return bracketTypeName;
			
			//if (bracket.node is Name bracketName)
			//{
			//	var bracketNameTypeName = bracketName.getTypeName();
			//	if (bracketNameTypeName == null) throw new Compiler.Error($"Failed to get assignement Bracket as Name: {bracketName.token.toError()}.");

			//	// NOTE: We must make a DUPLICATE of the TypeName here to strip-off the Pointer Marks.
			//	return bracketNameTypeName.getOrCopyWithoutPointerMark();
			//}
			
			//if (bracket.node is Operator bracketOper)
			//{
			//	var bracketOperTypeName = bracketOper.findLast<TypeName>();
			//	if (bracketOperTypeName == null) throw new Compiler.Error($"Failed to get assignement Bracket operator as TypeName: {bracketOper.token.toError()}.");

			//	return bracketOperTypeName;
			//}

			//throw new Compiler.Error($"Failed to handle TypedNode of Bracket Assignment: {bracket.node.GetType().Name}.");
		}

		if (assignment is Parentheses paren)
		{
			return fromAssignment(paren.node);
		}

		if (assignment is Literal assignLit)
		{
			switch (assignLit.token.kind)
			{
				case Token.Kind.TrueLiteral:
				case Token.Kind.FalseLiteral: return Compiler.literalType_Bool!.typeName;

				case Token.Kind.IntLiteral: return Compiler.literalType_Int!.typeName;
				case Token.Kind.IntegerLiteral: return Compiler.literalType_Integer!.typeName;

				case Token.Kind.NumLiteral: return Compiler.literalType_Num!.typeName;
				case Token.Kind.NumberLiteral: return Compiler.literalType_Number!.typeName;

				case Token.Kind.TextLiteral: return Compiler.literalType_Text!.typeName;
				case Token.Kind.CharLiteral: return Compiler.literalType_Char!.typeName;
			}
		}

		throw new Compiler.Error($"Failed to get TypedName from assignment: {assignment.GetType().Name}.");
	}

	//private TypeName getOrCopyWithoutPointerMark()
	//{
	//	if (this.typeMarkToken == null) return this;
	//	if (this.typeMarkToken?.kind != Token.Kind.MultiplyOperator) return this;

	//	var typeName = new TypeName(this.token, this.genericArgs, null);
	//	typeName.define = this.define;

	//	return typeName;
	//}

	//public bool isPointerType()
	//{
	//	if (this.typeDefine == null)
	//	{
	//		throw new Compiler.Error($"Failed to check TypeName's pointer: TypeDefine is null - {token.toError()}");
	//	}

	//	switch (this.typeDefine.keyToken.kind)
	//	{
	//		case Token.Kind.ObjectKeyword:
	//		case Token.Kind.EntityKeyword:
	//			return true;
	//	}

	//	//return (this.typeMarkToken != null);
	//	return false;
	//}
}

// ---

public class TypeMark : Node
{
	public Token token;
	public Node node;

	public TypeMark(Token token, Node node) : base()
	{
		if (node is not TypeName && node is not TypeMark)
		{
			throw new Compiler.Error("Failed to create TypeMark: Invalid node");
		}

		this.token = token;
		this.node = node;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		this.node.resolveStructure(ownModule, ownScope, context);
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		this.node.resolveStatements(ownModule, ownScope, context, caller);
	}

	public override TypeDefine? getTypeDefine()
	{
		return this.node.getTypeDefine();
	}
}

namespace Ez;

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
		var searchScope = (context == null) ? ownScope : context.findScope();
		if (searchScope == null) throw new Compiler.Error($"Failed to resolve define: No owning Scope - {this.token.toError()}");

		if (searchScope is EnumScope searchEnumScope)
		{
			switch (this.token.kind)
			{
				case Token.Kind.LowerCaseWord:
				case Token.Kind.UpperCaseWord:
					this.define = searchEnumScope.findNameDefine(this.token);
					if (this.define == null) throw new Compiler.Error($"Failed to resolve Name: Can't find enum name token - {this.token.toError()}");
					break;

				default:
					throw new Compiler.Error($"Failed to resolve Name: Invalid enum name token - {this.token.toError()}");
			}
		}
		else if (searchScope is CodeScope searchCodeScope)
		{
			switch (this.token.kind)
			{
				case Token.Kind.MeKeyword:
					this.define = searchCodeScope.findMeDefine();
					if (this.define == null) throw new Compiler.Error($"Failed to resolve Name: Can't find me token - {this.token.toError()}");
					break;

				case Token.Kind.LowerCaseWord:
				case Token.Kind.UpperCaseWord:
					if (context == null)
					{
						this.define = searchCodeScope.findNameDefine(this.token, true, caller);
					}
					else
					{
						var contextName = context.findTail<Name>();
						var isGlobal = (contextName != null && contextName is TypeName);
						this.define = searchCodeScope.findNameDefine(this.token, isGlobal, caller);
					}

					if (this.define == null) throw new Compiler.Error($"Failed to resolve Name: Can't find name token - {this.token.toError()}");
					break;

				default:
					throw new Compiler.Error($"Failed to resolve Name: Invalid name token - {this.token.toError()}");
			}
		}

		if (this.define == null)
		{
			throw new Compiler.Error($"Define is null. Token {this.token.toError()}");
		}
	}

	public override bool hasMemoryAddress() { return define!.hasMemoryAddress(); }
	public override TypeName? getTypeName() { return this.define!.getTypeName(); }
	public override TypeDefine? getTypeDefine() { return this.define!.getTypeDefine(); }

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
}

// ---

public struct TypeMark
{
	public Token? pointerToken;
	public Token? optionToken;

	public TypeMark(Token? pointerToken, Token? optionToken)
	{
		this.pointerToken = pointerToken;
		this.optionToken = optionToken;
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
		this.typeName = this.typeNode.getTypeName();
	}
}

// ---

public class TypeName : Name
{
	public Token? optionToken;
	public TypeMark[]? typeMarks;
	public TypeDefine? typeDefine;
	public GenericArg[]? genericArgs;

	public TypeName(Token token, GenericArg[]? genericArgs, Token? optionToken, TypeMark[]? typeMarks) : base(token)
	{
		this.optionToken = optionToken;
		this.typeMarks = typeMarks;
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

	public override bool hasMemoryAddress() { return false; } // Override Name's virtual cause TypeNames never hold Memory.
	public override TypeName? getTypeName() { return this; }

	public bool isPointerWhenMember()
	{
		if (this.typeDefine!.isPointerWhenMember()) return true;
		return (this.typeMarks != null);
	}

	public bool isPointerWhenPassed()
	{
		if (this.typeDefine!.isPointerWhenPassed()) return true;
		return (this.typeMarks != null);
	}

	public bool isTextual()
	{
		if (this.typeDefine == Compiler.literalType_Text) return true;
		if (this.typeDefine == Compiler.literalType_C_Char && this.typeMarks != null) return true;
		return false;
	}

	public bool isNilable()
	{
		if (this.typeDefine == Compiler.literalType_C_Void) return true; // NOTE: `nil` literal sets TypeDefine as `void`.. might want to make a special `Nil` type for this in the future.
		if (this.optionToken != null || this.typeMarks != null) return true;
		return false;
	}
}

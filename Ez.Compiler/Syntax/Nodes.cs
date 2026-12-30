namespace Ez;

public abstract class Node
{
	//public Node() {}

	public virtual void injectPreResolve(Module? ownModule, CodeScope? ownScope, Node? context) { } // TODO: Remove parameters they're unsued.
	public virtual void injectPostResolve(Module? ownModule, CodeScope? ownScope, Node? context) { } // TODO: Remove parameters they're unsued.

	public abstract void resolveStructure(Module? ownModule, Scope? ownScope, Node? context);
	public abstract void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller);

	public virtual TypeName? getTypeName() { return null; }
	public virtual TypeDefine? getTypeDefine() { return null; }

	public virtual bool isTypeName() { return false; }
	public virtual bool isCompileTimeValue() { return false; }
	public virtual bool hasMemoryAddress() { return false; }
	public virtual int getPointerDepth(DefineContext context, int depth) { return depth; }

	// ---

	public T? findTail<T>() where T : Node
	{
		var t = this as T;
		if (t != null) return t;
		//if (this is T t) return t;

		if (this is Bracket { indexCall: not null } indexed) return indexed.indexCall.findTail<T>();
		if (this is Bracket bracket) return bracket.node.findTail<T>();
		if (this is Parentheses paren) return paren.node.findTail<T>();
		if (this is UnaryOperator uoper) return uoper.node.findTail<T>();
		if (this is DotOperator dotOper) return dotOper.nodeB.findTail<T>();

		return null;
	}

	// A source token that locates this node, for diagnostics. Null when the node is entirely compiler-generated.
	public Token? findSourceToken()
	{
		Token? token = null;
		if (this is Operator oper) token = oper.token;
		else if (this is Name name) token = name.token;
		else if (this is Literal literal) token = literal.token;
		else if (this is Bracket bracket) token = bracket.openToken;
		else if (this is KeyAction action) token = action.keyToken;
		else if (this is NamedDefine define) token = define.nameToken;
		else if (this is FailHandler failHandler) token = failHandler.token;
		else if (this is FaultHandler faultHandler) token = faultHandler.token;
		else if (this is UsingDefine usingDefine) token = usingDefine.keyToken;
		if (token != null && !token.Value.isGenerated()) return token;

		// Fall back to an operand that came from the source.
		Token? inner = null;
		if (this is Parentheses paren) inner = paren.node.findSourceToken();
		else if (this is BinaryOperator binary) inner = binary.nodeA.findSourceToken() ?? binary.nodeB.findSourceToken();
		else if (this is DotOperator dot) inner = dot.nodeB.findSourceToken() ?? dot.nodeA.findSourceToken();
		else if (this is UnaryOperator unary) inner = unary.node.findSourceToken();
		else if (this is Bracket call) inner = call.node.findSourceToken();
		return inner;
	}

	public Node? findMeNode()
	{
		// NOTE: Me node can NOT be a TypeName.
		//if (this is Name/* && this is not TypeName*/) return this;

		if (this is Bracket bracket) return bracket.node.findMeNode();
		if (this is Parentheses paren) return paren.node.findMeNode();
		if (this is UnaryOperator uoper) return uoper.node.findMeNode();

		if (this is DotOperator dotOper)
		{
			var x = dotOper.nodeA.findTail<TypeName>();
			// A value a type makes (`Vec3(1, 2, 3).length()`) is a receiver; the type alone is not.
			if (x != null && TakeAction.unwrapParentheses(dotOper.nodeA) is not Call) return null;
			//if (dotOper.nodeA is TypeName) return null;
			return dotOper.nodeA; // NOTE: Me of Call is Node A!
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
				if (nameKeyDefine.definition is EnumScope nameKeyEnumScope) return nameKeyEnumScope;
				if (nameKeyDefine.definition is CodeScope nameKeyCodeScope) return nameKeyCodeScope;
				if (nameKeyDefine is TypeDefine && nameKeyDefine.definition is Assignment alias) return alias.node.findScope();

				throw new Compiler.Error($"Failed to get Name define's scope: KeyDefine has no Scope - {name.token.toError()}");
			}

			// Variables and Parameters.
			var typeDefine = name.getTypeDefine();
			if (typeDefine == null) throw new Compiler.Error($"Failed to get Name define's scope: TypeDefine is null - {name.token.toError()}");
			if (typeDefine is not KeyDefine keyTypedDefine) throw new Compiler.Error($"Failed to get Name define's scope: TypeDefine is not KeyDefine - {name.token.toError()}");
			//var typeName = name.getTypeName();
			//if (typeName == null) throw new Compiler.Error($"Failed to get Name define's scope: TypeName is null - {name.token.toError()}");
			//if (typeName.define is not KeyDefine keyTypedDefine) throw new Compiler.Error($"Failed to get Name define's scope: TypeName define is not KeyDefine - {name.token.toError()}");

			if (keyTypedDefine.definition is EnumScope keyTypedEnumScope) return keyTypedEnumScope;
			if (keyTypedDefine.definition is CodeScope keyTypedCodeScope) return keyTypedCodeScope;
			if (keyTypedDefine.definition is Assignment keyTypedAssign) return keyTypedAssign.node.findScope();

			// A value whose type is a type parameter has the functions of the parameter's constraint.
			if (keyTypedDefine is GenericDefine typeParameter)
			{
				if (typeParameter.getConstraintTrait()?.definition is CodeScope traitScope) return traitScope;
				var parameterName = typeParameter.nameToken.toText();
				throw new Compiler.Error($"`{name.token.toText()}` is a `{parameterName}`, a type parameter without a trait as its constraint, so it has no members. Declare `{parameterName}` with a trait that has the function: {name.token.toError()}" + Compiler.guide("generic"));
			}

			throw new Compiler.Error($"Failed to get Name define's scope: TypeName define has no Scope - {name.token.toError()}");
		}

		if (this is KeyDefine keyDef)
		{
			if (keyDef.definition is EnumScope keyEnumScope) return keyEnumScope;
			if (keyDef.definition is CodeScope keyCodeScope) return keyCodeScope;
			if (keyDef.definition is Assignment keyDefAssign) return keyDefAssign.node.findScope();

			throw new Compiler.Error("Failed to find node scope - KeyDefine's definition is not a Scope.");
		}

		if (this is DataDefine dataDef)
		{
			var dataTypeDef = dataDef.getTypeDefine()!;
			if (dataTypeDef.definition is EnumScope typeEnumScope) return typeEnumScope;
			if (dataTypeDef.definition is CodeScope typeCodeScope) return typeCodeScope;

			throw new Compiler.Error("Failed to find node scope - TypeDefine's definition is not a Scope.");
		}

		if (this is DotOperator dotOper)
		{
			var dotTypeName = dotOper.getTypeName();
			if (!dotOper.isTypeName() && dotTypeName != null)
			{
				var dotTypeDef = dotTypeName.getTypeDefine();
				if (dotTypeDef != null && dotTypeDef is not GenericDefine)
				{
					return dotTypeDef.findScope();
				}
			}
			return dotOper.nodeB.findScope();
		}

		if (this is BinaryOperator)
		{
			var operFuncTypeDef = this.getTypeName()?.getTypeDefine() ?? this.getTypeDefine();
			if (operFuncTypeDef == null) throw new Compiler.Error("Failed to find node scope - Binary operator has no result type.");
			return operFuncTypeDef.findScope();
		}

		if (this is Call call)
		{
			var callTypeDef = call.getTypeDefine();
			if (callTypeDef == null) throw new Compiler.Error("Failed to find node scope - Call has no return TypeDefine.");
			return callTypeDef.findScope();
		}

		if (this is Bracket { indexCall: not null } indexed) { return indexed.indexCall.findScope(); }
		if (this is Bracket bracket) { return bracket.node.findScope(); }
		if (this is Parentheses paren) { return paren.node.findScope(); }
		if (this is UnaryOperator uoper) { return uoper.node.findScope(); }
		if (this is CopyAction copyAction) { return copyAction.node.findScope(); }
		if (this is TakeAction takeAction) { return takeAction.node.findScope(); }
		if (this is FailHandler failHandler) { return failHandler.node.findScope(); }
		if (this is FaultHandler faultHandler) { return faultHandler.node.findScope(); }
		if (this is TextLiteral textLiteral && textLiteral.getTypeDefine() is TypeDefine textDefine) { return textDefine.findScope(); }

		if (this is NodeHost nodeHost && nodeHost.host.definition is CodeScope hostScope) return hostScope;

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
	public Attribute[]? attributes;

	public AttributedNode(Module? ownModule, KeyDefine? ownDefine, Scope? ownScope, Attribute[]? attributes) : base(ownModule, ownDefine, ownScope)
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

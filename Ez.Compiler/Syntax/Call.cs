namespace Ez;

public class Call : Bracket
{
	public FuncDefine? funcDefine;

	private bool hasGenericContext;
	private TypeName? genericContextTypeName;
	private TypeName? genericReturnTypeName;

	public Call(Node node, Token openToken, Token closeToken, Node[]? arguments = null) : base(node, openToken, closeToken, arguments)
	{
		//this.node = node;
		//this.arguments = arguments;
	}

	//public override void resolveStructure(Module? ownModule, Scope? ownScope)
	//{
	//	if (this.arguments != null)
	//	{
	//		foreach (var argument in this.arguments)
	//		{
	//			argument.resolveStructure(ownModule, ownScope);
	//		}
	//	}

	//	// NOTE: We EXPLICITLY IGNORE calling `base.resolveStructure()` here BECAUSE calls aren't evaluated during structure resovle.
	//	// TODO: In the future we WILL need to detect if the node is a `func` lambda parameter.
	//	//
	//	// this.node.resolveStructure(ownModule, ownScope); // DONT DO!
	//	//
	//}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		base.resolveStatements(ownModule, ownScope, null, this);
		//// NOTE: Resolve arguments BEFORE name (for parameter matching).
		//if (this.arguments != null)
		//{
		//	foreach (var argument in this.arguments)
		//	{
		//		argument.resolveStatements(ownModule, ownScope, null, null);
		//	}
		//}

		//this.node.resolveStatements(ownModule, ownScope, context, this);
		//	this.resolveFuncDefine(ownModule);
		//}

		//private void resolveFuncDefine(Module? ownModule)
		//{
		// Get name from node.
		var name = this.node.findTail<Name>();
		if (name == null) throw new Compiler.Error("Failed to get FuncDefine from Call node: Node is not Name.");
		if (name.define == null) throw new Compiler.Error("Failed to get FuncDefine from Call node: Name define is null.'");

		// Assign func define.
		if (name.define is FuncDefine funcDefine)
		{
			this.funcDefine = funcDefine;
		}
		else if (name.define is KeyDefine keyDefine)
		{
			this.funcDefine = keyDefine.findFuncDefine(this, true);

			if (ownModule != null) ownModule.addUsedFuncDefine(this.funcDefine); // XXX: Should this be moved to the bottom as a "catch all"?
		}
		else if (name.define is DefDefine defDefine && defDefine.isTypeAlias)
		{
			var aliasTypeDefine = defDefine.getTypeDefine();
			if (aliasTypeDefine == null) throw new Compiler.Error($"Failed to get TypeDefine from type alias in Call: {defDefine.nameToken.toError()}");

			this.funcDefine = aliasTypeDefine.findFuncDefine(this, true);

			if (ownModule != null) ownModule.addUsedFuncDefine(this.funcDefine);
		}
		else
		{
			throw new Compiler.Error($"Failed to get FuncDefine from Call node: Func is unexpected name define - {name.define.GetType().Name}");
		}

		if (this.funcDefine == null)
		{
			throw new Compiler.Error("Failed to get FuncDefine from Defined node.");
		}

		// Handle external use flag.
		if (this.funcDefine.ownModule != ownModule)
		{
			this.funcDefine.isUsedByOtherModules = true;
		}

		// Cache concrete return TypeName once after resolution.
		this.genericReturnTypeName = this.funcDefine.getTypeName()?.substituteGenerics(this.getGenericContextTypeName());
	}

	public TypeName? getGenericContextTypeName()
	{
		if (this.hasGenericContext) return this.genericContextTypeName;

		TypeName? context = null;
		var tailName = this.node.findTail<Name>();
		if (tailName is TypeName tailTypeName && tailTypeName.genericArgs != null)
		{
			context = tailTypeName;
		}
		else
		{
			var meNode = this.node.findMeNode();
			if (meNode != null)
			{
				context = meNode.getTypeName();
			}
			else if (this.node is BinaryOperator dotOp && dotOp.token.kind == Token.Kind.DotOperator)
			{
				context = dotOp.nodeA.getTypeName();
			}
		}

		this.hasGenericContext = true;
		this.genericContextTypeName = context;

		return context;
	}

	public override bool hasMemoryAddress() { return this.funcDefine!.hasMemoryAddress(); }
	public override TypeName? getTypeName() { return this.genericReturnTypeName; }
	public override TypeDefine? getTypeDefine() { return this.genericReturnTypeName?.getTypeDefine() ?? this.funcDefine!.getTypeDefine(); }
	public override int getPointerDepth(DefineContext context, int depth)
	{
		if (this.genericReturnTypeName != null) return this.genericReturnTypeName.getPointerDepth(context, depth);
		return this.funcDefine!.getPointerDepth(context, depth); // NOTE: Override Bracket's virutal to PREVENT depth decrement!
	}
}
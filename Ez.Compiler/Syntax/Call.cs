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
			var targetKeyDefine = (keyDefine is TypeDefine td) ? (td.getTypeDefine() ?? td) : keyDefine;
			this.funcDefine = targetKeyDefine.findFuncDefine(this, true);

			if (ownModule != null) ownModule.addUsedFuncDefine(this.funcDefine); // XXX: Should this be moved to the bottom as a "catch all"?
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
		var callGenericContext = this.getGenericContextTypeName();
		this.genericReturnTypeName = this.funcDefine.getTypeName()?.substituteGenerics(callGenericContext);

		if (this.arguments != null && this.funcDefine.parameters != null)
		{
			var count = System.Math.Min(this.arguments.Length, this.funcDefine.parameters.Length);
			for (int i = 0; i < count; ++i)
			{
				var param = this.funcDefine.parameters[i];
				var paramTypeName = param.getTypeName()?.substituteGenerics(callGenericContext);
				var paramTypeDef = paramTypeName?.getTypeDefine();
				var arg = this.arguments[i];

				CopyAction.validateOwningTarget(arg, param.getEffectiveKeyKind(paramTypeDef));

				var isNilArg = arg is Literal argLit && argLit.token.kind == Token.Kind.NoneLiteral;
				if (param.isIndirectRef(paramTypeName) && !(isNilArg && paramTypeName != null && paramTypeName.hasQuestionMark()) && !arg.hasMemoryAddress())
				{
					throw new Compiler.Error($"`ref` parameter of a value type requires an addressable argument: {this.openToken.toError()}");
				}
			}
		}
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
			else if (this.node is DotOperator dotOp)
			{
				context = dotOp.nodeA.getTypeName();
			}
		}

		this.hasGenericContext = true;
		this.genericContextTypeName = context;

		return context;
	}

	public override bool hasMemoryAddress()
	{
		if (this.genericReturnTypeName != null)
		{
			return this.funcDefine!.returnDefine?.isIndirectRef(this.genericReturnTypeName) ?? false;
		}
		return this.funcDefine!.hasMemoryAddress();
	}
	public override TypeName? getTypeName() { return this.genericReturnTypeName; }
	public override TypeDefine? getTypeDefine() { return this.genericReturnTypeName?.getTypeDefine() ?? this.funcDefine!.getTypeDefine(); }
	public override int getPointerDepth(DefineContext context, int depth)
	{
		if (this.genericReturnTypeName != null)
		{
			var baseDepth = this.genericReturnTypeName.getPointerDepth(context, depth);
			var retTypeDef = this.genericReturnTypeName.getTypeDefine();
			if (retTypeDef != null && retTypeDef.isPointer(context)) return baseDepth;
			var isIndirect = this.funcDefine!.returnDefine?.isIndirectRef(this.genericReturnTypeName) ?? false;
			return baseDepth + (isIndirect ? 1 : 0);
		}
		return this.funcDefine!.getPointerDepth(context, depth); // NOTE: Override Bracket's virutal to PREVENT depth decrement!
	}
}
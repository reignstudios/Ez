namespace Ez;

public class Call : Bracket
{
	public FuncDefine? funcDefine;
	internal bool isIteratorCall;
	internal TypeDefine? baseInitOwner;
	internal bool isAspectSlotInit;
	internal bool isImplicitInitializer;

	// Set when a fault from this call leaves the function directly: the cleanup that runs first.
	internal bool propagatesFault;
	internal VarDefine[]? faultFrees;
	internal readonly System.Collections.Generic.List<(int, FreeScope)> faultExits = new();

	private bool hasGenericContext;
	private TypeName? genericContextTypeName;
	private TypeName? genericReturnTypeName;

	internal Generic[]? valueSpecialization;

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
		if (this.node is Name { isMe: true })
		{
			var scope = ownScope;
			while (scope?.owner is { } ownerNode && ownerNode is not FuncDefine && ownerNode.ownScope != scope)
				scope = ownerNode.ownScope;
			if (scope?.owner is not FuncDefine { keyToken.kind: Token.Kind.InitKeyword, ownDefine: TypeDefine owner } ||
				owner == Compiler.ezType_Memory || owner.getBaseDefine() is not TypeDefine baseType)
				throw new Compiler.Error($"`me(...)` requires a base initializer: {this.openToken.toError()}");
			this.baseInitOwner = owner;
			this.genericContextTypeName = owner.getBaseTypeName();
			this.hasGenericContext = true;
			foreach (var argument in this.arguments ?? []) argument.resolveStatements(ownModule, ownScope, null, null);
			this.funcDefine = baseType.findFuncDefine(this, true);
			if (this.funcDefine.hasAttribute<ExternAttribute>())
				throw new Compiler.Error($"An external constructor cannot initialize a base subobject: {this.openToken.toError()}");
			ownModule?.addUsedFuncDefine(this.funcDefine);
		}
		else if (!this.isImplicitInitializer) this.resolveOrdinaryCall(ownModule, ownScope);
		this.validateCall(ownModule, ownScope);
		if (!this.isAspectSlotInit && this.funcDefine != null && this.funcDefine.keyToken.kind == Token.Kind.InitKeyword &&
			this.funcDefine.ownDefine is TypeDefine constructed && constructed.isAspect())
		{
			throw new Compiler.Error($"An `aspect` can only be constructed as `me.field = Aspect(...)` inside an `entity` `init`: {this.openToken.toError()}");
		}
		TakeAction.recordResolvedCall(this);
		MutationAnalysis.recordCall(this);
	}

	private void resolveOrdinaryCall(Module? ownModule, Scope? ownScope)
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

	}

	private void validateCall(Module? ownModule, Scope? ownScope)
	{
		if (this.funcDefine == null)
		{
			throw new Compiler.Error("Failed to get FuncDefine from Defined node.");
		}

		// Handle external use flag.
		if ((this.funcDefine.keyToken.kind == Token.Kind.IterKeyword) != this.isIteratorCall)
			throw new Compiler.Error($"Iterator calls are only allowed in `for name = iterator(...)`: {this.funcDefine.nameToken.toError()}");

		if (this.funcDefine.ownModule != ownModule)
		{
			this.funcDefine.isUsedByOtherModules = true;
		}

		// Cache concrete return TypeName once after resolution.
		var callGenericContext = this.getGenericContextTypeName();
		this.genericReturnTypeName = (this.baseInitOwner == null) ?
			this.funcDefine.getTypeName()?.substituteGenerics(callGenericContext) : null;

		if (this.arguments != null && this.funcDefine.parameters != null)
		{
			var ownerBindings = callGenericContext?.usedGenerics;

			var values = new System.Collections.Generic.List<Generic>();
			for (int i = 0; i < this.funcDefine.parameters.Length; ++i)
			{
				var parameter = this.funcDefine.parameters[i];
				if (!parameter.isSpecializationParameter) continue;
				
				var argument = new Generic(this.arguments[i]);
				if (parameter.isTypeParameter)
				{
					argument.typeName = this.arguments[i].getTypeName();
					if (argument.typeName == null || argument.typeName.getTypeDefine() is GenericDefine ||
						(argument.typeName.genericArgs != null && !argument.typeName.hasConcreteGenericArgs()))
						throw new Compiler.Error($"Expected a concrete type for `{parameter.nameToken.toText()}`: {this.openToken.toError()}");
				}
				else if (argument.value == null) throw new Compiler.Error($"Expected a compile-time literal for `{parameter.nameToken.toText()}`: {this.openToken.toError()}");
				
				values.Add(argument);
			}
			
			if (values.Count != 0)
			{
				foreach (var entry in this.funcDefine.valueSpecializations)
				{
					if (entry.owner != ownerBindings) continue;
					
					int i = 0;
					var existing = entry.values;
					while (i < values.Count && UsedGenerics.argumentsMatch(existing[i], values[i])) ++i;
					if (i != values.Count) continue;
					
					this.valueSpecialization = existing;
					break;
				}
				
				if (this.valueSpecialization == null)
				{
					this.valueSpecialization = values.ToArray();
					var specialization = new FuncDefine.ValueSpecialization(ownerBindings, this.valueSpecialization);
					this.funcDefine.valueSpecializations.Add(specialization);
					Compiler.pendingFunctionSpecializations.Enqueue((this.funcDefine, specialization));
				}
			}
		}

		var functionBindings = this.valueSpecialization == null ? null : new UsedGenerics(this.valueSpecialization);
		if (functionBindings != null)
			this.genericReturnTypeName = this.genericReturnTypeName?.substituteGenerics(this.funcDefine, functionBindings);

		var returnType = this.genericReturnTypeName;
		if (returnType != null && returnType.hasConcreteGenericArgs() && returnType.getTypeDefine() is TypeDefine returnDefine)
			ownModule?.addUsedTypeDefine(returnDefine)?.findOrAddGenerics(returnType);

		if (this.arguments != null && this.funcDefine.parameters != null)
		{
			var count = System.Math.Min(this.arguments.Length, this.funcDefine.parameters.Length);
			for (int i = 0; i < count; ++i)
			{
				var param = this.funcDefine.parameters[i];
				if (param.isTypeParameter) continue;
				var paramTypeName = param.getTypeName()?.substituteGenerics(callGenericContext)?.substituteGenerics(this.funcDefine, functionBindings);
				var paramTypeDef = paramTypeName?.getTypeDefine();
				var arg = this.arguments[i];

				CopyAction.validateOwningTarget(arg, param.getEffectiveKeyKind(paramTypeDef));
				
				if (param.isIn())
				{
					var source = TakeAction.unwrapParentheses(arg);
					var sourceCall = source is DotOperator dot ? dot.implicitInitializer ?? dot.nodeB as Call : source as Call;
					
					var producesOwnership =
						sourceCall?.funcDefine is FuncDefine producer && (
							(producer.keyToken.kind == Token.Kind.InitKeyword) ||
							(producer.returnDefine?.isOut() == true)
						);
					
					var isNil = source is Literal { token.kind: Token.Kind.NoneLiteral };
					
					if (source is not (CopyAction or TakeAction) && !producesOwnership && !isNil)
					{
						var scope = ownScope as CodeScope;
						var move = TakeAction.tryImplicitTake(arg, ownModule, scope?.owner as KeyDefine, scope, this.openToken);
						if (move == null)
							throw new Compiler.Error($"An `in` argument requires `copy`, `take`, or a fresh owned value: {this.openToken.toError()}");
						this.arguments[i] = arg = move;
					}
				}

				var isNilArg =
					(arg is Literal argLit) &&
					(argLit.token.kind == Token.Kind.NoneLiteral);
				
				if (param.isIndirectRef(paramTypeName) && !(
						isNilArg &&
						paramTypeName != null &&
						paramTypeName.hasQuestionMark()
					) &&
					!arg.hasMemoryAddress())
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
		if (tailName is TypeName tailTypeName && tailTypeName.getTypeName() is { genericArgs: not null } expandedType)
		{
			context = expandedType;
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
	public override TypeDefine? getTypeDefine() { return this.baseInitOwner == null ? this.genericReturnTypeName?.getTypeDefine() ?? this.funcDefine!.getTypeDefine() : null; }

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

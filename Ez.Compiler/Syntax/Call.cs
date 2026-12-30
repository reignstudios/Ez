namespace Ez;

public class Call : Bracket
{
	// Set on the call a swizzle of a computed value becomes: the value, which every argument reads and which is computed once.
	internal Node? heldNode;

	public FuncDefine? funcDefine;
	internal bool isIteratorCall;
	// `me.base(args)` and `me(args)` inside an `init`: the type whose `init` holds the call.
	// The first calls a constructor of the base type, the second another constructor of the same type.
	internal TypeDefine? baseInitOwner;
	internal bool isBaseCall; // Set by the parser for `me.base(args)`.
	internal bool isDelegatingInit; // `me(args)`: runs another `init` of the same type on the same storage.
	internal bool isAspectSlotInit;
	internal bool isImplicitInitializer;

	// Set when a fault from this call leaves the function directly: the cleanup that runs first.
	internal bool propagatesFault;
	internal VarDefine[]? faultFrees;
	internal readonly System.Collections.Generic.List<(int, FreeScope)> faultExits = new();

	// Set by the binding, argument or return that takes ownership of this call's result.
	internal bool ownerConsumed;
	private bool ownerRecorded;
	internal static readonly System.Collections.Generic.List<Call> ownerResults = new();

	// The parameter of the last overload rejected only because its borrowed argument is a temporary.
	internal ParamDefine? temporaryArgumentParameter;

	// The reason the last overload was rejected for mixing array (`[]`) and instance (`*`) pointers.
	internal string? pointerKindError;

	// The operands of a text `+` chain, when this call makes its result. See `BinaryOperator.concatCall`.
	internal Node[]? concatOperands;

	// The module whose access rights apply to this call.
	internal Module? accessModule;

	// True when the call returns a fresh owner: a constructor of an owning type, or an `out` return.
	internal bool producesOwner()
	{
		if (this.funcDefine == null || this.baseInitOwner != null || this.isAspectSlotInit) return false;
		if (this.funcDefine.keyToken.kind == Token.Kind.InitKeyword)
		{
			if (this.funcDefine.ownDefine is not TypeDefine owner) return false;
			var type = owner.getTypeDefine() ?? owner;
			return type.isOwningModifierAllowed() && !type.hasAttribute<CAttribute>();
		}
		return this.funcDefine.returnDefine != null && this.funcDefine.returnDefine.isOut() &&
			this.funcDefine.returnDefine.movesOwner(this.genericReturnTypeName);
	}

	// True when the result may refer to storage an argument lent: a reference, a raw pointer, or a value that carries one.
	private bool returnsBorrow()
	{
		var returnDefine = this.funcDefine?.returnDefine;
		if (returnDefine == null || this.funcDefine!.keyToken.kind == Token.Kind.InitKeyword) return false;
		var typeName = this.getTypeName() ?? returnDefine.getTypeName();
		if (typeName == null) return false;
		if (typeName.isWeak()) return false;
		if (typeName.hasPointerMarks()) return true;
		if (!returnDefine.isOut() && returnDefine.isIndirectRef(typeName)) return true;
		// A heap instance cannot hold a reference to a temporary, so a reference to one is safe to return.
		return FreeScope.carriesBorrow(typeName);
	}

	// Marks the call that produces the value of `node` as owned by its destination.
	internal static void markOwnerConsumed(Node? node)
	{
		if (node == null) return;
		node = TakeAction.unwrapParentheses(node);
		if (node is FailHandler failHandler)
		{
			markOwnerConsumed(failHandler.node);
			if (failHandler.handler != null && !FailHandler.isExit(failHandler.handler)) markOwnerConsumed(failHandler.handler);
		}
		else if (node is FaultHandler faultHandler)
		{
			markOwnerConsumed(faultHandler.node);
			if (faultHandler.handler != null && !FailHandler.isExit(faultHandler.handler)) markOwnerConsumed(faultHandler.handler);
		}
		else if (node is BinaryOperator { token.kind: Token.Kind.NilHandlerOperator } fallback)
		{
			markOwnerConsumed(fallback.nodeA);
			markOwnerConsumed(fallback.nodeB);
		}
		else if (node is DotOperator dot)
		{
			if (dot.implicitInitializer != null) dot.implicitInitializer.ownerConsumed = true;
			else markOwnerConsumed(dot.nodeB);
		}
		else if (node is Call call)
		{
			call.ownerConsumed = true;
		}
		else if (node is BinaryOperator { concatCall: not null } concat)
		{
			concat.concatCall.ownerConsumed = true;
		}
	}

	internal bool producesOwnerResult => this.producesOwner();

	internal static bool isOwningKind(Token.Kind kind)
	{
		return kind == Token.Kind.VarKeyword || kind == Token.Kind.OutKeyword || kind == Token.Kind.InKeyword;
	}

	// Every fresh owner must have been given to an owning binding; nothing else would destroy it.
	internal static void validateOwnerResults()
	{
		foreach (var call in ownerResults)
		{
			if (call.ownerConsumed) continue;
			var function = call.funcDefine!;
			var name = function.nameToken.toText();
			if (function.keyToken.kind == Token.Kind.InitKeyword && function.ownDefine != null) name = function.ownDefine.nameToken.toText();
			throw new Compiler.Error($"The owned result of `{name}` must be assigned to an owning binding (`var`, `out`, an `in` argument, or an `out` return): {call.openToken.toError()}");
		}
		ownerResults.Clear();
	}

	private bool hasGenericContext;
	private TypeName? genericContextTypeName;
	private TypeName? genericReturnTypeName;

	internal Generic[]? valueSpecialization;

	public Call(Node node, Token openToken, Token closeToken, Node[]? arguments = null) : base(node, openToken, closeToken, arguments)
	{
		//this.node = node;
		//this.arguments = arguments;
		if (NameIndex.uses != null) NameIndex.noteCall(this); // `ez define` takes the function a call resolved to.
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
			if (scope?.owner is not FuncDefine { keyToken.kind: Token.Kind.InitKeyword, ownDefine: TypeDefine owner } enclosingInit)
			{
				if (this.isBaseCall) throw new Compiler.Error($"`me.base(...)` is only valid inside an `init`: {this.openToken.toError()}" + Compiler.guide("construction"));
				throw new Compiler.Error($"`me(...)` is only valid inside an `init`, where it calls another `init` of the same type: {this.openToken.toError()}" + Compiler.guide("construction"));
			}
			if (this.arguments != null)
			{
				for (int i = 0; i < this.arguments.Length; ++i)
				{
					this.arguments[i].resolveStatements(ownModule, ownScope, null, null);

					// A shader module named as an argument is handed over as its record, as in any call.
					var shaderValue = Module.tryShaderValue(this.arguments[i]);
					if (shaderValue != null)
					{
						shaderValue.resolveStructure(ownModule, ownScope, null);
						shaderValue.resolveStatements(ownModule, ownScope, null, null);
						this.arguments[i] = shaderValue;
					}
				}
			}
			if (this.isBaseCall)
			{
				if (owner == Compiler.ezType_Memory || owner.getBaseDefine() is not TypeDefine baseType)
					throw new Compiler.Error($"`me.base(...)` requires a base type with an `init`: {this.openToken.toError()}" + Compiler.guide("construction"));
				this.baseInitOwner = owner;
				this.genericContextTypeName = owner.getBaseTypeName();
				this.hasGenericContext = true;
				var baseInit = baseType.tryFindInit(this);
				if (baseInit == null)
					throw new Compiler.Error($"`me.base(...)`: the base of `{owner.nameToken.toText()}` has no `init` that takes these arguments: {this.openToken.toError()}" + Compiler.guide("construction"));
				this.funcDefine = baseInit;
				if (this.funcDefine.hasAttribute<CAttribute>())
					throw new Compiler.Error($"An external constructor cannot initialize a base subobject: {this.openToken.toError()}");
			}
			else
			{
				var sibling = owner.tryFindInit(this);
				if (sibling == null || sibling == enclosingInit)
				{
					// The form this replaced: `me(args)` used to call the base constructor.
					if (owner != Compiler.ezType_Memory && owner.getBaseDefine() is TypeDefine oldBase && oldBase.tryFindInit(this) != null)
						throw new Compiler.Error($"`me(...)` calls another `init` of `{owner.nameToken.toText()}`, and none matches; to call the base constructor write `me.base(...)`: {this.openToken.toError()}" + Compiler.guide("construction"));
					if (sibling == enclosingInit)
						throw new Compiler.Error($"`me(...)` calls the `init` it is written in: {this.openToken.toError()}" + Compiler.guide("construction"));
					throw new Compiler.Error($"`me(...)` calls another `init` of `{owner.nameToken.toText()}`, and none matches these arguments: {this.openToken.toError()}" + Compiler.guide("construction"));
				}
				if (owner.isMemory())
					throw new Compiler.Error($"A `memory` type cannot call another of its own `init`s with `me(...)` yet; its storage comes from `me.base(size)`: {this.openToken.toError()}" + Compiler.guide("memory"));
				this.baseInitOwner = owner;
				this.isDelegatingInit = true;
				enclosingInit.delegates = true;
				// The receiver is `me` itself, so the call has the context any call on `me` has.
				this.node.resolveStatements(ownModule, ownScope, null, null);
				this.genericContextTypeName = this.node.getTypeName();
				this.hasGenericContext = true;
				this.funcDefine = sibling;
			}
			ownModule?.addUsedFuncDefine(this.funcDefine);
		}
		else if (!this.isImplicitInitializer) this.resolveOrdinaryCall(ownModule, ownScope);
		this.validateCall(ownModule, ownScope);
		if (!this.isAspectSlotInit && this.baseInitOwner == null && this.funcDefine != null && this.funcDefine.keyToken.kind == Token.Kind.InitKeyword &&
			this.funcDefine.ownDefine is TypeDefine constructed && (constructed.isAspect() || (constructed.isPiece() && constructed.isAspectHost())))
		{
			if (!constructed.isAspect())
				throw new Compiler.Error($"`{constructed.nameToken.toText()}` holds aspects, so its storage must be able to find it again: it is built where it stays, as `me.field = {constructed.nameToken.toText()}(...)` inside the `init` of the type that holds it: {this.openToken.toError()}");
			throw new Compiler.Error($"An `aspect` can only be constructed as `me.field = Aspect(...)` inside the `init` of the `entity` or `object` that holds it: {this.openToken.toError()}" + Compiler.guide("aspect"));
		}
		if (!this.ownerRecorded && this.openToken.line >= 0 && this.producesOwner())
		{
			this.ownerRecorded = true;
			ownerResults.Add(this);
		}
		this.accessModule = AccessAnalysis.userModule(ownModule, ownScope);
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
			var savedAccess = ExtensionAccess.enter(ownScope, this.node);
			try
			{
				this.funcDefine = targetKeyDefine.findFuncDefine(this, true);
			}
			finally
			{
				ExtensionAccess.leave(savedAccess);
			}

			if (ownModule != null) ownModule.addUsedFuncDefine(this.funcDefine); // XXX: Should this be moved to the bottom as a "catch all"?
		}
		else
		{
			throw new Compiler.Error($"Failed to get FuncDefine from Call node: Func is unexpected name define - {name.define.GetType().Name}");
		}

	}

	internal bool hasExpandedArguments; // `arguments` holds the type arguments the call left out.

	private void validateCall(Module? ownModule, Scope? ownScope)
	{
		if (this.funcDefine == null)
		{
			throw new Compiler.Error("Failed to get FuncDefine from Defined node.");
		}

		// The type arguments the call leaves out (`shape <T Shape>`) take their places.
		if (!this.hasExpandedArguments && this.funcDefine.hasInferredParameters())
		{
			var expanded = this.funcDefine.expandArguments(this.arguments);
			if (expanded == null) throw new Compiler.Error($"The arguments do not fit `{this.funcDefine.nameToken.toText()}`: {this.openToken.toError()}");
			this.arguments = expanded;
			this.hasExpandedArguments = true;
		}

		if (this.funcDefine.requirements != null) this.funcDefine.validateRequirements(this.getGenericContextTypeName(), this.openToken);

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
					parameter.typeParameter?.validateArgument(argument, this.funcDefine, this.openToken);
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
		// A member read through a returned pointer needs the type's layout in this module.
		else if (returnType != null && returnType.hasPointerMarks() && returnType.genericArgs == null &&
			returnType.getTypeDefine() is TypeDefine pointee && pointee is not GenericDefine && (pointee.getTypeDefine() ?? pointee) is not GenericDefine)
			ownModule?.addUsedTypeDefine(pointee.getTypeDefine() ?? pointee);

		// A value returned by a function of another module is held here, which needs the type's layout in this module.
		var plainReturn = this.funcDefine.returnDefine?.getTypeName();
		if (plainReturn != null && plainReturn.genericArgs == null && !plainReturn.hasPointerMarks() &&
			plainReturn.getTypeDefine() is TypeDefine held && held is not GenericDefine && (held.getTypeDefine() ?? held) is not GenericDefine &&
			(held.getTypeDefine() ?? held).definition is CodeScope && !(held.getTypeDefine() ?? held).isGeneric())
			ownModule?.addUsedTypeDefine(held.getTypeDefine() ?? held);

		if (this.arguments != null && this.funcDefine.parameters != null)
		{
			var count = System.Math.Min(this.arguments.Length, this.funcDefine.getFixedParameterCount());

			// Variadic arguments have no binding, so they cannot take ownership.
			// A `@noFormat` function takes its texts as written: a format would be made of run-time text.
			if (this.funcDefine.hasAttribute<NoFormatAttribute>())
			{
				foreach (var argument in this.arguments)
				{
					if (TakeAction.unwrapParentheses(argument) is BinaryOperator { isFormattedText: true })
						throw new Compiler.Error($"`{this.funcDefine.nameToken.toText()}` takes its text arguments as written (`@noFormat`), and this literal has backticks around a value; write it as `p\"...\"`, or `r\"...\"` to turn off its escapes too: {this.openToken.toError()}");
				}
			}

			for (int i = count; i < this.arguments.Length; ++i)
			{
				CopyAction.validateOwningTarget(this.arguments[i], Token.Kind.None);

				// A new text in a variadic position is lent: a temporary holds it until the call returns.
				if (BinaryOperator.isFreshText(this.arguments[i]))
				{
					if (this.returnsBorrow())
						throw new Compiler.Error($"Cannot pass a new `Text` to `{this.funcDefine.nameToken.toText()}`, which returns a borrow that could refer to it; assign the text to a `var` first: {this.openToken.toError()}" + Compiler.guide("Text"));
					markOwnerConsumed(this.arguments[i]);
					BinaryOperator.useTextFinalizer(ownModule);
				}
			}

			for (int i = 0; i < count; ++i)
			{
				var param = this.funcDefine.parameters[i];
				if (param.isTypeParameter) continue;
				var paramTypeName = param.getTypeName()?.substituteGenerics(callGenericContext)?.substituteGenerics(this.funcDefine, functionBindings);
				var paramTypeDef = paramTypeName?.getTypeDefine();
				var arg = this.arguments[i];
				if (this.openToken.line >= 0 && !this.isImplicitInitializer)
				{
					arg = AutoInit.convert(arg, paramTypeName, ownModule, ownScope, this.openToken);
					this.arguments[i] = arg;
				}

				CopyAction.validateOwningTarget(arg, param.getEffectiveKeyKind(paramTypeDef));

				// A C string parameter reads the characters of a lent text in the same way.
				var isCharacters = paramTypeDef == Compiler.cType_Char && paramTypeName!.pointerTokens is { Length: 1 } && paramTypeName.isConst();
				if (((param.isIndirectRef(paramTypeName) && BinaryOperator.isPlainText(paramTypeName)) || isCharacters) && BinaryOperator.isFreshText(arg))
				{
					// The temporary that owns a lent text is dropped when the call returns, so nothing borrowed may come back.
					if (this.returnsBorrow())
						throw new Compiler.Error($"Cannot pass a new `Text` to `{this.funcDefine.nameToken.toText()}`, which returns a borrow that could refer to it; assign the text to a `var` first: {this.openToken.toError()}" + Compiler.guide("Text"));
					markOwnerConsumed(arg);
					BinaryOperator.useTextFinalizer(ownModule);
				}

				if (param.movesOwner(paramTypeName))
				{
					markOwnerConsumed(arg);
					var source = TakeAction.unwrapParentheses(arg);
					var sourceCall = source is DotOperator dot ? dot.implicitInitializer ?? dot.nodeB as Call : source as Call;
					
					var producesOwnership =
						sourceCall?.funcDefine is FuncDefine producer && (
							(producer.keyToken.kind == Token.Kind.InitKeyword) ||
							(producer.returnDefine?.isOut() == true)
						);
					
					var isNil = source is Literal { token.kind: Token.Kind.NoneLiteral };

					// A `+` chain or a formatted literal is a new text: the parameter takes it over.
					if (source is BinaryOperator && BinaryOperator.isPlainText(paramTypeName) && BinaryOperator.isFreshText(source))
						producesOwnership = true;
					
					if (source is not (CopyAction or TakeAction) && !producesOwnership && !isNil)
					{
						var scope = ownScope as CodeScope;
						// A value of an `@autoCopy` type that keeps its owner is copied; a binding that can hand its owner over is moved.
						var copied = AutoCopy.wrap(arg, paramTypeName, ownModule, ownScope, this.openToken, true);
						if (copied != arg)
						{
							this.arguments[i] = arg = copied;
						}
						else
						{
							var move = TakeAction.tryImplicitTake(arg, ownModule, scope?.owner as KeyDefine, scope, this.openToken);
							if (move == null)
								throw new Compiler.Error($"An `in` argument requires `copy`, `take`, or a fresh owned value: {this.openToken.toError()}" + Compiler.guide("copy"));
							this.arguments[i] = arg = move;
						}
					}
				}

				if (this.openToken.line >= 0 && paramTypeName != null)
				{
					TypeName.validateConst(paramTypeName, arg, param.bindsToSource(paramTypeName), this.openToken);
					AccessAnalysis.validateArgument(this, i, param, paramTypeName, arg, AccessAnalysis.userModule(ownModule, ownScope));
				}

				var isNilArg =
					(arg is Literal argLit) &&
					(argLit.token.kind == Token.Kind.NoneLiteral);
				
				if (param.isIndirectRef(paramTypeName) && !(
						isNilArg &&
						paramTypeName != null &&
						paramTypeName.hasQuestionMark()
					) &&
					!arg.hasMemoryAddress() &&
					!(BinaryOperator.isPlainText(paramTypeName) && BinaryOperator.isFreshText(arg)))
				{
					throw new Compiler.Error($"`ref` parameter of a value type requires an addressable argument: {this.openToken.toError()}" + Compiler.guide("ref"));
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

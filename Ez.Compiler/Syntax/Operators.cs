namespace Ez;

public abstract class Operator : Node
{
	public Token token;

	public Operator(Token token) : base()
	{
		this.token = token;
	}
}

// ---

public class UnaryOperator : Operator
{
	public override bool isCompileTimeValue() { return this.node.isCompileTimeValue(); }
	public Node node;

	public FuncDefine? funcDefine; // Operator Overloading

	public UnaryOperator(Token token, Node node) : base(token)
	{
		this.node = node;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		//this.node.resolveStructure(ownModule, ownScope, null);
	}
	
	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		this.node.resolveStatements(ownModule, ownScope, null, caller);

		var isMathOp = false;
		switch (this.token.kind)
		{
			case Token.Kind.MinusOperator:
				isMathOp = true;
				break;
		}

		if (isMathOp)
		{
			var nodeTypeDef = this.node.getTypeDefine()?.getTypeDefine(); // HACK TODO: Make `getActualTypeDefine()` to find aliased type.
			if (nodeTypeDef == null) throw new Compiler.Error($"Failed to resolve operator: Node has no type definition - {token.toError()}");
			if (nodeTypeDef is GenericDefine) return;

			if (!nodeTypeDef.isNumeric)
			{
				if (this.isCompileTimeValue())
					throw new Compiler.Error($"Compile-time arithmetic requires numeric operands: {this.token.toError()}");
				// Look for operator functions on this type or its base types.
				FuncDefine? operDefine = null;
				var searchTypeDef = nodeTypeDef;
				while (searchTypeDef != null && operDefine == null)
				{
					if (searchTypeDef.definition is CodeScope nodeScope)
					{
						operDefine = nodeScope.findUniaryOperatorFunDefine(this.token, nodeTypeDef);
					}
					searchTypeDef = searchTypeDef.getBaseDefine();
				}

				if (operDefine == null || operDefine.returnDefine == null) throw new Compiler.Error($"No matching operator with a return value - {token.toError()}");

				this.funcDefine = operDefine;
				ownModule!.addUsedFuncDefine(this.funcDefine);
				if (operDefine.ownModule != ownModule) operDefine.isUsedByOtherModules = true;
			}
		}
	}

	public override TypeName? getTypeName()
	{
		if (this.funcDefine != null)
		{
			return this.funcDefine.getTypeName()?.substituteGenerics(this.node.getTypeName());
		}

		return this.node.getTypeName();
	}

	public override TypeDefine? getTypeDefine()
	{
		if (this.funcDefine != null)
		{
			return this.funcDefine.getTypeDefine();
		}

		return this.node.getTypeDefine();
	}

	public override bool isTypeName() { return false; }
	public override bool hasMemoryAddress() { return false; }

	public override int getPointerDepth(DefineContext context, int depth)
	{
		if (this.funcDefine != null)
		{
			return this.funcDefine.getPointerDepth(context, depth);
		}

		var nodeDepth = this.node.getPointerDepth(context, depth);
		if (this.node is Name uniName && uniName.define is DataDefine uniData && uniData.isIndirectRef())
		{
			return nodeDepth - 1;
		}
		return nodeDepth;
	}
}

// ---

public class DotOperator : Operator
{
	public Node nodeA;
	public Node nodeB;

	private TypeName? resolvedTypeName;
	internal Call? implicitInitializer;
	internal int? memoryLayoutValue;
	internal TypeName? memoryLayoutType;

	internal bool queriesMemorySize()
	{
		var nodeBName = (Name)this.nodeB;
		var nodeBTokenText = nodeBName.token.toText();
		return nodeBTokenText == Token.source_memSize.text;
	}

	private bool isMemoryLayoutQuery()
	{
		if (this.nodeA.isTypeName() && this.nodeB is Name nodeBName and not TypeName)
		{
			var nodeBTokenText = nodeBName.token.toText();
			return
				nodeBTokenText == Token.source_memSize.text ||
				nodeBTokenText == Token.source_memAlignment.text;
		}
		return false;
	}

	public override bool isCompileTimeValue() => this.memoryLayoutValue != null ||
		this.nodeB is Name { define: VarDefine variable } && variable.isDef();

	public DotOperator(Token token, Node nodeA, Node nodeB) : base(token)
	{
		this.nodeA = nodeA;
		this.nodeB = nodeB;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		this.nodeA.resolveStructure(ownModule, ownScope, null);
		if (this.isMemoryLayoutQuery()) return;
		this.nodeB.resolveStructure(ownModule, null, this.nodeA);

		if (this.nodeB is TypeName nodeBTypeName)
		{
			this.resolvedTypeName = this.nodeA.isTypeName()
				? nodeBTypeName.substituteGenerics(this.nodeA.getTypeName())
				: nodeBTypeName;
		}
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		this.nodeA.resolveStatements(ownModule, ownScope, null, caller);
		
		if (this.isMemoryLayoutQuery() && this.nodeA.getTypeName() is TypeName layoutType)
		{
			this.memoryLayoutType = layoutType;
			if (layoutType.getTypeDefine() is not GenericDefine && (layoutType.genericArgs == null || layoutType.hasConcreteGenericArgs()))
			{
				var layout = MemoryLayout.resolve(layoutType);
				this.memoryLayoutValue = this.queriesMemorySize() ? layout.size : layout.alignment;
			}
			this.resolvedTypeName = Compiler.ezType_Count!.getTypeName();
			return;
		}
		
		this.nodeB.resolveStatements(ownModule, null, this.nodeA, caller);
		if (this.nodeB is Name member and not TypeName)
			AccessAnalysis.validateRead(member.define, AccessAnalysis.userModule(ownModule, ownScope), member.token);
		
		if (caller == null && this.nodeB is Name { define: FuncDefine { isInitializerDefine: true } function } && this.nodeA.isTypeName())
		{
			var target = new DotOperator(this.token, this.nodeA, this.nodeB);
			var initializer = new Call(target, Token.OpenParameter, Token.CloseParameter)
			{
				funcDefine = function,
				isImplicitInitializer = true
			};
			initializer.resolveStatements(ownModule, ownScope, null, null);
			this.implicitInitializer = initializer;
			this.resolvedTypeName = initializer.getTypeName();
			return;
		}
		
		this.resolvedTypeName = this.nodeB.getTypeName()?.substituteGenerics(this.nodeA.getTypeName());
	}

	public override TypeName? getTypeName()
	{
		return this.resolvedTypeName;
	}

	public override TypeDefine? getTypeDefine()
	{
		return this.resolvedTypeName?.getTypeDefine() ?? this.nodeB.getTypeDefine();
	}

	public override bool isTypeName()
	{
		return this.nodeB.isTypeName();
	}

	public override bool hasMemoryAddress()
	{
		if (this.memoryLayoutType != null) return false;
		if (this.implicitInitializer != null) return this.implicitInitializer.hasMemoryAddress();
		return this.nodeB.hasMemoryAddress();
	}

	public override int getPointerDepth(DefineContext context, int depth)
	{
		if (this.resolvedTypeName != null)
		{
			var baseDepth = this.resolvedTypeName.getPointerDepth(context, depth);
			if (this.nodeB is Name { define: VarDefine { flexibleArrayToken: not null } }) return baseDepth + 1;
			
			var resolvedTypeDef = this.resolvedTypeName.getTypeDefine();
			if (resolvedTypeDef != null && resolvedTypeDef.isPointer(context)) return baseDepth;
			
			if (this.nodeB is Name nodeBName && nodeBName.define is DataDefine nodeBData && nodeBData.isIndirectRef(this.resolvedTypeName))
			{
				return baseDepth + 1;
			}
			return baseDepth;
		}
		return this.nodeB.getPointerDepth(context, depth);
	}
}

// ---

internal enum PreviousDrop
{
	None, // Not an assignment that replaces an owner.
	Never, // The target is unset on every path here.
	Always, // The target is set on every path here.
	IfSet // The target is set on some paths only; it starts as nil and is tested.
}

public class BinaryOperator : Operator
{
	private static bool isCastAggregate(TypeDefine? type)
	{
		return type != null && !type.isNumeric && !type.hasAttribute<ExternAttribute>() &&
			(type.isStruct() || type.isUnion());
	}

	public Node nodeA;
	public Node nodeB;

	public FuncDefine? funcDefine; // Operator Overloading

	// For `=` on an owning local: whether the value it replaces is dropped. Set by the ownership analysis.
	internal PreviousDrop previousDrop;

	public BinaryOperator(Token token, Node nodeA, Node nodeB) : base(token)
	{
		this.nodeA = nodeA;
		this.nodeB = nodeB;
	}

	public override bool isCompileTimeValue()
	{
		switch (this.token.kind)
		{
			case Token.Kind.EqualOperator:
			case Token.Kind.PlusEqualOperator:
			case Token.Kind.MinusEqualOperator:
			case Token.Kind.MultiplyEqualOperator:
			case Token.Kind.DivideEqualOperator:
			case Token.Kind.ModuloEqualOperator:
				return false;
		}
		return this.nodeA.isCompileTimeValue() && this.nodeB.isCompileTimeValue();
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		//this.nodeA.resolveStructure(ownModule, ownScope, null);
		//this.nodeB.resolveStructure(ownModule, ownScope, null);
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		this.nodeA.resolveStatements(ownModule, ownScope, null, caller);
		var slotInit = this.findAspectSlotInit(ownScope);
		if (slotInit != null) slotInit.isAspectSlotInit = true;
		this.nodeB.resolveStatements(ownModule, ownScope, null, caller);
		if (slotInit != null && slotInit.funcDefine?.ownDefine is TypeDefine slotType && slotType.isAspect())
		{
			var slotField = this.nodeA.findTail<Name>()?.define as VarDefine;
			var fieldType = slotField?.getTypeDefine();
			fieldType = fieldType?.getTypeDefine() ?? fieldType;
			if (slotField == null || !slotField.isMember() || fieldType != slotType || this.nodeA.getTypeName()?.isWeak() == true)
				throw new Compiler.Error($"An `aspect` can only be constructed into a field of its own type: {this.token.toError()}");
		}
		if (this.token.kind == Token.Kind.CastOperator)
		{
			var source = this.nodeA.getTypeDefine();
			var target = this.nodeB.getTypeDefine();
			if (source != null && target != null && source != target && target.isSameOrDerivedFrom(source))
				throw new Compiler.Error($"Inheritance downcasts are not supported: {this.token.toError()}");
			var sourceType = this.nodeA.getTypeName();
			var targetType = this.nodeB.getTypeName();
			source = source?.getTypeDefine();
			target = target?.getTypeDefine();
			if (this.token.line >= 0 && targetType != null && !targetType.isConst() && isConstTarget(this.nodeA) &&
				target is not GenericDefine && (targetType.hasPointerMarks() || target?.isPointerWhenMember() == true) &&
				TakeAction.unwrapParentheses(this.nodeA) is not Literal &&
				ownScope?.isUnsafeCode() != true)
			{
				throw new Compiler.Error($"A cast that drops `const` is only allowed in `@unsafe` code; mark the enclosing function `@unsafe`: {this.token.toError()}");
			}
			if (sourceType != null && targetType != null && !AsAttribute.allows(sourceType, targetType))
			{
				var sourcePointer = sourceType.getPointerDepth(DefineContext.Function, 0) > 0;
				var targetPointer = targetType.getPointerDepth(DefineContext.Function, 0) > 0;
				if ((!sourcePointer && isCastAggregate(source)) || (!targetPointer && isCastAggregate(target)))
					throw new Compiler.Error($"Cannot cast an aggregate value with `::` without a matching `@as` conversion: {this.token.toError()}");
				if ((sourcePointer && !targetPointer && target?.hasAttribute<DecimalAttribute>() == true) ||
					(targetPointer && !sourcePointer && source?.hasAttribute<DecimalAttribute>() == true))
					throw new Compiler.Error($"Cannot cast directly between a pointer and a decimal value: {this.token.toError()}");
			}
			return;
		}

		if (this.token.kind == Token.Kind.NilHandlerOperator)
		{
			var leftType = this.nodeA.getTypeName();
			if (leftType == null || !(leftType.isOptional() || leftType.isWeak() || isBoolType(leftType)))
				throw new Compiler.Error($"`??` needs a `Bool`, optional or weak value on its left: {this.token.toError()}");
			if (isBoolType(leftType) && !FailHandler.isExit(this.nodeB) && !isBoolType(this.nodeB.getTypeName()))
				throw new Compiler.Error($"`??` on a `Bool` needs a `Bool` fallback or a path-ending statement: {this.token.toError()}");
			return;
		}

		if (this.token.kind == Token.Kind.EqualOperator && this.token.line >= 0)
		{
			var value = TakeAction.unwrapParentheses(this.nodeB);
			while (value is FailHandler || value is FaultHandler)
			{
				if (value is FailHandler failHandler) value = TakeAction.unwrapParentheses(failHandler.node);
				else value = TakeAction.unwrapParentheses(((FaultHandler)value).node);
			}
			if (value is DotOperator memberAccess) value = memberAccess.nodeB;
			if (value is Call { baseInitOwner: null, funcDefine: { keyToken.kind: Token.Kind.FuncKeyword, returnDefine: null } callee })
				throw new Compiler.Error($"`{callee.nameToken.toText()}` does not return a value: {this.token.toError()}");
		}

		var operatorKind = this.token.kind;
		switch (operatorKind)
		{
			case Token.Kind.PlusEqualOperator: operatorKind = Token.Kind.PlusOperator; break;
			case Token.Kind.MinusEqualOperator: operatorKind = Token.Kind.MinusOperator; break;
			case Token.Kind.MultiplyEqualOperator: operatorKind = Token.Kind.MultiplyOperator; break;
			case Token.Kind.DivideEqualOperator: operatorKind = Token.Kind.DivideOperator; break;
		}

		var rebound = findRebound(this.nodeA);
		if (rebound != null && this.token.line >= 0)
		{
			var boundName = rebound.nameToken.toText();
			if (operatorKind != this.token.kind || this.token.kind == Token.Kind.ModuloEqualOperator)
				throw new Compiler.Error($"`{boundName}` is a `ref` of a value type, which holds an address; to change the value it refers to, write `{boundName}[] {this.token.toText()} ...`: {this.token.toError()}");

			if (this.token.kind == Token.Kind.EqualOperator)
			{
				var isNil = TakeAction.unwrapParentheses(this.nodeB) is Literal { token.kind: Token.Kind.NoneLiteral };
				if (!isNil && !this.nodeB.hasMemoryAddress())
					throw new Compiler.Error($"`=` re-aims the `ref` `{boundName}`, so the right side must be a variable, field or element; to assign the value it refers to, write `{boundName}[] = ...`: {this.token.toError()}");
				validateRebindLifetime(rebound, this.nodeB, this.token);
				recordBorrowSource(rebound, this.nodeB);
				if (AccessAnalysis.refersToLiteral(this.nodeB)) rebound.refersToLiteral = true;

				// The binding now may refer to a place its module cannot write.
				var blocked = AccessAnalysis.findBlocked(this.nodeB, AccessAnalysis.userModule(ownModule, ownScope));
				if (blocked != null && rebound.readOnlySource == null && this.nodeA.getTypeName()?.isConst() != true) rebound.readOnlySource = blocked;
			}
		}

		if (operatorKind != this.token.kind && this.token.line >= 0 && isConstTarget(this.nodeA))
		{
			throw new Compiler.Error($"Cannot assign to a `const` binding: {this.token.toError()}");
		}

		if (this.token.kind is Token.Kind.EqualOperator or Token.Kind.PlusEqualOperator or Token.Kind.MinusEqualOperator or
			Token.Kind.MultiplyEqualOperator or Token.Kind.DivideEqualOperator or Token.Kind.ModuloEqualOperator)
		{
			if (rebound == null) AccessAnalysis.validateWrite(this.nodeA, AccessAnalysis.userModule(ownModule, ownScope), this.token);
		}

		var isMathOp = false;
		switch (operatorKind)
		{
			case Token.Kind.PlusOperator:
			case Token.Kind.MinusOperator:
			case Token.Kind.MultiplyOperator:
			case Token.Kind.DivideOperator:
				isMathOp = true;
				break;
		}

		if (isMathOp)
		{
			var nodeATypeDef = this.nodeA.getTypeDefine()?.getTypeDefine(); // HACK TODO: Make `getActualTypeDefine()` to find aliased type.
			if (nodeATypeDef == null) throw new Compiler.Error($"Node A has no type definition - {token.toError()}");

			var nodeBTypeDef = this.nodeB.getTypeDefine()?.getTypeDefine(); // HACK TODO: Make `getActualTypeDefine()` to find aliased type.
			if (nodeBTypeDef == null) throw new Compiler.Error($"Node B has no type definition - {token.toError()}");

			if (nodeATypeDef is GenericDefine) return;
			if (nodeATypeDef.isNumeric)
			{
				if (!nodeBTypeDef.isNumeric && nodeBTypeDef is not GenericDefine)
					throw new Compiler.Error($"No matching operator with a return value - {token.toError()}");
			}
			else
			{
				if (this.isCompileTimeValue())
					throw new Compiler.Error($"Compile-time arithmetic requires numeric operands: {this.token.toError()}");
				// Look for operator functions on this type or its base types.
				FuncDefine? operDefine = null;
				var searchTypeDef = nodeATypeDef;
				while (searchTypeDef != null && operDefine == null)
				{
					if (searchTypeDef.definition is CodeScope nodeAScope)
					{
						operDefine = nodeAScope.findOperatorFuncDefine(operatorKind, nodeATypeDef, nodeBTypeDef, this.nodeA.getTypeName());
					}
					searchTypeDef = searchTypeDef.getBaseDefine();
				}

				if (operDefine == null || operDefine.returnDefine == null) throw new Compiler.Error($"No matching operator with a return value - {token.toError()}");

				this.funcDefine = operDefine;
				ownModule!.addUsedFuncDefine(this.funcDefine);
				if (operDefine.ownModule != ownModule) operDefine.isUsedByOtherModules = true;
			}
		}
		else
		{
			if (this.token.kind == Token.Kind.EqualOperator)
			{
				if (this.token.line >= 0 && this.nodeA.getTypeName() is TypeName assignmentType)
				{
					DataDefine.validateNilAssignment(assignmentType, this.nodeB, this.token);
					DecimalLiteral.validateConversion(this.nodeB, assignmentType, this.token);
					TypeName.validatePointerKinds(assignmentType, this.nodeB, this.token);
					var assignedData = this.nodeA.findTail<Name>()?.define as DataDefine;
					var assignBinds = assignedData != null && this.nodeA is Name && assignedData.bindsToSource(assignmentType);
					TypeName.validateConst(assignmentType, this.nodeB, assignBinds, this.token);
				}
				if (this.token.line >= 0 &&
					TakeAction.unwrapParentheses(this.nodeB) is not Literal { token.kind: Token.Kind.NoneLiteral } &&
					this.nodeA.getTypeName() is TypeName target && this.nodeB.getTypeName() is TypeName source)
				{
					var owner = target.findGenericOwner() ?? source.findGenericOwner();
					owner?.recordGenericAssignment(target, source, this.token);
				}
				if (this.token.line >= 0 && isConstAssignment(this.nodeA))
				{
					throw new Compiler.Error($"Cannot assign to a `const` binding: {this.token.toError()}");
				}

				if (this.token.line >= 0) FreeScope.validateRefEscape(this.nodeA, this.nodeB, ownScope, this.token);

				if (this.nodeA.findTail<Name>()?.define is GenericDefine { valueType: not null })
				{
					throw new Compiler.Error($"Cannot assign to a generic `def` parameter: {this.token.toError()}");
				}

				if (this.nodeA.findTail<Name>()?.define is DataDefine targetData)
				{
					// `r[] = value` assigns the value a `ref` points at, which is an owner's storage.
					var targetKind = targetData.getEffectiveKeyKind();
					if (TakeAction.unwrapParentheses(this.nodeA) is Bracket { isValueOf: true }) targetKind = Token.Kind.VarKeyword;
					CopyAction.validateOwningTarget(this.nodeB, targetKind);
					if (Call.isOwningKind(targetKind) && this.nodeA.getTypeName()?.isWeak() != true)
						Call.markOwnerConsumed(this.nodeB);

					// TODO: Make divide up this giant if condition logic!
					if (this.token.line >= 0 && !targetData.hasAttribute<UnsafeAttribute>() &&
						this.nodeA.getTypeName() is TypeName owningType && !owningType.isWeak() && !owningType.hasPointerMarks() &&
						owningType.getTypeDefine() is TypeDefine ownerType && (
							ownerType.getTypeDefine() ?? ownerType).isOwningModifierAllowed() &&
							targetKind is Token.Kind.VarKeyword or Token.Kind.OutKeyword or Token.Kind.InKeyword && (
								TakeAction.unwrapParentheses(this.nodeB) is DotOperator ||
								this.nodeA is DotOperator
							) &&
							TakeAction.tryImplicitTake(this.nodeB, ownModule, (ownScope as CodeScope)?.owner as KeyDefine, ownScope as CodeScope, this.token) is TakeAction move
						)
					{
						this.nodeB = move;
					}

					if (targetData is VarDefine targetVar)
					{
						if (targetVar.isDef())
						{
							throw new Compiler.Error($"Cannot assign to `def` constant: {this.token.toError()}");
						}

						if (this.token.line >= 0 && !targetVar.isCompilerGenerated && targetVar.isMember() && targetVar.isAspect() &&
							!this.isAspectConstruction(ownScope))
						{
							throw new Compiler.Error($"Cannot overwrite an `entity`'s owned `aspect` member directly; mutate its fields instead: {this.token.toError()}");
						}
					}
				}
			}

			// TODO: Check for condition operators (<, >, <=, >=, !=, ==) and assignment operator (=) are matching types.
		}
	}

	// `me.field = Aspect(args)` inside an `init`: the aspect is built in its slot.
	private bool isAspectConstruction(Scope? ownScope)
	{
		var call = this.findAspectSlotInit(ownScope);
		return call != null && call.funcDefine?.ownDefine is TypeDefine constructed && constructed.isAspect();
	}

	// The call in `me.field = Call(args)` (optionally with `!?`) directly inside an `entity` `init`.
	private Call? findAspectSlotInit(Scope? ownScope)
	{
		if (this.token.kind != Token.Kind.EqualOperator) return null;
		if (this.nodeA is not DotOperator { nodeA: Name { isMe: true } }) return null;

		var value = TakeAction.unwrapParentheses(this.nodeB);
		if (value is FailHandler failHandler) value = TakeAction.unwrapParentheses(failHandler.node);
		if (value is not Call call) return null;

		var scope = ownScope;
		while (scope?.owner is { } ownerNode && ownerNode is not FuncDefine && ownerNode.ownScope != scope)
			scope = ownerNode.ownScope;
		if (scope?.owner is not FuncDefine { keyToken.kind: Token.Kind.InitKeyword, ownDefine: TypeDefine owner } || !owner.isEntity()) return null;
		return call;
	}

	// `const` protects content, not the binding: a `const` pointer can be rebound unless it is reached through `const` storage.
	private static bool isConstAssignment(Node target)
	{
		target = TakeAction.unwrapParentheses(target);
		if (findRebound(target) is DataDefine and not ParamDefine { isSpecializationParameter: true }) return false; // Re-aimed, not written.
		var type = target.getTypeName();
		if (type == null || !type.isConst() || !type.hasPointerMarks()) return isConstTarget(target);
		if (target.findTail<Name>()?.define is ParamDefine { isSpecializationParameter: true }) return true;
		if (target is DotOperator dot) return isConstTarget(dot.nodeA);
		if (target is Bracket bracket) return isConstTarget(bracket.node);
		return false;
	}

	// The `ref` of an inline type that `=` re-aims when `target` names it, or null. A `ref` holds an address in every category.
	internal static DataDefine? findRebound(Node target)
	{
		target = TakeAction.unwrapParentheses(target);
		if (target is not Name { isMe: false } name || name is TypeName) return null;
		if (name.define is not DataDefine data || data.nameToken.kind == Token.Kind.MeKeyword) return null;
		if (data is VarDefine variable && !variable.isLocal()) return null;
		if (data is ReturnDefine) return null;
		return data.isIndirectRef(name.getTypeName()) ? data : null;
	}

	// A `ref` re-aimed at a local of an inner scope would outlive what it refers to.
	// The local or parameter whose own storage `place` is part of (`a`, `a.b.c` through inline fields), or null.
	internal static DataDefine? findStorageRoot(Node place)
	{
		Node root = TakeAction.unwrapParentheses(place);
		while (root is DotOperator dot)
		{
			// A member reached through a reference is storage that the local does not hold. So is what a `ref` field refers to.
			if (dot.nodeB is Name { define: DataDefine member } && member.isRef()) return null;
			var ownerType = dot.nodeA.getTypeName();
			var ownerDefine = ownerType?.getTypeDefine();
			ownerDefine = ownerDefine?.getTypeDefine() ?? ownerDefine;
			if (ownerType == null || ownerType.isWeak() || ownerType.hasPointerMarks() || ownerDefine == null || ownerDefine.isPointerWhenMember()) return null;
			root = TakeAction.unwrapParentheses(dot.nodeA);
		}
		if (root is not Name { isMe: false, define: DataDefine data } name || name is TypeName) return null;
		if (data is VarDefine variable && !variable.isLocal()) return null;
		if (data is ReturnDefine) return null;
		if (data.isIndirectRef(data.getTypeName())) return null; // Another borrow: it refers to storage further out.
		return data;
	}

	// A `ref` of an inline type bound to an owner's storage dangles once that owner is moved or freed.
	internal static void recordBorrowSource(DataDefine borrow, Node source)
	{
		var root = findStorageRoot(source);
		if (root == null) return;
		if (borrow.borrowSources == null) borrow.borrowSources = new System.Collections.Generic.List<DataDefine>();
		if (!borrow.borrowSources.Contains(root)) borrow.borrowSources.Add(root);
	}

	private static void validateRebindLifetime(DataDefine rebound, Node source, Token token)
	{
		if (findStorageRoot(source) is not VarDefine local) return;

		var targetScope = rebound.ownScope;
		if (rebound is ParamDefine) return; // Checked by the scope walk below only for locals.
		for (var scope = targetScope; scope != null; scope = scope.owner?.ownScope)
		{
			if (scope == local.ownScope) return;
			if (scope.owner is FuncDefine) break;
		}
		throw new Compiler.Error($"`{rebound.nameToken.toText()}` would outlive `{local.nameToken.toText()}`, which is declared in an inner scope: {token.toError()}");
	}

	internal static bool isConstTarget(Node node)
	{
		node = TakeAction.unwrapParentheses(node);
		if (node.getTypeName()?.isConst() == true) return true;
		if (node.findTail<Name>()?.define is ParamDefine { isSpecializationParameter: true }) return true;
		if (node is DotOperator dot) return isConstTarget(dot.nodeA);
		if (node is Bracket { indexCall: not null } indexed) return isConstTarget(indexed.node); // An index operator reaches into its receiver.
		if (node is Bracket and not Call) return isConstTarget(((Bracket)node).node); // So does a raw index.
		return false;
	}

	public override TypeName? getTypeName()
	{
		if (this.funcDefine != null)
		{
			return this.funcDefine.getTypeName()?.substituteGenerics(this.nodeA.getTypeName());
		}

		if (this.token.kind == Token.Kind.CastOperator) return this.nodeB.getTypeName();
		if (this.token.kind == Token.Kind.NilHandlerOperator)
		{
			var sideType = this.nilHandlerSide().getTypeName();
			// `a ?? <exit>` continues only with a value, so the result is no longer optional.
			if (sideType != null && sideType.hasQuestionMark() && FailHandler.isExit(this.nodeB))
			{
				var required = new TypeName(sideType.token, sideType.genericArgs, sideType.pointerTokens, null, sideType.qualifierTokens);
				required.define = sideType.define;
				required.typeDefine = sideType.typeDefine;
				required.usedGenerics = sideType.usedGenerics;
				return required;
			}
			return sideType;
		}
		return this.isBooleanResult() ? Compiler.ezType_Bool?.getTypeName() : this.getArithmeticType() ?? this.nodeA.getTypeName();
	}

	public override TypeDefine? getTypeDefine()
	{
		if (this.funcDefine != null)
		{
			return this.funcDefine.getTypeDefine();
		}

		if (this.token.kind == Token.Kind.CastOperator) return this.nodeB.getTypeDefine();
		if (this.token.kind == Token.Kind.NilHandlerOperator) return this.nilHandlerSide().getTypeDefine();
		return this.isBooleanResult() ? Compiler.ezType_Bool : this.getArithmeticType()?.getTypeDefine() ?? this.nodeA.getTypeDefine();
	}

	private TypeName? getArithmeticType()
	{
		if (this.token.kind is not (Token.Kind.PlusOperator or Token.Kind.MinusOperator or
			Token.Kind.MultiplyOperator or Token.Kind.DivideOperator or Token.Kind.ModuloOperator or
			Token.Kind.BitAndOperator or Token.Kind.BitOrOperator)) return null;
		
		var left = this.nodeA.getTypeName();
		var right = this.nodeB.getTypeName();
		if (left == null || right == null || left.hasDecorations() || right.hasDecorations()) return null;
		
		var leftType = left.getTypeDefine()?.getTypeDefine();
		var rightType = right.getTypeDefine()?.getTypeDefine();
		if (leftType?.isNumeric != true || rightType?.isNumeric != true) return null;

		var leftInteger = leftType.getAttribute<IntegerAttribute>();
		var rightInteger = rightType.getAttribute<IntegerAttribute>();
		var leftSize = MemoryLayout.resolve(left).size;
		var rightSize = MemoryLayout.resolve(right).size;
		if (leftInteger == null) return rightInteger != null || leftSize >= rightSize ? left : right;
		if (rightInteger == null) return right;

		// Narrow integer operands undergo C integer promotion before arithmetic.
		if (leftSize < 4)
		{
			left = Compiler.ezType_Int32!.getTypeName()!;
			leftSize = 4;
		}
		
		if (rightSize < 4)
		{
			right = Compiler.ezType_Int32!.getTypeName()!;
			rightSize = 4;
		}
		
		if (leftSize != rightSize) return leftSize > rightSize ? left : right;
		var leftUnsigned = left.getTypeDefine()?.getTypeDefine()?.getAttribute<IntegerAttribute>()?.signed == false;
		var rightUnsigned = right.getTypeDefine()?.getTypeDefine()?.getAttribute<IntegerAttribute>()?.signed == false;
		return !leftUnsigned && rightUnsigned ? right : left;
	}

	// `a ?? b` has the type of its fallback; a `nil` fallback keeps the type of the left side.
	private Node nilHandlerSide()
	{
		if (TakeAction.unwrapParentheses(this.nodeB) is Literal { token.kind: Token.Kind.NoneLiteral }) return this.nodeA;
		if (FailHandler.isExit(this.nodeB)) return this.nodeA;
		return this.nodeB;
	}

	internal static bool isBoolType(TypeName? type)
	{
		if (type == null || type.isOptional() || type.isWeak() || type.hasPointerMarks()) return false;
		var define = type.getTypeDefine();
		define = define?.getTypeDefine() ?? define;
		return define != null && define == Compiler.ezType_Bool?.getTypeDefine();
	}

	private bool isBooleanResult()
	{
		return this.token.kind is Token.Kind.AndKeyword or Token.Kind.OrKeyword or
			Token.Kind.IsEqualOperator or Token.Kind.NotEqualOperator or Token.Kind.LessThanOperator or
			Token.Kind.LessThanOrEqualOperator or Token.Kind.GreaterThanOperator or Token.Kind.GreaterThanOrEqualOperator;
	}

	public override bool isTypeName() { return false; }

	public override bool hasMemoryAddress()
	{
		// `a ?? b` selects one of two existing values.
		if (this.token.kind == Token.Kind.NilHandlerOperator) return this.nodeA.hasMemoryAddress() && (FailHandler.isExit(this.nodeB) || this.nodeB.hasMemoryAddress());
		return false;
	}

	public override int getPointerDepth(DefineContext context, int depth)
	{
		if (this.funcDefine != null)
			return this.funcDefine.getPointerDepth(context, depth);

		if (this.token.kind == Token.Kind.CastOperator)
			return this.nodeB.getPointerDepth(context, depth);
		
		var nodeADepth = this.nodeA.getPointerDepth(context, depth);
		if (this.nodeA is Name nameA && nameA.define is DataDefine dataA && dataA.isIndirectRef())
		{
			return nodeADepth - 1;
		}
		return nodeADepth;
	}
}

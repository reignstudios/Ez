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

	public DotOperator(Token token, Node nodeA, Node nodeB) : base(token)
	{
		this.nodeA = nodeA;
		this.nodeB = nodeB;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		this.nodeA.resolveStructure(ownModule, ownScope, null);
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
		this.nodeB.resolveStatements(ownModule, null, this.nodeA, caller);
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

public class BinaryOperator : Operator
{
	public Node nodeA;
	public Node nodeB;

	public FuncDefine? funcDefine; // Operator Overloading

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
		this.nodeB.resolveStatements(ownModule, ownScope, null, caller);

		var operatorKind = this.token.kind;
		switch (operatorKind)
		{
			case Token.Kind.PlusEqualOperator: operatorKind = Token.Kind.PlusOperator; break;
			case Token.Kind.MinusEqualOperator: operatorKind = Token.Kind.MinusOperator; break;
			case Token.Kind.MultiplyEqualOperator: operatorKind = Token.Kind.MultiplyOperator; break;
			case Token.Kind.DivideEqualOperator: operatorKind = Token.Kind.DivideOperator; break;
		}

		if (operatorKind != this.token.kind && this.token.line >= 0 && isConstTarget(this.nodeA))
		{
			throw new Compiler.Error($"Cannot assign to a `const` binding: {this.token.toError()}");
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

			if (nodeATypeDef is GenericDefine || nodeBTypeDef is GenericDefine) return;
			if (nodeATypeDef.isNumeric)
			{
				if (!nodeBTypeDef.isNumeric) throw new Compiler.Error($"No matching operator with a return value - {token.toError()}");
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
					DataDefine.validateNilAssignment(assignmentType, this.nodeB, this.token);
				if (this.token.line >= 0 &&
					TakeAction.unwrapParentheses(this.nodeB) is not Literal { token.kind: Token.Kind.NoneLiteral } &&
					this.nodeA.getTypeName() is TypeName target && this.nodeB.getTypeName() is TypeName source)
				{
					var owner = target.findGenericOwner() ?? source.findGenericOwner();
					owner?.recordGenericAssignment(target, source, this.token);
				}
				if (this.token.line >= 0 && isConstTarget(this.nodeA))
				{
					throw new Compiler.Error($"Cannot assign to a `const` binding: {this.token.toError()}");
				}

				if (this.nodeA.findTail<Name>()?.define is GenericDefine { valueType: not null })
				{
					throw new Compiler.Error($"Cannot assign to a generic `def` parameter: {this.token.toError()}");
				}

				if (this.nodeA.findTail<Name>()?.define is DataDefine targetData)
				{
					CopyAction.validateOwningTarget(this.nodeB, targetData.getEffectiveKeyKind());

					// TODO: Make divide up this giant if condition logic!
					if (this.token.line >= 0 && !targetData.hasAttribute<UnsafeAttribute>() &&
						this.nodeA.getTypeName() is TypeName owningType && !owningType.isWeak() && !owningType.hasPointerMarks() &&
						owningType.getTypeDefine() is TypeDefine ownerType && (
							ownerType.getTypeDefine() ?? ownerType).isOwningModifierAllowed() &&
							targetData.getEffectiveKeyKind() is Token.Kind.VarKeyword or Token.Kind.OutKeyword or Token.Kind.InKeyword && (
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

						if (this.token.line >= 0 && !targetVar.isCompilerGenerated && targetVar.isMember() && targetVar.isAspect())
						{
							throw new Compiler.Error($"Cannot overwrite an `entity`'s owned `aspect` member directly; mutate its fields instead: {this.token.toError()}");
						}
					}
				}
			}

			// TODO: Check for condition operators (<, >, <=, >=, !=, ==) and assignment operator (=) are matching types.
		}
	}

	private static bool isConstTarget(Node node)
	{
		node = TakeAction.unwrapParentheses(node);
		if (node.getTypeName()?.isConst() == true) return true;
		if (node.findTail<Name>()?.define is ParamDefine { isSpecializationParameter: true }) return true;
		if (node is DotOperator dot) return isConstTarget(dot.nodeA);
		return false;
	}

	public override TypeName? getTypeName()
	{
		if (this.funcDefine != null)
		{
			return this.funcDefine.getTypeName()?.substituteGenerics(this.nodeA.getTypeName());
		}

		return this.isBooleanResult() ? Compiler.ezType_Bool?.getTypeName() : this.nodeA.getTypeName();
	}

	public override TypeDefine? getTypeDefine()
	{
		if (this.funcDefine != null)
		{
			return this.funcDefine.getTypeDefine();
		}

		return this.isBooleanResult() ? Compiler.ezType_Bool : this.nodeA.getTypeDefine();
	}

	private bool isBooleanResult()
	{
		return this.token.kind is Token.Kind.AndKeyword or Token.Kind.OrKeyword or
			Token.Kind.IsEqualOperator or Token.Kind.NotEqualOperator or Token.Kind.LessThanOperator or
			Token.Kind.LessThanOrEqualOperator or Token.Kind.GreaterThanOperator or Token.Kind.GreaterThanOrEqualOperator;
	}

	public override bool isTypeName() { return false; }
	public override bool hasMemoryAddress() { return false; }

	public override int getPointerDepth(DefineContext context, int depth)
	{
		if (this.funcDefine != null)
		{
			return this.funcDefine.getPointerDepth(context, depth);
		}

		var nodeADepth = this.nodeA.getPointerDepth(context, depth);
		if (this.nodeA is Name nameA && nameA.define is DataDefine dataA && dataA.isIndirectRef())
		{
			return nodeADepth - 1;
		}
		return nodeADepth;
	}
}

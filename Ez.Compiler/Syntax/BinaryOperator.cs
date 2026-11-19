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

			if (!nodeTypeDef.isNumeric)
			{
				// Look for operator functions.
				var nodeScope = nodeTypeDef.definition as CodeScope;
				if (nodeScope != null)
				{
					var operDefine = nodeScope.findUniaryOperatorFunDefine(this.token, nodeTypeDef);
					if (operDefine == null) throw new Compiler.Error($"Failed to find operator function: Define is null - {token.toError()}");
					if (operDefine is not FuncDefine) throw new Compiler.Error($"Failed to find operator function: Define isn't function - {token.toError()}");

					this.funcDefine = operDefine;
					ownModule!.addUsedFuncDefine(this.funcDefine);
				}
			}
		}
	}

	public override TypeName? getTypeName()
	{
		if (this.funcDefine != null)
		{
			return this.funcDefine.getTypeName();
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

		return this.node.getPointerDepth(context, depth);
	}
}

// ---

//public class DotOperator : Node
//{
//	public Token token;
//	public Node nodeA;
//	public Node nodeB;

//	public DotOperator(Token token, Node nodeA, Node nodeB) : base()
//	{
//		this.token = token;
//		this.nodeA = nodeA;
//		this.nodeB = nodeB;
//	}

//	public override void resolveStructure(Module? ownModule, Scope? ownScope, TypeName? context) { } // TODO
//	public override void resolveStatements(Module? ownModule, Scope? ownScope, Name? context, Call? caller) { } // TODO
//}

// ---

public class BinaryOperator : Operator
{
	public Node nodeA;
	public Node nodeB;

	public FuncDefine? funcDefine; // Operator Overloading
	private TypeName? resolvedTypeName; // Generics.

	public BinaryOperator(Token token, Node nodeA, Node nodeB) : base(token)
	{
		this.nodeA = nodeA;
		this.nodeB = nodeB;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		//this.nodeA.resolveStructure(ownModule, ownScope);

		if (this.token.kind != Token.Kind.DotOperator)
		{
			//this.nodeB.resolveStructure(ownModule, ownScope);
		}
		else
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
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		this.nodeA.resolveStatements(ownModule, ownScope, null, caller);

		if (this.token.kind != Token.Kind.DotOperator)
		{
			this.nodeB.resolveStatements(ownModule, ownScope, null, caller);

			var isMathOp = false;
			switch (this.token.kind)
			{
				case Token.Kind.PlusOperator:
				case Token.Kind.MinusOperator:
				case Token.Kind.MultiplyOperator:
				case Token.Kind.DivideOperator:

				//case Token.Kind.PlusEqualOperator:
				//case Token.Kind.MinusEqualOperator:
				//case Token.Kind.MultiplyEqualOperator:
				//case Token.Kind.DivideEqualOperator:
					isMathOp = true;
					break;
			}

			if (isMathOp)
			{
				var nodeATypeDef = this.nodeA.getTypeDefine()!.getTypeDefine(); // HACK TODO: Make `getActualTypeDefine()` to find aliased type.
				if (nodeATypeDef == null) throw new Compiler.Error($"Node A has no type definition - {token.toError()}");
				
				var nodeBTypeDef = this.nodeB.getTypeDefine()!.getTypeDefine(); // HACK TODO: Make `getActualTypeDefine()` to find aliased type.
				if (nodeBTypeDef == null) throw new Compiler.Error($"Node B has no type definition - {token.toError()}");
				
				if (nodeATypeDef.isNumeric)
				{
					if (!nodeBTypeDef.isNumeric) throw new Compiler.Error($"Node A is numeric but B is not - {token.toError()}");
				}
				else
				{
					// Look for operator functions.
					var nodeAScope = nodeATypeDef.definition as CodeScope;
					if (nodeAScope != null)
					{
						var operDefine = nodeAScope.findOperatorFuncDefine(this.token, nodeATypeDef, nodeBTypeDef);
						if (operDefine == null) throw new Compiler.Error($"Define is null - {token.toError()}");
						if (operDefine is not FuncDefine) throw new Compiler.Error($"Define isn't function - {token.toError()}");

						this.funcDefine = operDefine;
						ownModule!.addUsedFuncDefine(this.funcDefine);
					}
				}
			}
			else
			{
				// TODO: Check for condition operators (<, >, <=, >=, !=, ==) and assignment operator (=) are matching types.
			}
		}
		else
		{
			//var nameA = this.nodeA.findContext<Name>();
			////var nameA = TypeName.fromAssignment(this.nodeA);
			//if (nameA == null) throw new Compiler.Error($"Operator NodeA is not Name: {this.token.toError()}");

			//var nameAScope = nameA.getDefineScope();
			//if (nameAScope == null) throw new Compiler.Error("Failed to resolve statement: NameA has no Scope");

			this.nodeB.resolveStatements(ownModule, null, this.nodeA, caller);
			this.resolvedTypeName = this.nodeB.getTypeName()?.substituteGenerics(this.nodeA.getTypeName());
		}
	}

	public override TypeName? getTypeName()
	{
		if (this.token.kind == Token.Kind.DotOperator)
		{
			return this.resolvedTypeName; // HACK: Assume the return type is that of the Node B in operation.
		}

		if (this.funcDefine != null)
		{
			return this.funcDefine.getTypeName();
		}

		return this.nodeA.getTypeName(); // HACK: Assume the return type is that of the Node A in dot operation.
	}

	public override TypeDefine? getTypeDefine()
	{
		if (this.token.kind == Token.Kind.DotOperator)
		{
			return this.getTypeName()?.getTypeDefine() ?? this.nodeB.getTypeDefine(); // HACK: Assume the return type is that of the Node B in operation.
		}

		if (this.funcDefine != null)
		{
			return this.funcDefine.getTypeDefine();
		}

		return this.nodeA.getTypeDefine(); // HACK: Assume the return type is that of the Node A in dot operation.
	}

	public override bool isTypeName()
	{
		if (this.token.kind == Token.Kind.DotOperator)
		{
			return this.nodeB.isTypeName();
		}

		return false;
	}

	public override bool hasMemoryAddress()
	{
		if (this.token.kind == Token.Kind.DotOperator)
		{
			return this.nodeB.hasMemoryAddress();
		}

		return false;
	}

	public override int getPointerDepth(DefineContext context, int depth)
	{
		if (this.token.kind == Token.Kind.DotOperator)
		{
			var resolvedTypeName = this.getTypeName();
			if (resolvedTypeName != null)
			{
				return resolvedTypeName.getPointerDepth(context, depth);
			}
			return this.nodeB.getPointerDepth(context, depth);
		}

		if (this.funcDefine != null)
		{
			return this.funcDefine.getPointerDepth(context, depth);
		}

		return this.nodeA.getPointerDepth(context, depth);
	}
}

// ---

public class DotOperator : BinaryOperator
{
	public DotOperator(Token token, Node nodeA, Node nodeB) : base(token, nodeA, nodeB)
	{
	}
}

using Ez;

public class FreeAction : KeyAction
{
	public Node node;
	internal Call? call;
	internal bool clearsBinding;

	// The operand's type is a generic parameter: what is dropped, if anything, is decided for each specialization.
	internal bool isSpecialized;

	// Set on the member drops of a `_kill` destructor, which destroy at once instead of deferring to a free scope.
	internal bool usesKill;

	// Set on a compiler-generated member drop: the type that declares the field, which may be a generic base.
	internal TypeDefine? memberOwner;

	public FreeAction(
		Module? ownModule,
		KeyDefine? ownDefine,
		CodeScope? ownScope,
		Token keyToken,
		Node node
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		keyToken
	)
	{
		this.node = node;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		this.node.resolveStructure(ownModule, ownScope, null);
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		TakeAction.validateOwnershipOperand(this.node, this.keyToken);
		this.node.resolveStatements(ownModule, ownScope, null, caller);
		AccessAnalysis.validateWrite(this.node, AccessAnalysis.userModule(ownModule, ownScope), this.keyToken, "`free`");

		var nodeTypeName = this.node.getTypeName();
		var nodeTypeDef = this.node.getTypeDefine();
		if (nodeTypeDef == null) throw new Compiler.Error("Free action's node has no TypeDefine" + Compiler.guide("free"));

		var actualTypeDef = nodeTypeDef.getTypeDefine() ?? nodeTypeDef;
		if (nodeTypeName != null && nodeTypeName.isWeak())
		{
			throw new Compiler.Error($"`free` cannot be used on weak `!` bindings: {this.keyToken.toError()}" + Compiler.guide("free"));
		}

		if (actualTypeDef is GenericDefine { valueType: null } && nodeTypeName != null && !nodeTypeName.hasPointerMarks())
		{
			if (CopyAction.findEnclosingGenericType(this.ownDefine) is TypeDefine genericOwner)
			{
				this.isSpecialized = true;
				genericOwner.registerGenericFreeAction(this);
				return;
			}
			if (this.memberOwner != null && this.ownDefine?.ownDefine is TypeDefine derived)
			{
				// A field inherited from a generic base by a type that is not generic itself.
				this.isSpecialized = true;
				derived.validateGenericFreeAction(this, null);
				return;
			}
		}

		if (actualTypeDef.freeFuncDefine == null || actualTypeDef.isAspect())
		{
			throw new Compiler.Error($"`free` is only valid on `object`, `entity`, or `tuple` instances: {this.keyToken.toError()}" + Compiler.guide("free"));
		}

		var target = TakeAction.unwrapParentheses(this.node);
		var bindingName = target is DotOperator dot ? dot.nodeB as Name : target as Name;
		var binding = bindingName?.define as DataDefine;

		// A borrow of a trait may refer to an `object`, which its owner destroys. Only a trait of `Entity` says otherwise.
		if (this.keyToken.line >= 0 && actualTypeDef.isTrait() && actualTypeDef.isOwningHeapType() &&
			target is Name { define: ParamDefine borrowed } && !borrowed.isIn())
		{
			var traitName = actualTypeDef.nameToken.toText();
			throw new Compiler.Error($"`free` on a borrowed binding of the trait `{traitName}`: it may refer to an `object`, which its owner destroys. Take it as an `in` parameter, or declare the trait for entities (`trait {traitName} Entity`): {this.keyToken.toError()}" + Compiler.guide("free"));
		}
		// A parameter that is not `in` borrows: the caller's owner destroys the instance.
		if (this.keyToken.line >= 0 && !actualTypeDef.isTrait() && !actualTypeDef.isEntity() && actualTypeDef.isOwningModifierAllowed() &&
			target is Name { define: ParamDefine lent } && !lent.isIn() && !lent.isOut())
		{
			var lentName = lent.nameToken.toText();
			throw new Compiler.Error($"`free` on the borrowed parameter `{lentName}`: its owner destroys it. Take it as `in {lentName} {actualTypeDef.nameToken.toText()}` to own it here: {this.keyToken.toError()}" + Compiler.guide("free"));
		}
		this.clearsBinding = nodeTypeName?.isOptional() == true && binding != null && actualTypeDef.isOwningModifierAllowed();
		if (this.keyToken.line >= 0 && actualTypeDef.isOwningModifierAllowed() &&
			binding is VarDefine variable && (variable.isGlobal() || variable.isMember()) && !this.clearsBinding &&
			!(variable.isMember() && variable.hasAttribute<UnsafeAttribute>())) // An `@unsafe` field is destroyed by hand.
		{
			throw new Compiler.Error($"`free` on an owning field or global requires an optional (`?`) binding: {this.keyToken.toError()}" + Compiler.guide("free"));
		}
		if (target is Name targetName &&
			targetName is not TypeName &&
			!targetName.isMe &&
			targetName.define is DataDefine targetData &&
			targetData.isLocal() &&
			targetData.meToken == null)
		{
			if (actualTypeDef.isOwningModifierAllowed())
			{
				if (!targetData.isOut() && !targetData.isIn())
				{
					throw new Compiler.Error($"`free` on a local `{actualTypeDef.keyToken.toText()}` binding is only valid on `out` locals or `in` parameters (not `{targetData.keyToken.toText()}`): {this.keyToken.toError()}" + Compiler.guide("free"));
				}
			}
		}

		this.call = new Call(
			new DotOperator(
				Token.DotOperator,
				this.node,
				actualTypeDef.freeFuncDefine.nameNode
			),
			Token.OpenParameter,
			Token.CloseParameter
		);

		this.call.resolveStatements(ownModule, ownScope, this.node, caller);
	}
}

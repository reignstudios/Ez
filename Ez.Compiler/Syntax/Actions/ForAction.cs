using Ez;

public class ForAction : KeyAction
{
	public Node? condition;
	public LocalScope definition;
	internal Call? iteratorCall;
	internal VarDefine? binding;

	public ForAction(
		Module? ownModule,
		KeyDefine? ownDefine,
		CodeScope? ownScope,
		Token keyToken,
		Node? condition,
		LocalScope definition
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		keyToken
	)
	{
		this.condition = condition;
		this.definition = definition;
		definition.owner = this;
	}

	public override void injectPreResolve(Module? ownModule, CodeScope? ownScope, Node? context)
	{
		this.definition.injectPreResolve(ownModule, ownScope);
		//base.injectPreResolve(ownModule, ownScope, context);
	}

	public override void injectPostResolve(Module? ownModule, CodeScope? ownScope, Node? context)
	{
		this.definition.injectPostResolve(ownModule, ownScope);
		//base.injectPostResolve(ownModule, ownScope, context);
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		this.condition?.resolveStructure(ownModule, ownScope, null);
		this.definition.resolveStructure(ownModule, ownScope);
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		this.condition?.resolveStatements(ownModule, ownScope, null, caller);
		if (this.iteratorCall == null && this.binding == null && this.condition is not BinaryOperator { token.kind: Token.Kind.EqualOperator }) BoolRules.validateCondition(this.condition, this.keyToken);
		if (this.iteratorCall != null)
		{
			var byRef = this.iteratorCall.funcDefine?.returnDefine?.isRef() == true;
			this.binding!.setIteratorBindingType(this.iteratorCall.getTypeName()!, byRef);
			// Items yielded by reference from an inline collection are part of the collection.
			var receiver = this.iteratorCall.node.findMeNode();
			if (byRef && receiver != null && this.iteratorCall.funcDefine?.ownDefine is TypeDefine collection && !collection.isPointerWhenMember())
				this.binding.readOnlySource = AccessAnalysis.findBlocked(receiver, AccessAnalysis.userModule(ownModule, ownScope));
		}
		this.definition.resolveStatements(ownModule, ownScope);
	}
}

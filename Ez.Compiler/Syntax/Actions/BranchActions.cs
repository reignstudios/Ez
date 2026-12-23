using Ez;

public abstract class BranchAction : KeyAction
{
	public Node? condition;
	public LocalScope definition;

	public BranchAction(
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
		BoolRules.validateCondition(this.condition, this.keyToken);
		this.definition.resolveStatements(ownModule, ownScope);
	}
}

public class IfAction : BranchAction
{
	public IfAction(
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
		keyToken,
		condition,
		definition
	)
	{ }
}

public class ElseAction : BranchAction
{
	public ElseAction(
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
		keyToken,
		condition,
		definition
	)
	{ }
}
using System;

namespace Ez;

// ---

public abstract class KeyAction : ScopedNode
{
	public Token keyToken;

	public KeyAction(
		Module? ownModule,
		KeyDefine? ownDefine,
		CodeScope? ownScope,
		Token keyToken
	) : base(
		ownModule,
		ownDefine,
		ownScope
	) {
		this.keyToken = keyToken;
	}
}

// ---

public class BreakAction : KeyAction
{
	public BreakAction(
		Module? ownModule,
		KeyDefine? ownDefine,
		CodeScope? ownScope,
		Token keyToken
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		keyToken
	) { }

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context) { }
	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller) { }
}

// ---

public class ReturnAction : KeyAction
{
	public Node? result;

	public ReturnAction(
		Module? ownModule,
		KeyDefine? ownDefine,
		CodeScope? ownScope,
		Token keyToken,
		Node? result
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		keyToken
	) {
		this.result = result;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		this.result?.resolveStructure(ownModule, ownScope, null);
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		this.result?.resolveStatements(ownModule, ownScope, null, caller);
	}
}

// ---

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
	) {
		this.condition = condition;
		this.definition = definition;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		this.condition?.resolveStructure(ownModule, ownScope, null);
		this.definition.resolveStructure(ownModule, ownScope);
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		this.condition?.resolveStatements(ownModule, ownScope, null, caller);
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
	) {}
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
	) {}
}

// ---

public class ForAction : KeyAction
{
	public Node? condition;
	public LocalScope definition;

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
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		this.condition?.resolveStructure(ownModule, ownScope, null);
		this.definition.resolveStructure(ownModule, ownScope);
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		this.condition?.resolveStatements(ownModule, ownScope, null, caller);
		this.definition.resolveStatements(ownModule, ownScope);
	}
}

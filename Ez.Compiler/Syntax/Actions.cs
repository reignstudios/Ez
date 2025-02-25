namespace Ez;

// ---

public abstract class KeyAction : ScopedNode
{
	public Token keyToken;

	public KeyAction(Scope? scope, Token keyToken) : base(scope)
	{
		this.keyToken = keyToken;
	}
}

// ---

public class ReturnAction : KeyAction
{
	public Node? result;

	public ReturnAction(Scope? scope, Token keyToken, Node? result) : base(scope, keyToken)
	{
		this.result = result;
	}

	public override void resolveStructure(Module? ownModule, Scope? scope, bool findName = true)
	{
		this.result?.resolveStructure(ownModule, scope);
	}

	public override void resolveStatements(Module? ownModule, Scope? scope, Scope? subScope)
	{
		this.result?.resolveStatements(ownModule, scope, null);
	}
}

// ---

public abstract class BranchAction : KeyAction
{
	public Node? condition;
	public LocalScope definition;

	public BranchAction(Scope? scope, Token keyToken, Node? condition, LocalScope definition) : base(scope, keyToken)
	{
		this.condition = condition;
		this.definition = definition;
	}

	public override void resolveStructure(Module? ownModule, Scope? scope, bool findName = true)
	{
		this.condition?.resolveStructure(ownModule, scope);
		this.definition.resolveStructure(ownModule, scope);
	}

	public override void resolveStatements(Module? ownModule, Scope? scope, Scope? subScope)
	{
		this.condition?.resolveStatements(ownModule, scope, null);
		this.definition.resolveStatements(ownModule, scope, null);
	}
}

public class IfAction : BranchAction
{
	public IfAction(Scope? scope, Token keyToken, Node? condition, LocalScope definition) : base(scope, keyToken, condition, definition)
	{}
}

public class ElseAction : BranchAction
{
	public ElseAction(Scope? scope, Token keyToken, Node? condition, LocalScope definition) : base(scope, keyToken, condition, definition)
	{}
}

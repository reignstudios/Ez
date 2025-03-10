namespace Ez;

// ---

public abstract class KeyAction : ScopedNode
{
	public Token keyToken;

	public KeyAction(Module? ownModule, KeyDefine? ownDefine, Scope? scope, Token keyToken) : base(ownModule, ownDefine, scope)
	{
		this.keyToken = keyToken;
	}
}

// ---

public class ReturnAction : KeyAction
{
	public Node? result;

	public ReturnAction(Module? ownModule, KeyDefine? ownDefine, Scope? scope, Token keyToken, Node? result) : base(ownModule, ownDefine, scope, keyToken)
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

	public BranchAction(Module? ownModule, KeyDefine? ownDefine, Scope? scope, Token keyToken, Node? condition, LocalScope definition) : base(ownModule, ownDefine, scope, keyToken)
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
	public IfAction(Module? ownModule, KeyDefine? ownDefine, Scope? scope, Token keyToken, Node? condition, LocalScope definition) : base(ownModule, ownDefine, scope, keyToken, condition, definition)
	{}
}

public class ElseAction : BranchAction
{
	public ElseAction(Module? ownModule, KeyDefine? ownDefine, Scope? scope, Token keyToken, Node? condition, LocalScope definition) : base(ownModule, ownDefine, scope, keyToken, condition, definition)
	{}
}

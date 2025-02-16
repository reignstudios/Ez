namespace Ez;

using System;

public abstract class KeyAction : Node
{
	public Token token;
	public LocalScope scope;

	public KeyAction(Token token, LocalScope scope) : base()
	{
		this.token = token;
		this.scope = scope;
	}

	public override void resolve(Scope? scope, Scope? subScope)
	{
		this.scope.resolve(scope, null);
	}
}

public class IfAction : KeyAction
{
	public Node? condition { get; set; }

	public IfAction(Token keyToken, Node? condition, LocalScope scope) : base(keyToken, scope)
	{
		this.condition = condition;
	}

	public override void resolve(Scope? scope, Scope? subScope)
	{
		this.condition?.resolve(scope, null);
		base.resolve(scope, null);
	}
}

public class ElseAction : KeyAction
{
	public Node? condition { get; set; }

	public ElseAction(Token keyToken, Node? condition, LocalScope scope) : base(keyToken, scope)
	{
		this.condition = condition;
	}

	public override void resolve(Scope? scope, Scope? subScope)
	{
		this.condition?.resolve(scope, null);
		base.resolve(scope, null);
	}
}

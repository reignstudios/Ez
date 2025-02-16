namespace Ez;

using System;

public abstract class KeyAction : ScopedNode
{
	public Token token;
	public LocalScope definition;

	public KeyAction(Scope? scope, Token token, LocalScope definition) : base(scope)
	{
		this.token = token;
		this.definition = definition;
	}

	public override void resolve(Scope? scope, Scope? subScope)
	{
		this.definition.resolve(scope, null);
	}
}

public class IfAction : KeyAction
{
	public Node? condition { get; set; }

	public IfAction(Scope? scope, Token keyToken, Node? condition, LocalScope definition) : base(scope, keyToken, definition)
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

	public ElseAction(Scope? scope, Token keyToken, Node? condition, LocalScope definition) : base(scope, keyToken, definition)
	{
		this.condition = condition;
	}

	public override void resolve(Scope? scope, Scope? subScope)
	{
		this.condition?.resolve(scope, null);
		base.resolve(scope, null);
	}
}

namespace Ez;

using System;

public abstract class KeyAction : ScopedNode
{
	public Token keyToken;
	public LocalScope definition;

	public KeyAction(Scope? scope, Token keyToken, LocalScope definition) : base(scope)
	{
		this.keyToken = keyToken;
		this.definition = definition;
	}

	public override void resolveStructure(Module? ownModule, Scope? scope, bool findName = true)
	{
		this.definition.resolveStructure(ownModule, scope);
	}

	public override void resolveStatements(Module? ownModule, Scope? scope, Scope? subScope)
	{
		this.definition.resolve(ownModule, scope, null);
	}
}

public class IfAction : KeyAction
{
	public Node? condition { get; set; }

	public IfAction(Scope? scope, Token keyToken, Node? condition, LocalScope definition) : base(scope, keyToken, definition)
	{
		this.condition = condition;
	}

	public override void resolveStatements(Module? ownModule, Scope? scope, Scope? subScope)
	{
		this.condition?.resolveStatements(ownModule, scope, null);
		base.resolveStatements(ownModule, scope, null);
	}
}

public class ElseAction : KeyAction
{
	public Node? condition { get; set; }

	public ElseAction(Scope? scope, Token keyToken, Node? condition, LocalScope definition) : base(scope, keyToken, definition)
	{
		this.condition = condition;
	}

	public override void resolveStatements(Module? ownModule, Scope? scope, Scope? subScope)
	{
		this.condition?.resolveStatements(ownModule, scope, null);
		base.resolveStatements(ownModule, scope, null);
	}
}

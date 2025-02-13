namespace Ez;

using System;

public interface IConditionAction
{
	public Node? condition { get; }
}

public abstract class KeyAction : Node//Scope
{
	public Token token;
	public LocalScope scope;

	public KeyAction(Token token, LocalScope scope) : base()
	{
		this.token = token;
		this.scope = scope;
	}
}

public class IfAction : KeyAction, IConditionAction
{
	public Node? condition { get; set; }

	public IfAction(Token keyToken, Node? condition, LocalScope scope) : base(keyToken, scope)
	{
		this.condition = condition;
	}

	public override void resolve(Node? context)
	{
		Console.WriteLine("Resolve IfAction");
	}
}

public class ElseAction : KeyAction, IConditionAction
{
	public Node? condition { get; set; }

	public ElseAction(Token keyToken, Node? condition, LocalScope scope) : base(keyToken, scope)
	{
		this.condition = condition;
	}

	public override void resolve(Node? context)
	{
		Console.WriteLine("Resolve ElseAction");
	}
}

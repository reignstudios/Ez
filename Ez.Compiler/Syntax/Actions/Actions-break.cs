using Ez;

public class BreakAction : KeyAction
{
	internal VarDefine[]? scopeExitFrees;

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
	)
	{ }

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context) { }
	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller) { }
}
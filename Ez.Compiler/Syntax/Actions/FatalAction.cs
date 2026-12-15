using Ez;

public class FatalAction : KeyAction
{
	internal readonly Token message;

	public FatalAction(
		Module? ownModule,
		KeyDefine? ownDefine,
		CodeScope? ownScope,
		Token keyToken,
		Token message
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		keyToken
	)
	{
		this.message = message;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context) { }
	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller) { }
}

using Ez;
using System.Collections.Generic;

public class FailAction : KeyAction
{
	internal VarDefine[]? scopeExitFrees;
	internal readonly List<(int, FreeScope)> freeScopeExits = new();

	public FailAction(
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
	{
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context) { }
	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller) { }
}

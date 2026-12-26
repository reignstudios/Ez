using Ez;
using System.Collections.Generic;

public class BreakAction : KeyAction
{
	// `continue`: the rest of this pass of the loop is skipped. It leaves the same scopes a `break` does.
	internal bool isContinue;
	internal ForAction? iteratorTarget;
	internal VarDefine[]? scopeExitFrees;
	internal readonly List<(int, FreeScope)> freeScopeExits = new();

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

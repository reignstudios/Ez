using Ez;
using System.Collections.Generic;

// `fault <error>`
public class FaultAction : KeyAction
{
	public Node value;
	internal VarDefine[]? scopeExitFrees;
	internal readonly List<(int, FreeScope)> freeScopeExits = new();

	public FaultAction(
		Module? ownModule,
		KeyDefine? ownDefine,
		CodeScope? ownScope,
		Token keyToken,
		Node value
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		keyToken
	)
	{
		this.value = value;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		this.value.resolveStructure(ownModule, ownScope, null);
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		this.value.resolveStatements(ownModule, ownScope, null, null);
		Call.markOwnerConsumed(this.value);

		var type = this.value.getTypeDefine();
		if (type != null) type = type.getTypeDefine() ?? type;
		if (type == null || !type.isError())
			throw new Compiler.Error($"`fault` requires a value of an `error` type: {this.keyToken.toError()}" + Compiler.guide("fault"));
	}
}

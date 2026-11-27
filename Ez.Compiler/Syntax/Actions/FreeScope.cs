using Ez;
using System.Collections.Generic;

public sealed class FreeScope(Module? module, KeyDefine? owner, CodeScope? scope, Token token, LocalScope body) : BranchAction(module, owner, scope, token, null, body)
{
	internal TypeName[] lostTypes = [];
	internal readonly Dictionary<UsedGenerics, TypeName[]> specializedLostTypes = new();
	internal static readonly List<FreeScope> resolvedScopes = new();

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		if (this.ownDefine is not FuncDefine)
			throw new Compiler.Error($"`free` scopes must be inside a function: {this.keyToken.toError()}");
		base.resolveStatements(ownModule, ownScope, context, caller);
		resolvedScopes.Add(this);
		ownModule?.addUsedVarDefine(Compiler.ezVar_freeDepth!);
	}
}

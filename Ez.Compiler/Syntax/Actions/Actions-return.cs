using Ez;
using System.Collections.Generic;

public class ReturnAction : KeyAction
{
	public Node? result;
	internal VarDefine[]? scopeExitFrees;
	internal readonly List<(int, FreeScope)> freeScopeExits = new();

	public ReturnAction(
		Module? ownModule,
		KeyDefine? ownDefine,
		CodeScope? ownScope,
		Token keyToken,
		Node? result
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		keyToken
	)
	{
		this.result = result;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		this.result?.resolveStructure(ownModule, ownScope, null);
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		if (this.result != null && this.ownDefine is FuncDefine { keyToken.kind: Token.Kind.InitKeyword } initializer &&
			this != initializer.constructorReturn)
			throw new Compiler.Error($"An initializer cannot return a value: {this.keyToken.toError()}");

		this.result?.resolveStatements(ownModule, ownScope, null, caller);

		var isNilResult = this.result is Literal resLit && resLit.token.kind == Token.Kind.NoneLiteral;
		if (this.result != null &&
			this.ownDefine is FuncDefine funcDef &&
			funcDef.returnDefine != null)
		{
			CopyAction.validateOwningTarget(this.result, funcDef.returnDefine.getEffectiveKeyKind());

			if (funcDef.returnDefine.isIndirectRef() &&
				!(isNilResult && (funcDef.returnDefine.getTypeName()?.hasQuestionMark() ?? false)) &&
				!this.result.hasMemoryAddress())
			{
				throw new Compiler.Error($"`ref` return of a value type requires an addressable target: {this.keyToken.toError()}");
			}
		}
	}
}

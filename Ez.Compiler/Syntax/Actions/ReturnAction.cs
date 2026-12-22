using Ez;
using System.Collections.Generic;

public class ReturnAction : KeyAction
{
	public Node? result;
	internal bool isYield => this.keyToken.kind == Token.Kind.YieldKeyword;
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
		var iterator = this.ownDefine?.keyToken.kind == Token.Kind.IterKeyword;
		if (this.result == null && this.ownDefine is FuncDefine { keyToken.kind: Token.Kind.FuncKeyword, returnDefine: not null })
			throw new Compiler.Error($"A return value is required: {this.keyToken.toError()}");
		if (this.isYield && (!iterator || this.result == null))
			throw new Compiler.Error($"`yield` requires a value and an enclosing iterator: {this.keyToken.toError()}");
		if (iterator && !this.isYield && this.result != null)
			throw new Compiler.Error($"Use `yield` to produce an iterator value: {this.keyToken.toError()}");
		if (this.result != null && this.ownDefine is FuncDefine { keyToken.kind: Token.Kind.InitKeyword } initializer &&
			this != initializer.constructorReturn)
			throw new Compiler.Error($"An initializer cannot return a value: {this.keyToken.toError()}");

		this.result?.resolveStatements(ownModule, ownScope, null, caller);

		var isNilResult = this.result is Literal resLit && resLit.token.kind == Token.Kind.NoneLiteral;
		if (this.result != null &&
			this.ownDefine is FuncDefine funcDef &&
			funcDef.returnDefine != null)
		{
			FreeScope.validateReturnEscape(this, funcDef, ownScope);
			CopyAction.validateOwningTarget(this.result, funcDef.returnDefine.getEffectiveKeyKind());
			if (funcDef.returnDefine.isOut()) Call.markOwnerConsumed(this.result);
			DecimalLiteral.validateConversion(this.result, funcDef.returnDefine.getTypeName(), this.keyToken);
			TypeName.validatePointerKinds(funcDef.returnDefine.getTypeName(), this.result, this.keyToken);
			if (!this.keyToken.isGenerated())
				TypeName.validateConst(funcDef.returnDefine.getTypeName(), this.result, funcDef.returnDefine.bindsToSource(null), this.keyToken);
			if (!this.isYield)
				this.result = TakeAction.moveFromOwningField(this.result, funcDef.returnDefine, ownModule, funcDef, ownScope as CodeScope, this.keyToken);

			if (funcDef.returnDefine.isIndirectRef() &&
				!(isNilResult && (funcDef.returnDefine.getTypeName()?.hasQuestionMark() ?? false)) &&
				!this.result.hasMemoryAddress())
			{
				throw new Compiler.Error($"`ref` return of a value type requires an addressable target: {this.keyToken.toError()}");
			}
		}
	}
}

using Ez;

// `send x`: makes `x` ready to go to another thread. Every `Text` inside it gets a buffer nobody else holds.
// It runs the `_send` of the type of `x`, which the compiler writes from the fields and the type's own `send()`.
public class SendAction : KeyAction
{
	public Node node;

	// Set on a compiler-generated send of a field: the type that declares the field, which may be a generic base.
	internal TypeDefine? memberOwner;

	public SendAction(
		Module? ownModule,
		KeyDefine? ownDefine,
		CodeScope? ownScope,
		Token keyToken,
		Node node
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		keyToken
	)
	{
		this.node = node;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		this.node.resolveStructure(ownModule, ownScope, null);
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		this.node.resolveStatements(ownModule, ownScope, null, caller);
		var isWritten = this.memberOwner == null;
		if (isWritten) AccessAnalysis.validateWrite(this.node, AccessAnalysis.userModule(ownModule, ownScope), this.keyToken, "`send`");

		var typeName = this.node.getTypeName();
		var typeDefine = this.node.getTypeDefine();
		if (typeName == null || typeDefine == null) throw new Compiler.Error($"`send` needs a value: {this.keyToken.toError()}" + Compiler.guide("send"));
		if (typeName.isWeak() || typeName.hasPointerMarks())
		{
			if (isWritten) throw new Compiler.Error($"`send` is for a value that is owned, not for a weak reference or a pointer: {this.keyToken.toError()}" + Compiler.guide("send"));
			return;
		}

		var actual = typeDefine.getTypeDefine() ?? typeDefine;
		if (actual is GenericDefine { valueType: null })
		{
			if (CopyAction.findEnclosingGenericType(this.ownDefine) is TypeDefine genericOwner)
			{
				genericOwner.registerGenericSendAction(this);
				return;
			}
			if (this.memberOwner != null && this.ownDefine?.ownDefine is TypeDefine derived)
			{
				// A field inherited from a generic base by a type that is not generic itself.
				derived.validateGenericSendAction(this, null);
				return;
			}
			return;
		}
		TypeDefine.useSend(ownModule, typeName, actual);
	}
}

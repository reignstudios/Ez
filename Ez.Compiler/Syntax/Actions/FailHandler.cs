using Ez;

// `node !? handler` or `node !? { ... }`
public class FailHandler : ScopedNode
{
	public Token token;
	public Node node;
	public Node? handler;
	public LocalScope? block;

	public FailHandler(
		Module? ownModule,
		KeyDefine? ownDefine,
		CodeScope? ownScope,
		Token token,
		Node node,
		Node? handler,
		LocalScope? block
	) : base(
		ownModule,
		ownDefine,
		ownScope
	)
	{
		this.token = token;
		this.node = node;
		this.handler = handler;
		this.block = block;
		if (block != null) block.owner = this;
	}

	public override void injectPreResolve(Module? ownModule, CodeScope? ownScope, Node? context)
	{
		if (this.block != null) this.block.injectPreResolve(ownModule, ownScope);
	}

	public override void injectPostResolve(Module? ownModule, CodeScope? ownScope, Node? context)
	{
		if (this.block != null) this.block.injectPostResolve(ownModule, ownScope);
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		this.structureResolved = true;
		this.node.resolveStructure(ownModule, ownScope, null);
		if (this.handler != null) this.handler.resolveStructure(ownModule, ownScope, null);
		if (this.block != null) this.block.resolveStructure(ownModule, ownScope);
	}

	private bool structureResolved;

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		// An enclosing operator does not resolve the structure of its operands.
		if (!this.structureResolved) this.resolveStructure(ownModule, ownScope, null);

		this.node.resolveStatements(ownModule, ownScope, null, null);
		if (this.handler != null) this.handler.resolveStatements(ownModule, ownScope, null, null);
		if (this.block != null) this.block.resolveStatements(ownModule, ownScope);
	}

	// True when the handler ends the path instead of producing a fallback value.
	internal static bool isExit(Node handler)
	{
		return handler is ReturnAction || handler is BreakAction || handler is FailAction || handler is FaultAction || handler is FatalAction;
	}

	public override TypeName? getTypeName() { return this.node.getTypeName(); }
	public override TypeDefine? getTypeDefine() { return this.node.getTypeDefine(); }
	public override int getPointerDepth(DefineContext context, int depth) { return this.node.getPointerDepth(context, depth); }
}

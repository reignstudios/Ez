using Ez;
using System.Collections.Generic;

// `node !! e Type { ... }`, `node !! { ... }` or `node !! <path-ending statement>`
public class FaultHandler : ScopedNode
{
	public Token token;
	public Node node;
	public VarDefine? binding; // Typed clause: the caught error, declared first in `block`.
	public Node? handler;
	public LocalScope? block;

	internal bool isStatement; // Used as a statement, so a block may fall through.
	internal bool propagates; // Typed clause with no handler around it: an unmatched fault leaves the function.
	internal VarDefine[]? scopeExitFrees; // Cleanup for that case.
	internal readonly List<(int, FreeScope)> freeScopeExits = new();

	public FaultHandler(
		Module? ownModule,
		KeyDefine? ownDefine,
		CodeScope? ownScope,
		Token token,
		Node node,
		VarDefine? binding,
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
		this.binding = binding;
		this.handler = handler;
		this.block = block;
		if (block != null) block.owner = this;
	}

	internal bool isCatchAll() { return this.binding == null; }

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

		if (this.binding != null)
		{
			var type = this.binding.getTypeDefine();
			if (type != null) type = type.getTypeDefine() ?? type;
			if (type == null || !type.isError() || type == Compiler.ezType_Error)
				throw new Compiler.Error($"A typed `!!` clause needs an `error` type: {this.binding.nameToken.toError()}" + Compiler.guide("handleFault"));
		}
	}

	public override TypeName? getTypeName() { return this.node.getTypeName(); }
	public override TypeDefine? getTypeDefine() { return this.node.getTypeDefine(); }
	public override int getPointerDepth(DefineContext context, int depth) { return this.node.getPointerDepth(context, depth); }
}

namespace Ez;

public class Bracket : Node
{
	public Node node;
	public Token openToken;
	public Token closeToken;
	public Node[]? arguments;

	public Bracket(Node node, Token openToken, Token closeToken, Node[]? arguments = null)
	{
		this.node = node;
		this.openToken = openToken;
		this.closeToken = closeToken;
		this.arguments = arguments;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		if (this.arguments != null)
		{
			foreach (var argument in this.arguments)
			{
				argument.resolveStructure(ownModule, ownScope, null);
			}
		}

		// NOTE: We EXPLICITLY IGNORE calling `base.resolveStructure()` here BECAUSE calls aren't evaluated during structure resovle.
		// TODO: In the future we WILL need to detect if the node is a `func` lambda parameter.
		//
		// this.node.resolveStructure(ownModule, ownScope); // DONT DO!
		//
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		// NOTE: Resolve arguments BEFORE name (for parameter matching).
		if (this.arguments != null)
		{
			foreach (var argument in this.arguments)
			{
				argument.resolveStatements(ownModule, ownScope, null, null);
			}
		}

		this.node.resolveStatements(ownModule, ownScope, null, caller);
	}

	public override bool isTypeName() { return this.node.isTypeName(); }
	public override bool hasMemoryAddress() { return this.node.hasMemoryAddress(); }
	public override TypeName? getTypeName() { return this.node.getTypeName();}
	public override TypeDefine? getTypeDefine() { return this.node.getTypeDefine(); }
	public override int getPointerDepth(DefineContext context, int depth) { return this.node.getPointerDepth(context, depth - 1); } // NOTE: Decrement the pointer-depth here!
}

namespace Ez;

public class Parentheses : Node
{
	public Node node;

	public Parentheses(Node node) { this.node = node; }

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context) { this.node.resolveStructure(ownModule, ownScope, null); }
	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller) { this.node.resolveStatements(ownModule, ownScope, null, caller); }

	public override bool hasMemoryAddress() { return node.hasMemoryAddress(); }
	public override bool isCompileTimeValue() { return this.node.isCompileTimeValue(); }
	public override TypeName? getTypeName() { return this.node.getTypeName(); }
	public override TypeDefine? getTypeDefine() { return this.node.getTypeDefine(); }
	public override int getPointerDepth(DefineContext context, int depth) { return this.node.getPointerDepth(context, depth); }
}

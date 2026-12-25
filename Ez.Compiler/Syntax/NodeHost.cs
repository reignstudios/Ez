namespace Ez;

// `me` inside an anonymous node (`var me.body { ... }`): the host the node is part of.
// A node is stored inline in its host, at a place fixed by its path, so the host is found from the node.
internal sealed class NodeHost : Node
{
	internal Token token;
	internal TypeDefine host;
	internal string[] path; // The fields from the host down to the node.
	internal Name it; // The node itself.

	internal NodeHost(Token token, TypeDefine host, string[] path)
	{
		this.token = token;
		this.host = host;
		this.path = path;
		var itToken = Token.MeKeyword;
		itToken.line = token.line;
		this.it = new Name(itToken);
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context) { }

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		this.it.resolveStatements(ownModule, ownScope, null, caller);
	}

	public override TypeName? getTypeName() { return this.host.getTypeName(); }
	public override TypeDefine? getTypeDefine() { return this.host; }
	public override bool hasMemoryAddress() { return true; }
}

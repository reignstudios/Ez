namespace Ez;

public class Bracket : Node
{
	public Node node;
	public Token openToken;
	public Token closeToken;
	public Node[]? arguments;
	private TypeName? elementType;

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
		if (this.openToken.kind == Token.Kind.OpenBracket)
		{
			this.validateIndexReceiver(this.node.getTypeName());
			this.elementType = getElementType(this.node.getTypeName());
		}
	}

	internal void validateIndexReceiver(TypeName? type)
	{
		if (this.openToken.kind != Token.Kind.OpenBracket || this.openToken.line < 0 || type?.getTypeDefine() is GenericDefine) return;
		var context = DefineContext.Member;
		var receiverDepth = this.node.getPointerDepth(context, 0);
		var typeDepth = type?.getPointerDepth(context, 0) ?? 0;
		var rawDepth = this.node.getTypeName()?.getPointerDepth(context, 0) ?? 0;
		var flexibleArray = this.node.findTail<Name>()?.define is VarDefine { flexibleArrayToken: not null } && this.node is Name or DotOperator;
		if (this.node.isTypeName() || (typeDepth <= 0 && !flexibleArray) || receiverDepth + typeDepth - rawDepth <= 0)
			throw new Compiler.Error($"Indexing requires a pointer or array: {this.openToken.toError()}");
	}

	public override bool isTypeName() { return this.node.isTypeName(); }
	public override bool hasMemoryAddress() { return this.node.hasMemoryAddress(); }
	public override TypeName? getTypeName() => this.elementType ?? this.node.getTypeName();

	private static TypeName? getElementType(TypeName? type)
	{
		if (type?.pointerTokens is not { Length: > 0 } pointers) return type;
		return new TypeName(type.token, type.genericArgs, pointers.Length == 1 ? null : pointers[..^1],
			type.markToken, type.qualifierTokens)
		{
			define = type.define,
			typeDefine = type.typeDefine,
			usedGenerics = type.usedGenerics
		};
	}
	public override TypeDefine? getTypeDefine() { return this.node.getTypeDefine(); }
	public override int getPointerDepth(DefineContext context, int depth) { return this.node.getPointerDepth(context, depth - 1); } // NOTE: Decrement the pointer-depth here!
}

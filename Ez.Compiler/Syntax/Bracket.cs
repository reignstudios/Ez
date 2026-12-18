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
			this.elementType = this.getElementType(this.node.getTypeName());
		}
	}

	// Compiler-generated indexing keeps the plain C rule: it indexes the outermost pointer.
	private bool isGenerated() { return this.openToken.line < 0; }

	private bool isFlexibleReceiver()
	{
		return this.node.findTail<Name>()?.define is VarDefine { flexibleArrayToken: not null } && this.node is Name or DotOperator;
	}

	internal void validateIndexReceiver(TypeName? type)
	{
		if (this.openToken.kind != Token.Kind.OpenBracket || this.isGenerated() || type?.getTypeDefine() is GenericDefine) return;
		if (this.node.isTypeName())
			throw new Compiler.Error($"Indexing requires a pointer or array: {this.openToken.toError()}");

		if (!this.isFlexibleReceiver())
		{
			var marks = type?.pointerTokens;
			if (marks == null)
				throw new Compiler.Error($"Indexing requires a pointer or array: {this.openToken.toError()}");
			if (TypeName.findLastArrayMark(marks, marks.Length) < 0)
				throw new Compiler.Error($"Indexing requires an array pointer (`[]`); an instance pointer (`*`) cannot be indexed: {this.openToken.toError()}");
		}

		var element = this.getElementType(type);
		if (element != null && element.pointerTokens == null && element.getTypeDefine()?.getTypeDefine() == Compiler.cType_Void)
			throw new Compiler.Error($"A `Void` array has no element type; cast it to a typed array first: {this.openToken.toError()}");
	}

	// The instance (`*`) levels to dereference before indexing, such as the `*` of `Int[]*`.
	internal int getIndexDerefCount(TypeName? type)
	{
		if (this.isGenerated() || this.isFlexibleReceiver()) return 0;
		var marks = type?.pointerTokens;
		if (marks == null) return 0;
		var arrayIndex = TypeName.findLastArrayMark(marks, marks.Length);
		if (arrayIndex < 0) return 0;
		return marks.Length - 1 - arrayIndex;
	}

	public override bool isTypeName() { return this.node.isTypeName(); }
	public override bool hasMemoryAddress() { return this.node.hasMemoryAddress(); }
	public override TypeName? getTypeName() => this.elementType ?? this.node.getTypeName();

	private TypeName? getElementType(TypeName? type)
	{
		if (type?.pointerTokens is not { Length: > 0 } pointers) return type;
		if (this.isFlexibleReceiver()) return type;
		var count = pointers.Length - 1;
		if (!this.isGenerated())
		{
			count = TypeName.findLastArrayMark(pointers, pointers.Length);
			if (count < 0) return type;
		}
		return new TypeName(type.token, type.genericArgs, count == 0 ? null : pointers[..count],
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

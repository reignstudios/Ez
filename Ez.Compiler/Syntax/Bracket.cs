namespace Ez;

public class Bracket : Node
{
	public Node node;
	public Token openToken;
	public Token closeToken;
	public Node[]? arguments;
	private TypeName? elementType;

	// Set when the receiver's type declares an index operator: `value[index]` is the call `value.[](index)`.
	internal Call? indexCall;

	// `value[]`: the value a pointer or a `ref` of an inline type points at.
	internal bool isValueOf;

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
		if (this.isValueOf)
		{
			this.node.resolveStatements(ownModule, ownScope, null, caller);
			this.elementType = this.resolveValueOf();
			return;
		}

		if (this.openToken.kind == Token.Kind.OpenBracket && this is not Call)
		{
			// The receiver's type decides between raw indexing and an index operator, so it is resolved first.
			this.node.resolveStatements(ownModule, ownScope, null, caller);
			var indexDefine = this.findIndexOperator(false);
			if (indexDefine != null)
			{
				this.resolveIndexCall(ownModule, ownScope, indexDefine);
				return;
			}

			if (this.arguments != null)
			{
				foreach (var argument in this.arguments)
				{
					argument.resolveStatements(ownModule, ownScope, null, null);
				}
			}

			this.validateIndexReceiver(this.node.getTypeName());
			this.elementType = this.getElementType(this.node.getTypeName());
			return;
		}

		// NOTE: Resolve arguments BEFORE name (for parameter matching).
		if (this.arguments != null)
		{
			for (int i = 0; i < this.arguments.Length; ++i)
			{
				this.arguments[i].resolveStatements(ownModule, ownScope, null, null);

				// A shader module named as an argument is handed over as its record.
				var shaderValue = Module.tryShaderValue(this.arguments[i]);
				if (shaderValue != null)
				{
					shaderValue.resolveStructure(ownModule, ownScope, null);
					shaderValue.resolveStatements(ownModule, ownScope, null, null);
					this.arguments[i] = shaderValue;
				}
			}
		}

		this.node.resolveStatements(ownModule, ownScope, null, caller);
	}

	// `p[]` crosses one instance pointer level; on a `ref` of an inline type it names the value referred to.
	private TypeName resolveValueOf()
	{
		var type = this.node.getTypeName();
		if (type == null || this.node.isTypeName())
			throw new Compiler.Error($"`[]` needs a pointer or a `ref` of a value type before it: {this.openToken.toError()}" + Compiler.guide("ref"));

		var marks = type.pointerTokens;
		if (marks != null && marks.Length > 0 && !this.isFlexibleReceiver())
		{
			if (marks[marks.Length - 1].kind == Token.Kind.ArrayPtr)
				throw new Compiler.Error($"`[]` reads through an instance pointer (`*`); index an array pointer instead, such as `a[0]`: {this.openToken.toError()}");
			if (marks.Length == 1 && type.getTypeDefine()?.getTypeDefine() == Compiler.cType_Void)
				throw new Compiler.Error($"A `Void*` has no value to read or write; cast it to a typed pointer first: {this.openToken.toError()}");

			return new TypeName(type.token, type.genericArgs, marks.Length == 1 ? null : marks[..(marks.Length - 1)],
				type.markToken, type.qualifierTokens)
			{
				define = type.define,
				typeDefine = type.typeDefine,
				usedGenerics = type.usedGenerics
			};
		}

		var data = this.findValueOfBinding();
		if (data == null)
			throw new Compiler.Error($"`[]` needs a pointer or a `ref` of a value type before it: {this.openToken.toError()}" + Compiler.guide("ref"));

		var define = type.getTypeDefine();
		define = define?.getTypeDefine() ?? define;
		if (define is GenericDefine) return type; // Checked for each specialization when it is lowered.
		if (define != null && define.isPointerWhenMember())
			throw new Compiler.Error($"`[]` is not available on a `ref` of `{define.nameToken.toText()}`: an instance is not a value. Assign its fields instead: {this.openToken.toError()}" + Compiler.guide("ref"));
		if (!data.isIndirectRef(type))
			throw new Compiler.Error($"`[]` needs a pointer or a `ref` of a value type before it; `{data.nameToken.toText()}` holds its value directly: {this.openToken.toError()}" + Compiler.guide("ref"));
		return type;
	}

	// The `ref` binding a value-of expression reads through, when its receiver is one.
	internal DataDefine? findValueOfBinding()
	{
		var receiver = TakeAction.unwrapParentheses(this.node);
		if (receiver is Name { isMe: false } name and not TypeName) return name.define as DataDefine;
		if (receiver is DotOperator { nodeB: Name member } && member is not TypeName && member.define is VarDefine field && field.isMember()) return field;
		return null;
	}

	// The index operator of the receiver's type or one of its bases. A pointer or array is indexed directly.
	// The call `receiver[index] = value` stands for when the receiver's type declares an index setter, else null.
	internal Call? tryMakeIndexSetCall(Module? ownModule, Scope? ownScope, Node value)
	{
		if (this is Call || this.openToken.kind != Token.Kind.OpenBracket) return null;
		if (this.arguments == null || this.arguments.Length != 1) return null;

		this.node.resolveStatements(ownModule, ownScope, null, null);
		var setDefine = this.findIndexOperator(true);
		if (setDefine == null) return null;

		var open = this.openToken;
		open.kind = Token.Kind.OpenParameter;
		var close = this.closeToken;
		close.kind = Token.Kind.CloseParameter;

		var method = new Name(setDefine.nameToken) { define = setDefine, isPrebound = true };
		return new Call(new DotOperator(Token.DotOperator, this.node, method), open, close, new Node[] { this.arguments[0], value });
	}

	private FuncDefine? findIndexOperator(bool setter)
	{
		if (this.node.isTypeName() || this.isFlexibleReceiver()) return null;
		var type = this.node.getTypeName();
		if (type == null || type.hasPointerMarks()) return null;

		var define = type.getTypeDefine();
		define = define?.getTypeDefine() ?? define;
		if (define is GenericDefine) return null;

		while (define != null)
		{
			if (define.definition is CodeScope scope)
			{
				var found = scope.findIndexFuncDefine(setter);
				if (found != null) return found;
			}
			define = define.getBaseDefine();
		}

		return null;
	}

	private void resolveIndexCall(Module? ownModule, Scope? ownScope, FuncDefine indexDefine)
	{
		if (this.arguments == null || this.arguments.Length != 1)
			throw new Compiler.Error($"An index operator takes exactly one index: {this.openToken.toError()}");

		// The call keeps the position of the brackets for diagnostics.
		var open = this.openToken;
		open.kind = Token.Kind.OpenParameter;
		var close = this.closeToken;
		close.kind = Token.Kind.CloseParameter;

		var method = new Name(indexDefine.nameToken) { define = indexDefine, isPrebound = true };
		var call = new Call(new DotOperator(Token.DotOperator, this.node, method), open, close, this.arguments);
		call.resolveStatements(ownModule, ownScope, null, null);
		if (!indexDefine.hasMatchingParameters(call))
			throw new Compiler.Error($"The index must be a `Count` value; convert another integer with `Count::value`: {this.openToken.toError()}");

		this.indexCall = call;
	}

	private bool isFlexibleReceiver()
	{
		return this.node.findTail<Name>()?.define is VarDefine { flexibleArrayToken: not null } && this.node is Name or DotOperator;
	}

	internal void validateIndexReceiver(TypeName? type)
	{
		if (this.openToken.kind != Token.Kind.OpenBracket || type?.getTypeDefine() is GenericDefine) return;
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
		if (this.isFlexibleReceiver()) return 0;
		var marks = type?.pointerTokens;
		if (marks == null) return 0;
		var arrayIndex = TypeName.findLastArrayMark(marks, marks.Length);
		if (arrayIndex < 0) return 0;
		return marks.Length - 1 - arrayIndex;
	}

	public override bool isTypeName() { return this.indexCall == null && this.node.isTypeName(); }
	public override bool hasMemoryAddress() { return this.isValueOf ? true : this.indexCall != null ? this.indexCall.hasMemoryAddress() : this.node.hasMemoryAddress(); }
	public override TypeName? getTypeName() => this.indexCall != null ? this.indexCall.getTypeName() : this.elementType ?? this.node.getTypeName();

	private TypeName? getElementType(TypeName? type)
	{
		if (type?.pointerTokens is not { Length: > 0 } pointers) return type;
		if (this.isFlexibleReceiver()) return type;
		var count = TypeName.findLastArrayMark(pointers, pointers.Length);
		if (count < 0) return type;
		return new TypeName(type.token, type.genericArgs, count == 0 ? null : pointers[..count],
			type.markToken, type.qualifierTokens)
		{
			define = type.define,
			typeDefine = type.typeDefine,
			usedGenerics = type.usedGenerics
		};
	}
	public override TypeDefine? getTypeDefine() { return this.indexCall != null ? this.indexCall.getTypeDefine() : this.node.getTypeDefine(); }

	public override int getPointerDepth(DefineContext context, int depth)
	{
		if (this.indexCall != null) return this.indexCall.getPointerDepth(context, depth);
		if (this.isValueOf && this.node.getTypeName()?.pointerTokens == null) return this.node.getPointerDepth(context, depth);
		return this.node.getPointerDepth(context, depth - 1); // NOTE: Decrement the pointer-depth here!
	}
}

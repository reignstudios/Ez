namespace Ez;

public abstract class Operator : Node
{
	public Token token;

	public Operator(Token token) : base()
	{
		this.token = token;
	}
}

// ---

public class UnaryOperator : Operator
{
	public override bool isCompileTimeValue() { return this.node.isCompileTimeValue(); }
	public Node node;

	public FuncDefine? funcDefine; // Operator Overloading

	public UnaryOperator(Token token, Node node) : base(token)
	{
		this.node = node;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		//this.node.resolveStructure(ownModule, ownScope, null);
	}
	
	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		this.node.resolveStatements(ownModule, ownScope, null, caller);
		if (this.token.kind == Token.Kind.ExclamationMark) BoolRules.validateCondition(this.node, this.token);
		else if (this.token.kind == Token.Kind.MinusOperator && BoolRules.isBoolean(this.node.getTypeName()) && this.token.line >= 0)
			throw new Compiler.Error($"`-` is not defined for a `Bool`: {this.token.toError()}");

		var isMathOp = false;
		switch (this.token.kind)
		{
			case Token.Kind.MinusOperator:
				isMathOp = true;
				break;
		}

		if (isMathOp)
		{
			var nodeTypeDef = this.node.getTypeDefine()?.getTypeDefine(); // HACK TODO: Make `getActualTypeDefine()` to find aliased type.
			if (nodeTypeDef == null) throw new Compiler.Error($"Failed to resolve operator: Node has no type definition - {token.toError()}");
			if (nodeTypeDef is GenericDefine) return;

			if (!nodeTypeDef.isNumeric)
			{
				if (this.isCompileTimeValue())
					throw new Compiler.Error($"Compile-time arithmetic requires numeric operands: {this.token.toError()}");
				// Look for operator functions on this type or its base types.
				FuncDefine? operDefine = null;
				var searchTypeDef = nodeTypeDef;
				while (searchTypeDef != null && operDefine == null)
				{
					if (searchTypeDef.definition is CodeScope nodeScope)
					{
						operDefine = nodeScope.findUniaryOperatorFunDefine(this.token, nodeTypeDef);
					}
					searchTypeDef = searchTypeDef.getBaseDefine();
				}

				if (operDefine == null || operDefine.returnDefine == null) throw new Compiler.Error($"No matching operator with a return value - {token.toError()}");

				this.funcDefine = operDefine;
				ownModule!.addUsedFuncDefine(this.funcDefine);
				if (operDefine.ownModule != ownModule) operDefine.isUsedByOtherModules = true;
			}
		}
	}

	public override TypeName? getTypeName()
	{
		if (this.funcDefine != null)
		{
			return this.funcDefine.getTypeName()?.substituteGenerics(this.node.getTypeName());
		}

		return this.node.getTypeName();
	}

	public override TypeDefine? getTypeDefine()
	{
		if (this.funcDefine != null)
		{
			return this.funcDefine.getTypeDefine();
		}

		return this.node.getTypeDefine();
	}

	public override bool isTypeName() { return false; }
	public override bool hasMemoryAddress() { return false; }

	public override int getPointerDepth(DefineContext context, int depth)
	{
		if (this.funcDefine != null)
		{
			return this.funcDefine.getPointerDepth(context, depth);
		}

		var nodeDepth = this.node.getPointerDepth(context, depth);
		if (this.node is Name uniName && uniName.define is DataDefine uniData && uniData.isIndirectRef())
		{
			return nodeDepth - 1;
		}
		return nodeDepth;
	}
}

// ---

public class DotOperator : Operator
{
	public Node nodeA;
	public Node nodeB;

	private TypeName? resolvedTypeName;
	internal Call? implicitInitializer;
	internal int? memoryLayoutValue;
	internal TypeName? memoryLayoutType;

	internal bool queriesMemorySize()
	{
		var nodeBName = (Name)this.nodeB;
		var nodeBTokenText = nodeBName.token.toText();
		return nodeBTokenText == Token.source_memSize.text;
	}

	private bool isMemoryLayoutQuery()
	{
		if (this.nodeA.isTypeName() && this.nodeB is Name nodeBName and not TypeName)
		{
			var nodeBTokenText = nodeBName.token.toText();
			return
				nodeBTokenText == Token.source_memSize.text ||
				nodeBTokenText == Token.source_memAlignment.text;
		}
		return false;
	}

	public override bool isCompileTimeValue() => this.memoryLayoutValue != null ||
		this.nodeB is Name { define: VarDefine variable } && variable.isDef();

	public DotOperator(Token token, Node nodeA, Node nodeB) : base(token)
	{
		this.nodeA = nodeA;
		this.nodeB = nodeB;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		this.nodeA.resolveStructure(ownModule, ownScope, null);
		if (this.isMemoryLayoutQuery()) return;
		if (this.nodeB is TypeName { genericArgs: not null } withArguments) withArguments.argumentScope = ownScope;
		this.nodeB.resolveStructure(ownModule, null, this.nodeA);

		if (this.nodeB is TypeName nodeBTypeName)
		{
			this.resolvedTypeName = this.nodeA.isTypeName()
				? nodeBTypeName.substituteGenerics(this.nodeA.getTypeName())
				: nodeBTypeName;
		}
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		if (this.nodeA is Name { isMe: true } && this.nodeB is Name baseName && baseName is not TypeName && baseName.token.isText(Lexer.baseName))
			throw new Compiler.Error($"`me.base` is only valid as the base constructor call `me.base(...)` inside an `init`: {baseName.token.toError()}" + Compiler.guide("construction"));

		this.nodeA.resolveStatements(ownModule, ownScope, null, caller);
		if (ownModule != null && !this.nodeA.isTypeName()) ownModule.addUsedValueType(this.nodeA.getTypeName());
		
		if (this.isMemoryLayoutQuery() && this.nodeA.getTypeName() is TypeName layoutType)
		{
			this.memoryLayoutType = layoutType;
			if (layoutType.getTypeDefine() is not GenericDefine && (layoutType.genericArgs == null || layoutType.hasConcreteGenericArgs()))
			{
				var layout = MemoryLayout.resolve(layoutType);
				this.memoryLayoutValue = this.queriesMemorySize() ? layout.size : layout.alignment;
			}
			this.resolvedTypeName = Compiler.ezType_Count!.getTypeName();
			return;
		}
		
		this.expandPathAlias(ownModule, ownScope);
		if (this.tryResolveFlagsFunction(caller)) return;
		// A swizzle is a value, also where a function of it is called: `v.xyz.dot(n)`.
		if ((caller == null || caller.node != this) && this.tryResolveSwizzle(ownModule, ownScope)) return;

		// The arguments of a call are those of the last name of the path: in `Color.sky.alpha(0.4)` they are
		// `alpha`'s, and `Color.sky` before it is a value of its own, found with no arguments.
		var ownCaller = caller != null && caller.node == this ? caller : null;
		this.resolveMember(ownModule, ownScope, ownCaller);
	}

	// `state.on(bits)`: a function of a `@flags` enum, called on a value of it. An `enum` has no scope for functions,
	// and the name would otherwise find the value of that name.
	private bool tryResolveFlagsFunction(Call? caller)
	{
		if (caller == null || caller.node != this) return false;
		// `Name().isEmpty()` is called on a value; `Name.isEmpty()` is not.
		if (this.nodeA.isTypeName() && TakeAction.unwrapParentheses(this.nodeA) is not Call) return false;
		if (this.nodeB is not Name name || name is TypeName) return false;
		var type = Flags.typeOf(this.nodeA.getTypeName());
		if (type == null) return false;
		var function = Flags.find(type, name.token);
		if (function == null)
			throw new Compiler.Error($"`{type.nameToken.toText()}` is a `@flags` enum and has no function `{name.token.toText()}`. It has `on`, `off`, `toggle`, `set`, `clear`, `has`, `any`, `isEmpty` and `isFull`: {name.token.toError()}" + Compiler.guide("flags"));
		if (!function.hasMatchingParameters(caller))
		{
			var takes = function.parameters == null || function.parameters.Length == 0 ? "takes no argument" : $"takes one `{type.nameToken.toText()}`";
			if (function.flagsOp == FlagsOp.Set) takes = $"takes a `{type.nameToken.toText()}` and a `Bool`";
			throw new Compiler.Error($"`{name.token.toText()}` of `{type.nameToken.toText()}` {takes}: {name.token.toError()}" + Compiler.guide("flags"));
		}
		if (Flags.writes(function.flagsOp) && !this.nodeA.hasMemoryAddress())
			throw new Compiler.Error($"`{name.token.toText()}` changes the set it is called on, so it is called on a variable, field or element: {name.token.toError()}" + Compiler.guide("flags"));
		name.define = function;
		name.isPrebound = true;
		this.resolvedTypeName = function.getTypeName();
		return true;
	}

	// `v.zy`, where `z` and `y` are fields declared together (`var me.x|y|z T`): a value made of those fields, in that order.
	// Its type is the type, in the module of `v`'s type, whose own fields declared together are that many of that type.
	internal System.Collections.Generic.List<VarDefine>? swizzleFields;

	private bool tryResolveSwizzle(Module? ownModule, Scope? ownScope)
	{
		// Resolved again: start from the name as it was written.
		if (this.swizzleFields != null && this.nodeB is Name written)
		{
			this.nodeB = new Name(written.token);
			this.swizzleFields = null;
			this.implicitInitializer = null;
		}
		if (this.nodeB is not Name name || name is TypeName || name.isPrebound || this.nodeA.isTypeName()) return false;
		var text = name.token.toText();
		if (text.Length < 2) return false;

		var holderName = this.nodeA.getTypeName();
		var holder = holderName?.getTypeDefine();
		holder = holder?.getTypeDefine() ?? holder;
		if (holder == null || holder.definition is not CodeScope holderScope || holderScope.varDefines == null) return false;

		// A member of that name wins.
		foreach (var member in holderScope.varDefines)
			if (member.nameToken.isText(name.token)) return false;
		if (holderScope.funcDefines != null)
			foreach (var member in holderScope.funcDefines)
				if (member.nameToken.isText(name.token)) return false;
		if (holder.findPathAlias(name.token) != null) return false;

		var fields = new System.Collections.Generic.List<VarDefine>();
		foreach (var letter in text)
		{
			VarDefine? found = null;
			foreach (var member in holderScope.varDefines)
			{
				if (member is VarDefine { swizzleGroup: not null } field && field.nameToken.toText().Length == 1 && field.nameToken.toText()[0] == letter) found = field;
			}
			if (found == null) return false;
			if (fields.Count != 0 && found.swizzleGroup != fields[0].swizzleGroup) return false;
			fields.Add(found);
		}

		// What is before the letters is read once. A name or a path of names is read where it is; any other value is held first.
		this.swizzleHeld = !isPlainPath(this.nodeA);

		var element = fields[0].getTypeName()?.substituteGenerics(holderName!);
		if (element == null) return false;
		var resultType = findSwizzleType(holder, element, fields.Count, name.token);

		var arguments = new Node[fields.Count];
		for (int i = 0; i < fields.Count; ++i)
		{
			var letterToken = Token.Name(fields[i].nameToken.toText());
			letterToken.line = name.token.line;
			arguments[i] = new DotOperator(this.token, this.nodeA, new Name(letterToken));
		}
		var call = new Call(resultType, name.token, name.token, arguments);
		if (this.swizzleHeld) call.heldNode = this.nodeA;
		call.resolveStructure(ownModule, ownScope, null);
		call.resolveStatements(ownModule, ownScope, null, null);
		// The name stands for no one member; it is given the first field so that nothing finds it without one.
		name.define = fields[0];
		name.isPrebound = true;
		this.implicitInitializer = call;
		this.swizzleFields = fields;
		this.resolvedTypeName = call.getTypeName();
		return true;
	}

	// Set for a swizzle of a computed value (`make().xy`): the value is computed once and held, and each letter reads what is held.
	internal bool swizzleHeld;

	private static bool isPlainPath(Node node)
	{
		if (node is Name and not TypeName) return true;
		if (node is DotOperator dot) return dot.implicitInitializer == null && isPlainPath(dot.nodeA) && dot.nodeB is Name and not TypeName;
		return false;
	}

	private static TypeName findSwizzleType(TypeDefine holder, TypeName element, int count, Token where)
	{
		var elementDefine = element.getTypeDefine();
		elementDefine = elementDefine?.getTypeDefine() ?? elementDefine;
		TypeName? result = null;
		TypeDefine? first = null;
		var candidates = (holder.ownModule?.definition as CodeScope)?.typeDefines;
		if (candidates != null)
		{
			foreach (var candidate in candidates)
			{
				if (candidate.definition is not CodeScope { varDefines: not null } scope) continue;
				System.Collections.Generic.List<VarDefine>? group = null;
				foreach (var member in scope.varDefines)
					if (member is VarDefine { swizzleGroup: not null } field) { group = field.swizzleGroup; break; }
				if (group == null || group.Count != count) continue;

				var fieldDefine = group[0].getTypeName()?.getTypeDefine();
				TypeName? made = null;
				if (fieldDefine is GenericDefine parameter && parameter.ownDefine == candidate && candidate.genericDefines != null && candidate.genericDefines.Length == 1)
				{
					made = new TypeName(candidate.nameToken, new[] { new Generic(element) { typeName = element } }, null) { define = candidate, typeDefine = candidate, isPrebound = true };
				}
				else if (candidate.genericDefines == null && fieldDefine != null && (fieldDefine.getTypeDefine() ?? fieldDefine) == elementDefine)
				{
					made = new TypeName(candidate.nameToken, null, null) { define = candidate, typeDefine = candidate, isPrebound = true };
				}
				if (made == null) continue;

				if (first != null)
					throw new Compiler.Error($"`.{where.toText()}` names {count} fields of `{element.token.toText()}`, and both `{first.nameToken.toText()}` and `{candidate.nameToken.toText()}` declare that many together, so its type is not known: {where.toError()}");
				first = candidate;
				result = made;
			}
		}
		if (result == null)
			throw new Compiler.Error($"`.{where.toText()}` names {count} fields of `{element.token.toText()}`, and no type in the module of `{holder.nameToken.toText()}` declares that many together (`var me.a|b Type`), so it has no type: {where.toError()}");
		return result;
	}

	// `player.rightArm` where `rightArm` is `def me.rightArm = me.body.chest.rightArm`: the path is written out.
	private void expandPathAlias(Module? ownModule, Scope? ownScope)
	{
		for (int depth = 0; depth < 16; ++depth)
		{
			if (this.nodeB is not Name name || name is TypeName || name.isPrebound || this.nodeA.isTypeName()) return;
			var holder = this.nodeA.getTypeDefine();
			holder = holder?.getTypeDefine() ?? holder;
			var alias = holder?.findPathAlias(name.token);
			if (alias == null) return;

			Node inner = this.nodeA;
			for (int i = 0; i + 1 < alias.path.Length; ++i)
			{
				var link = new DotOperator(this.token, inner, new Name(alias.path[i]));
				// A step may itself be an alias.
				link.expandPathAlias(ownModule, ownScope);
				link.resolveMember(ownModule, ownScope, null);
				inner = link;
			}
			this.nodeA = inner;
			this.nodeB = new Name(alias.path[alias.path.Length - 1]);
		}
		throw new Compiler.Error($"The names declared with `def me.name = ...` lead back to each other: {this.token.toError()}");
	}

	private void resolveMember(Module? ownModule, Scope? ownScope, Call? caller)
	{
		// The member is looked up from the scope this expression is written in, through the path on its left.
		var savedAccess = ExtensionAccess.enter(ownScope, this.nodeA);
		try
		{
			this.nodeB.resolveStatements(ownModule, null, this.nodeA, caller);
		}
		finally
		{
			ExtensionAccess.leave(savedAccess);
		}
		if (this.nodeB is Name member and not TypeName)
			AccessAnalysis.validateRead(member.define, AccessAnalysis.userModule(ownModule, ownScope), member.token);
		
		if (caller == null && this.nodeB is Name { define: FuncDefine { isInitializerDefine: true } function } && this.nodeA.isTypeName())
		{
			var target = new DotOperator(this.token, this.nodeA, this.nodeB);
			var initializer = new Call(target, Token.OpenParameter, Token.CloseParameter)
			{
				funcDefine = function,
				isImplicitInitializer = true
			};
			initializer.resolveStatements(ownModule, ownScope, null, null);
			this.implicitInitializer = initializer;
			this.resolvedTypeName = initializer.getTypeName();
			return;
		}
		
		this.resolvedTypeName = this.nodeB.getTypeName()?.substituteGenerics(this.nodeA.getTypeName());
	}

	public override TypeName? getTypeName()
	{
		return this.resolvedTypeName;
	}

	public override TypeDefine? getTypeDefine()
	{
		return this.resolvedTypeName?.getTypeDefine() ?? this.nodeB.getTypeDefine();
	}

	public override bool isTypeName()
	{
		return this.nodeB.isTypeName();
	}

	public override bool hasMemoryAddress()
	{
		if (this.memoryLayoutType != null) return false;
		if (this.implicitInitializer != null) return this.implicitInitializer.hasMemoryAddress();
		return this.nodeB.hasMemoryAddress();
	}

	public override int getPointerDepth(DefineContext context, int depth)
	{
		if (this.resolvedTypeName != null)
		{
			var baseDepth = this.resolvedTypeName.getPointerDepth(context, depth);
			if (this.nodeB is Name { define: VarDefine { flexibleArrayToken: not null } }) return baseDepth + 1;
			
			var resolvedTypeDef = this.resolvedTypeName.getTypeDefine();
			if (resolvedTypeDef != null && resolvedTypeDef.isPointer(context)) return baseDepth;
			
			if (this.nodeB is Name nodeBName && nodeBName.define is DataDefine nodeBData && nodeBData.isIndirectRef(this.resolvedTypeName))
			{
				return baseDepth + 1;
			}
			return baseDepth;
		}
		return this.nodeB.getPointerDepth(context, depth);
	}
}

// ---

internal enum PreviousDrop
{
	None, // Not an assignment that replaces an owner.
	Never, // The target is unset on every path here.
	Always, // The target is set on every path here.
	IfSet // The target is set on some paths only; it starts as nil and is tested.
}

public class BinaryOperator : Operator
{
	private static bool isCastAggregate(TypeDefine? type)
	{
		return type != null && !type.isNumeric && !type.hasAttribute<CAttribute>() &&
			(type.isStruct() || type.isUnion());
	}

	public Node nodeA;
	public Node nodeB;

	public FuncDefine? funcDefine; // Operator Overloading

	// For `=` on an owning local: whether the value it replaces is dropped. Set by the ownership analysis.
	internal PreviousDrop previousDrop;

	// `a + b + c` on texts. The root of a chain holds every operand and the call that makes the result;
	// a chain of literals only is one literal instead.
	internal Call? concatCall;
	internal TextLiteral? foldedLiteral;
	// The chain was written as one formatted text literal, "Hello `name`!".
	internal bool isFormattedText;
	// `target += a + b`: what is appended, in order.
	internal Node[]? appendOperands;

	internal static bool isPlainText(TypeName? typeName)
	{
		if (typeName == null || typeName.hasPointerMarks() || typeName.isWeak() || typeName.hasQuestionMark()) return false;
		var define = typeName.getTypeDefine();
		define = define?.getTypeDefine() ?? define;
		return define != null && define is not GenericDefine && define == Compiler.ezType_Text?.getTypeDefine();
	}

	// True when `node` makes a new `Text` that something must own: a constructor, an `out` result or a `+` chain.
	internal static bool isFreshText(Node node)
	{
		node = TakeAction.unwrapParentheses(node);
		if (node is BinaryOperator { concatCall: not null }) return true;
		if (node is FailHandler failHandler) return isFreshText(failHandler.node);
		if (node is FaultHandler faultHandler) return isFreshText(faultHandler.node);
		if (!isPlainText(node.getTypeName())) return false;
		if (node is DotOperator dot) node = dot.implicitInitializer ?? dot.nodeB;
		if (node is Name { implicitInitializer: not null } name) node = name.implicitInitializer;
		return node is Call call && call.producesOwnerResult;
	}

	private static void addTextOperand(System.Collections.Generic.List<Node> operands, Node node)
	{
		var operand = TakeAction.unwrapParentheses(node);
		if (operand is BinaryOperator { concatCall: not null } inner)
		{
			// The inner chain is part of this one: its own result is never made.
			inner.concatCall.ownerConsumed = true;
			foreach (var innerOperand in inner.concatCall.concatOperands!) addTextOperand(operands, innerOperand);
			return;
		}
		if (operand is BinaryOperator { foldedLiteral: not null } folded) operand = folded.foldedLiteral;

		if (operand is TextLiteral literal && operands.Count != 0 && operands[operands.Count - 1] is TextLiteral previous)
		{
			// Two literals in a row are one literal. C joins adjacent string literals, which keeps their escapes apart.
			var text = previous.token.toText() + " " + literal.token.toText();
			var joined = new Token(new Source(text)) { kind = Token.Kind.TextLiteral, index = 0, last = text.Length, line = previous.token.line };
			operands[operands.Count - 1] = new TextLiteral(joined);
			return;
		}
		operands.Add(operand is TextLiteral ? operand : node);
	}

	private static FuncDefine findTextFunction(string name, int parameterCount, bool isInit)
	{
		var textDefine = Compiler.ezType_Text!.getTypeDefine()!;
		if (textDefine.definition is CodeScope scope && scope.funcDefines != null)
		{
			foreach (var function in scope.funcDefines)
			{
				var isInitFunction = function.keyToken.kind == Token.Kind.InitKeyword;
				if (isInitFunction != isInit) continue;
				if (!isInit && !function.nameToken.isText(name)) continue;
				var count = function.parameters == null ? 0 : function.parameters.Length;
				if (count == parameterCount) return function;
			}
		}
		throw new Compiler.Error($"The library `Text` has no `{name}`, which `+` on text needs." + Compiler.guide("Text"));
	}

	// A text lent to a call lives in a temporary that is dropped after it, so the module needs the finalizer of `Text`.
	internal static void useTextFinalizer(Module? ownModule)
	{
		var textDefine = Compiler.ezType_Text!.getTypeDefine()!;
		if (textDefine.freeFuncDefine != null) useTextFunction(ownModule, textDefine.freeFuncDefine);
	}

	private static void useTextFunction(Module? ownModule, FuncDefine function)
	{
		if (ownModule == null) return;
		ownModule.addUsedFuncDefine(function);
		if (function.ownModule != ownModule) function.isUsedByOtherModules = true;
	}

	// `a + b` and `a += b` where `a` is a `Text`.
	private void resolveTextConcat(Module? ownModule, Scope? ownScope)
	{
		// The right side converts to a text when a conversion from its type is in view.
		if (!isPlainText(this.nodeB.getTypeName()))
			this.nodeB = AutoInit.convert(this.nodeB, Compiler.ezType_Text!.getTypeDefine()!.getTypeName(), ownModule, ownScope, this.token);
		if (!isPlainText(this.nodeB.getTypeName()))
			throw new Compiler.Error($"Cannot add `{this.nodeB.getTypeName()?.token.toText()}` to a `Text`: {this.token.toError()}");

		var isAppend = this.token.kind == Token.Kind.PlusEqualOperator;
		var operands = new System.Collections.Generic.List<Node>();
		if (!isAppend) addTextOperand(operands, this.nodeA);
		addTextOperand(operands, this.nodeB);

		// A fresh operand is owned by the chain, which drops it once its characters are copied.
		foreach (var operand in operands)
		{
			if (isFreshText(operand)) Call.markOwnerConsumed(operand);
		}

		var append = findTextFunction("append", 1, false);
		useTextFunction(ownModule, append);
		useTextFinalizer(ownModule);

		if (isAppend)
		{
			// An operand that could be the target itself must be read before the target changes, so such a
			// chain is built first and appended as one value.
			var direct = true;
			for (int i = 1; i < operands.Count; ++i)
			{
				if (operands[i] is not TextLiteral && !isFreshText(operands[i])) direct = false;
			}
			if (!direct)
			{
				var chain = new BinaryOperator(this.token, operands[0], operands[1]);
				chain.makeConcatCall(ownModule, ownScope, operands);
				chain.concatCall!.ownerConsumed = true;
				operands = new System.Collections.Generic.List<Node> { chain };
			}
			this.appendOperands = operands.ToArray();
			return;
		}

		if (operands.Count == 1 && operands[0] is TextLiteral literal)
		{
			this.foldedLiteral = literal;
			return;
		}
		this.makeConcatCall(ownModule, ownScope, operands);
	}

	private void makeConcatCall(Module? ownModule, Scope? ownScope, System.Collections.Generic.List<Node> operands)
	{
		useTextFunction(ownModule, findTextFunction("reserve", 1, false));
		var textDefine = Compiler.ezType_Text!.getTypeDefine()!;
		var typeName = new Name(Token.Ez_Text) { define = textDefine, isPrebound = true };
		this.concatCall = new Call(typeName, this.token, this.token)
		{
			funcDefine = findTextFunction("init", 0, true),
			isImplicitInitializer = true,
			concatOperands = operands.ToArray()
		};
		useTextFunction(ownModule, this.concatCall.funcDefine);
		this.concatCall.resolveStatements(ownModule, ownScope, null, null);
	}

	public BinaryOperator(Token token, Node nodeA, Node nodeB) : base(token)
	{
		this.nodeA = nodeA;
		this.nodeB = nodeB;
	}

	public override bool isCompileTimeValue()
	{
		switch (this.token.kind)
		{
			case Token.Kind.EqualOperator:
			case Token.Kind.PlusEqualOperator:
			case Token.Kind.MinusEqualOperator:
			case Token.Kind.MultiplyEqualOperator:
			case Token.Kind.DivideEqualOperator:
			case Token.Kind.ModuloEqualOperator:
				return false;
		}
		return this.nodeA.isCompileTimeValue() && this.nodeB.isCompileTimeValue();
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		//this.nodeA.resolveStructure(ownModule, ownScope, null);
		//this.nodeB.resolveStructure(ownModule, ownScope, null);
	}

	// `v.xy = value`, `v.xy *= k`: the fields written, in order, the value they are written from, and its fields in the same order.
	internal Node[]? swizzleTargets;
	internal TypeDefine? modeHost; // `ship.stage = value`: the host whose row moves to the range of the new mode. See `Mode`.
	internal Node? swizzleValue;
	internal System.Collections.Generic.List<VarDefine>? swizzleSources;

	private bool tryResolveSwizzleWrite(Module? ownModule, Scope? ownScope, Call? caller)
	{
		Token? plain = null;
		switch (this.token.kind)
		{
			case Token.Kind.EqualOperator: break;
			case Token.Kind.PlusEqualOperator: plain = Token.PlusOperator; break;
			case Token.Kind.MinusEqualOperator: plain = Token.MinusOperator; break;
			case Token.Kind.MultiplyEqualOperator: plain = Token.MultiplyOperator; break;
			case Token.Kind.DivideEqualOperator: plain = Token.DivideOperator; break;
			default: return false;
		}
		// A field of a swizzle is a field of a copy.
		for (var inner = (this.nodeA as DotOperator)?.nodeA; inner is DotOperator link; inner = link.nodeA)
		{
			if (link.swizzleFields != null)
				throw new Compiler.Error($"`.{((Name)link.nodeB).token.toText()}` is a value made of the fields it names, so writing a part of it would change a copy. Write the field itself, or the swizzle as a whole: {this.token.toError()}");
		}
		if (this.nodeA is not DotOperator { swizzleFields: not null, implicitInitializer: not null } swizzle) return false;

		var fields = swizzle.swizzleFields;
		var written = ((Name)swizzle.nodeB).token;
		if (swizzle.swizzleHeld)
			throw new Compiler.Error($"`.{written.toText()}` follows a computed value here, so writing it would change a copy. Assign the value to a local first: {written.toError()}");
		for (int i = 0; i < fields.Count; ++i)
			for (int j = 0; j < i; ++j)
				if (fields[i] == fields[j])
					throw new Compiler.Error($"`.{written.toText()}` names `{fields[i].nameToken.toText()}` twice, so it can be read and not written: {written.toError()}");

		var type = swizzle.getTypeName();
		var typeDefine = type?.getTypeDefine();
		typeDefine = typeDefine?.getTypeDefine() ?? typeDefine;
		System.Collections.Generic.List<VarDefine>? sources = null;
		if (typeDefine?.definition is CodeScope { varDefines: not null } typeScope)
			foreach (var member in typeScope.varDefines)
				if (member is VarDefine { swizzleGroup: not null } field) { sources = field.swizzleGroup; break; }
		if (type == null || sources == null || sources.Count != fields.Count) return false;

		this.nodeB.resolveStatements(ownModule, ownScope, null, caller);
		Node value;
		if (plain == null)
		{
			this.nodeB = AutoInit.convert(this.nodeB, type, ownModule, ownScope, this.token);
			value = this.nodeB;
		}
		else
		{
			var operatorToken = plain.Value;
			operatorToken.line = this.token.line;
			value = new BinaryOperator(operatorToken, swizzle, this.nodeB);
			value.resolveStatements(ownModule, ownScope, null, null);
		}

		var valueType = value.getTypeName();
		if (valueType == null || valueType.hasPointerMarks() || !UsedGenerics.typeNamesMatch(type, valueType))
			throw new Compiler.Error($"`.{written.toText()}` is a `{type.token.toText()}` of {fields.Count} fields, and the value written to it is a `{valueType?.token.toText()}`: {this.token.toError()}");

		this.swizzleTargets = swizzle.implicitInitializer.arguments;
		foreach (var target in this.swizzleTargets!)
		{
			if (this.token.line >= 0 && isConstTarget(target))
				throw new Compiler.Error($"Cannot assign to a `const` binding: {this.token.toError()}" + Compiler.guide("const"));
			AccessAnalysis.validateWrite(target, AccessAnalysis.userModule(ownModule, ownScope), this.token);
		}
		this.swizzleValue = value;
		this.swizzleSources = sources;
		return true;
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		this.nodeA.resolveStatements(ownModule, ownScope, null, caller);
		if (this.tryResolveSwizzleWrite(ownModule, ownScope, caller)) return;
		var slotInit = this.findAspectSlotInit(ownScope);
		if (slotInit != null) slotInit.isAspectSlotInit = true;
		this.nodeB.resolveStatements(ownModule, ownScope, null, caller);
		if (this.token.kind == Token.Kind.EqualOperator && this.token.line >= 0)
			this.nodeB = AutoInit.convert(this.nodeB, this.nodeA.getTypeName(), ownModule, ownScope, this.token);
		if (this.token.kind == Token.Kind.EqualOperator) BoolRules.validateConversion(this.nodeA.getTypeName(), this.nodeB, this.token);
		if (this.token.kind == Token.Kind.EqualOperator) TraitImpl.validateConversion(this.nodeA.getTypeName(), this.nodeB, this.token);
		if (this.token.kind != Token.Kind.EqualOperator) BoolRules.validateOperands(this.token, this.nodeA, this.nodeB);
		if (this.token.kind != Token.Kind.EqualOperator) Flags.validateOperands(this.token, this.nodeA, this.nodeB);
		if (this.token.kind == Token.Kind.EqualOperator && this.token.line >= 0 && !this.token.isGenerated())
		{
			this.modeHost = Mode.hostOfAssignment(this.nodeA);
			if (this.modeHost != null && this.modeHost.modeFuncDefine != null && ownModule != null)
			{
				ownModule.addUsedFuncDefine(this.modeHost.modeFuncDefine);
				if (this.modeHost.ownModule != ownModule) this.modeHost.modeFuncDefine.isUsedByOtherModules = true;
			}
		}
		// An owner of an `@autoCopy` type takes a copy of a value that keeps its own owner. Re-aiming a `ref` copies nothing.
		if (this.token.kind == Token.Kind.EqualOperator && findRebound(this.nodeA) == null && isOwnerPlace(this.nodeA))
			this.nodeB = AutoCopy.wrap(this.nodeB, this.nodeA.getTypeName(), ownModule, ownScope, this.token);
		if (slotInit != null && slotInit.funcDefine?.ownDefine is TypeDefine slotType && (slotType.isAspect() || slotType.isAspectHost()) &&
			slotInit.funcDefine.keyToken.kind == Token.Kind.InitKeyword)
		{
			var slotField = this.nodeA.findTail<Name>()?.define as VarDefine;
			var fieldType = slotField?.getTypeDefine();
			fieldType = fieldType?.getTypeDefine() ?? fieldType;
			if (slotField == null || !slotField.isMember() || fieldType != slotType || this.nodeA.getTypeName()?.isWeak() == true)
				throw new Compiler.Error($"{(slotType.isAspect() ? "An `aspect`" : $"`{slotType.nameToken.toText()}` holds aspects, so it")} can only be constructed into a field of its own type: {this.token.toError()}" + Compiler.guide("aspect"));
		}
		if (this.token.kind == Token.Kind.CastOperator)
		{
			var source = this.nodeA.getTypeDefine();
			var target = this.nodeB.getTypeDefine();
			if (source != null && target != null && source != target && target.isSameOrDerivedFrom(source))
				throw new Compiler.Error($"Inheritance downcasts are not supported: {this.token.toError()}");
			var sourceType = this.nodeA.getTypeName();
			var targetType = this.nodeB.getTypeName();
			source = source?.getTypeDefine();
			target = target?.getTypeDefine();
			if (this.token.line >= 0 && targetType != null && !targetType.isConst() && isConstTarget(this.nodeA) &&
				target is not GenericDefine && (targetType.hasPointerMarks() || target?.isPointerWhenMember() == true) &&
				TakeAction.unwrapParentheses(this.nodeA) is not Literal &&
				ownScope?.isUnsafeCode() != true)
			{
				throw new Compiler.Error($"A cast that drops `const` is only allowed in `@unsafe` code; mark the enclosing function `@unsafe`: {this.token.toError()}" + Compiler.guide("const"));
			}
			if (sourceType != null && targetType != null && !AutoCastAttribute.allows(sourceType, targetType))
			{
				var sourcePointer = sourceType.getPointerDepth(DefineContext.Function, 0) > 0;
				var targetPointer = targetType.getPointerDepth(DefineContext.Function, 0) > 0;
				if ((!sourcePointer && isCastAggregate(source)) || (!targetPointer && isCastAggregate(target)))
					throw new Compiler.Error($"Cannot cast an aggregate value with `::` without a matching `@autoCast` conversion: {this.token.toError()}" + Compiler.guide("cast"));
				if ((sourcePointer && !targetPointer && target?.hasAttribute<DecimalAttribute>() == true) ||
					(targetPointer && !sourcePointer && source?.hasAttribute<DecimalAttribute>() == true))
					throw new Compiler.Error($"Cannot cast directly between a pointer and a decimal value: {this.token.toError()}");
			}
			return;
		}

		if (this.token.kind == Token.Kind.NilHandlerOperator)
		{
			var leftType = this.nodeA.getTypeName();
			if (leftType == null || !(leftType.isOptional() || leftType.isWeak() || isBoolType(leftType)))
				throw new Compiler.Error($"`??` needs a `Bool`, optional or weak value on its left: {this.token.toError()}" + Compiler.guide("fallback"));
			if (isBoolType(leftType) && !FailHandler.isExit(this.nodeB) && !isBoolType(this.nodeB.getTypeName()))
				throw new Compiler.Error($"`??` on a `Bool` needs a `Bool` fallback or a path-ending statement: {this.token.toError()}" + Compiler.guide("fallback"));
			return;
		}

		if (this.token.kind == Token.Kind.EqualOperator && this.token.line >= 0)
		{
			var value = TakeAction.unwrapParentheses(this.nodeB);
			while (value is FailHandler || value is FaultHandler)
			{
				if (value is FailHandler failHandler) value = TakeAction.unwrapParentheses(failHandler.node);
				else value = TakeAction.unwrapParentheses(((FaultHandler)value).node);
			}
			if (value is DotOperator memberAccess) value = memberAccess.nodeB;
			if (value is Call { baseInitOwner: null, funcDefine: { keyToken.kind: Token.Kind.FuncKeyword, returnDefine: null } callee })
				throw new Compiler.Error($"`{callee.nameToken.toText()}` does not return a value: {this.token.toError()}");
		}

		// A new text compared with another is owned by the comparison, which drops it.
		if (this.token.kind is Token.Kind.IsEqualOperator or Token.Kind.NotEqualOperator &&
			isPlainText(this.nodeA.getTypeName()) && isPlainText(this.nodeB.getTypeName()))
		{
			if (isFreshText(this.nodeA)) Call.markOwnerConsumed(this.nodeA);
			if (isFreshText(this.nodeB)) Call.markOwnerConsumed(this.nodeB);
			var textDefine = Compiler.ezType_Text!.getTypeDefine()!;
			if (textDefine.freeFuncDefine != null) useTextFunction(ownModule, textDefine.freeFuncDefine);
		}

		var operatorKind = this.token.kind;
		switch (operatorKind)
		{
			case Token.Kind.PlusEqualOperator: operatorKind = Token.Kind.PlusOperator; break;
			case Token.Kind.MinusEqualOperator: operatorKind = Token.Kind.MinusOperator; break;
			case Token.Kind.MultiplyEqualOperator: operatorKind = Token.Kind.MultiplyOperator; break;
			case Token.Kind.DivideEqualOperator: operatorKind = Token.Kind.DivideOperator; break;
		}

		// A compound assignment on an instance pointer would move the pointer, where the value was meant.
		var isCompound = operatorKind != this.token.kind || this.token.kind == Token.Kind.ModuloEqualOperator;
		if (isCompound && this.token.line >= 0 && this.nodeA is not Bracket)
		{
			var leftMarks = this.nodeA.getTypeName()?.pointerTokens;
			if (leftMarks != null && leftMarks.Length != 0 && TypeName.findLastArrayMark(leftMarks, leftMarks.Length) != leftMarks.Length - 1)
			{
				var written = this.nodeA.findTail<Name>()?.token.toText() ?? "p";
				throw new Compiler.Error($"`{written}` is an instance pointer (`T*`); to change the value it points at, write `{written}[] {this.token.toText()} ...`. Pointer arithmetic needs an array pointer (`T[]`): {this.token.toError()}");
			}
		}

		var rebound = findRebound(this.nodeA);
		if (rebound != null && this.token.line >= 0)
		{
			var boundName = rebound.nameToken.toText();
			if (operatorKind != this.token.kind || this.token.kind == Token.Kind.ModuloEqualOperator)
				throw new Compiler.Error($"`{boundName}` is a `ref` of a value type, which holds an address; to change the value it refers to, write `{boundName}[] {this.token.toText()} ...`: {this.token.toError()}");

			if (this.token.kind == Token.Kind.EqualOperator)
			{
				var isNil = TakeAction.unwrapParentheses(this.nodeB) is Literal { token.kind: Token.Kind.NoneLiteral };
				if (!isNil && !this.nodeB.hasMemoryAddress())
					throw new Compiler.Error($"`=` re-aims the `ref` `{boundName}`, so the right side must be a variable, field or element; to assign the value it refers to, write `{boundName}[] = ...`: {this.token.toError()}" + Compiler.guide("ref"));
				validateRebindLifetime(rebound, this.nodeB, this.token);
				recordBorrowSource(rebound, this.nodeB);
				if (AccessAnalysis.refersToLiteral(this.nodeB)) rebound.refersToLiteral = true;

				// The binding now may refer to a place its module cannot write.
				var blocked = AccessAnalysis.findBlocked(this.nodeB, AccessAnalysis.userModule(ownModule, ownScope));
				if (blocked != null && rebound.readOnlySource == null && this.nodeA.getTypeName()?.isConst() != true) rebound.readOnlySource = blocked;
				if (rebound.borrowedCall == null && this.nodeA.getTypeName()?.isConst() != true) rebound.borrowedCall = AccessAnalysis.findBorrowedCall(this.nodeB);
			}
		}

		if (operatorKind != this.token.kind && this.token.line >= 0 && isConstTarget(this.nodeA))
		{
			throw new Compiler.Error($"Cannot assign to a `const` binding: {this.token.toError()}" + Compiler.guide("const"));
		}

		if (this.token.kind is Token.Kind.EqualOperator or Token.Kind.PlusEqualOperator or Token.Kind.MinusEqualOperator or
			Token.Kind.MultiplyEqualOperator or Token.Kind.DivideEqualOperator or Token.Kind.ModuloEqualOperator)
		{
			if (rebound == null) AccessAnalysis.validateWrite(this.nodeA, AccessAnalysis.userModule(ownModule, ownScope), this.token);
		}

		var isMathOp = false;
		switch (operatorKind)
		{
			case Token.Kind.PlusOperator:
			case Token.Kind.MinusOperator:
			case Token.Kind.MultiplyOperator:
			case Token.Kind.DivideOperator:
				isMathOp = true;
				break;
		}

		if (operatorKind is Token.Kind.IsEqualOperator or Token.Kind.NotEqualOperator && this.token.line >= 0) this.resolveEquality(ownModule);

		if (isMathOp)
		{
			var nodeATypeDef = this.nodeA.getTypeDefine()?.getTypeDefine(); // HACK TODO: Make `getActualTypeDefine()` to find aliased type.
			if (nodeATypeDef == null) throw new Compiler.Error($"Node A has no type definition - {token.toError()}");

			var nodeBTypeDef = this.nodeB.getTypeDefine()?.getTypeDefine(); // HACK TODO: Make `getActualTypeDefine()` to find aliased type.
			if (nodeBTypeDef == null) throw new Compiler.Error($"Node B has no type definition - {token.toError()}");

			if (nodeATypeDef is GenericDefine) return;
			if (operatorKind == Token.Kind.PlusOperator && isPlainText(this.nodeA.getTypeName()))
			{
				this.resolveTextConcat(ownModule, ownScope);
				return;
			}
			if (nodeATypeDef.isNumeric)
			{
				if (!nodeBTypeDef.isNumeric && nodeBTypeDef is not GenericDefine)
					throw new Compiler.Error($"No matching operator with a return value - {token.toError()}");
			}
			else
			{
				if (this.isCompileTimeValue())
					throw new Compiler.Error($"Compile-time arithmetic requires numeric operands: {this.token.toError()}");
				// Look for operator functions on this type or its base types.
				FuncDefine? operDefine = null;
				var searchTypeDef = nodeATypeDef;
				while (searchTypeDef != null && operDefine == null)
				{
					if (searchTypeDef.definition is CodeScope nodeAScope)
					{
						operDefine = nodeAScope.findOperatorFuncDefine(operatorKind, nodeATypeDef, nodeBTypeDef, this.nodeA.getTypeName());
					}
					searchTypeDef = searchTypeDef.getBaseDefine();
				}

				if (operDefine == null || operDefine.returnDefine == null) throw new Compiler.Error($"No matching operator with a return value - {token.toError()}");

				this.funcDefine = operDefine;
				ownModule!.addUsedFuncDefine(this.funcDefine);
				if (operDefine.ownModule != ownModule) operDefine.isUsedByOtherModules = true;
			}
		}
		else
		{
			if (this.token.kind == Token.Kind.EqualOperator)
			{
				if (this.token.line >= 0 && this.nodeA.getTypeName() is TypeName assignmentType)
				{
					DataDefine.validateNilAssignment(assignmentType, this.nodeB, this.token);
					DecimalLiteral.validateConversion(this.nodeB, assignmentType, this.token);
					TypeName.validatePointerKinds(assignmentType, this.nodeB, this.token);
					var assignedData = this.nodeA.findTail<Name>()?.define as DataDefine;
					var assignBinds = assignedData != null && this.nodeA is Name && assignedData.bindsToSource(assignmentType);
					TypeName.validateConst(assignmentType, this.nodeB, assignBinds, this.token);
				}
				if (this.token.line >= 0 &&
					TakeAction.unwrapParentheses(this.nodeB) is not Literal { token.kind: Token.Kind.NoneLiteral } &&
					this.nodeA.getTypeName() is TypeName target && this.nodeB.getTypeName() is TypeName source)
				{
					var owner = target.findGenericOwner() ?? source.findGenericOwner();
					owner?.recordGenericAssignment(target, source, this.token);
				}
				if (this.token.line >= 0 && isConstAssignment(this.nodeA))
				{
					throw new Compiler.Error($"Cannot assign to a `const` binding: {this.token.toError()}" + Compiler.guide("const"));
				}

				if (this.token.line >= 0) FreeScope.validateRefEscape(this.nodeA, this.nodeB, ownScope, this.token);

				if (this.nodeA.findTail<Name>()?.define is GenericDefine { valueType: not null })
				{
					throw new Compiler.Error($"Cannot assign to a generic `def` parameter: {this.token.toError()}" + Compiler.guide("def"));
				}

				if (this.nodeA.findTail<Name>()?.define is DataDefine targetData)
				{
					// `r[] = value` assigns the value a `ref` points at, which is an owner's storage.
					var targetKind = targetData.getEffectiveKeyKind();
					if (TakeAction.unwrapParentheses(this.nodeA) is Bracket { isValueOf: true }) targetKind = Token.Kind.VarKeyword;
					CopyAction.validateOwningTarget(this.nodeB, targetKind);
					if (Call.isOwningKind(targetKind) && this.nodeA.getTypeName()?.isWeak() != true)
						Call.markOwnerConsumed(this.nodeB);

					// TODO: Make divide up this giant if condition logic!
					if (this.token.line >= 0 && !targetData.hasAttribute<UnsafeAttribute>() &&
						this.nodeA.getTypeName() is TypeName owningType && !owningType.isWeak() && !owningType.hasPointerMarks() &&
						owningType.getTypeDefine() is TypeDefine ownerType && (
							ownerType.getTypeDefine() ?? ownerType).isOwningModifierAllowed() &&
							targetKind is Token.Kind.VarKeyword or Token.Kind.OutKeyword or Token.Kind.InKeyword && (
								TakeAction.unwrapParentheses(this.nodeB) is DotOperator ||
								this.nodeA is DotOperator
							) &&
							TakeAction.tryImplicitTake(this.nodeB, ownModule, (ownScope as CodeScope)?.owner as KeyDefine, ownScope as CodeScope, this.token) is TakeAction move
						)
					{
						this.nodeB = move;
					}

					if (targetData is VarDefine targetVar)
					{
						if (targetVar.isDef())
						{
							throw new Compiler.Error($"Cannot assign to `def` constant: {this.token.toError()}" + Compiler.guide("def"));
						}

						if (this.token.line >= 0 && !targetVar.isCompilerGenerated && targetVar.isMember() && targetVar.isAspect() &&
							!this.isAspectConstruction(ownScope))
						{
							throw new Compiler.Error($"Cannot overwrite an `entity`'s owned `aspect` member directly; mutate its fields instead: {this.token.toError()}" + Compiler.guide("entity"));
						}
					}
				}
			}

			// TODO: Check for condition operators (<, >, <=, >=, !=, ==) and assignment operator (=) are matching types.
		}
	}

	// `me.field = Aspect(args)` inside an `init`: the aspect is built in its slot.
	private bool isAspectConstruction(Scope? ownScope)
	{
		var call = this.findAspectSlotInit(ownScope);
		return call != null && call.funcDefine?.ownDefine is TypeDefine constructed && constructed.isAspect();
	}

	// The call in `me.field = Call(args)` (optionally with `!?`) directly inside an `entity` `init`.
	private Call? findAspectSlotInit(Scope? ownScope)
	{
		if (this.token.kind != Token.Kind.EqualOperator) return null;
		// `me.place`, or a field of a node of `me`: `me.body.chest.place`.
		if (this.nodeA is not DotOperator target) return null;
		var holder = target.nodeA;
		while (holder is DotOperator { nodeB: Name { define: VarDefine step } } outer && step.getTypeDefine()?.nodeHost != null)
			holder = outer.nodeA;
		if (holder is not Name { isMe: true }) return null;

		var value = TakeAction.unwrapParentheses(this.nodeB);
		if (value is FailHandler failHandler) value = TakeAction.unwrapParentheses(failHandler.node);
		if (value is not Call call) return null;

		var scope = ownScope;
		while (scope?.owner is { } ownerNode && ownerNode is not FuncDefine && ownerNode.ownScope != scope)
			scope = ownerNode.ownScope;
		if (scope?.owner is not FuncDefine { keyToken.kind: Token.Kind.InitKeyword, ownDefine: TypeDefine owner }) return null;
		if (!owner.isEntity() && !owner.isObject() && !owner.isPiece()) return null;
		return call;
	}

	// `const` protects content, not the binding: a `const` pointer can be rebound unless it is reached through `const` storage.
	private static bool isConstAssignment(Node target)
	{
		target = TakeAction.unwrapParentheses(target);
		if (findRebound(target) is DataDefine and not ParamDefine { isSpecializationParameter: true }) return false; // Re-aimed, not written.
		var type = target.getTypeName();
		if (type == null || !type.isConst() || !type.hasPointerMarks()) return isConstTarget(target);
		if (target.findTail<Name>()?.define is ParamDefine { isSpecializationParameter: true }) return true;
		if (target is DotOperator dot) return isConstTarget(dot.nodeA);
		if (target is Bracket bracket) return isConstTarget(bracket.node);
		return false;
	}

	// The `ref` of an inline type that `=` re-aims when `target` names it, or null. A `ref` holds an address in every category.
	// True when assigning to `target` stores a value in an owner: a `var`, `out` or `in` binding, a field, or `r[]`.
	private static bool isOwnerPlace(Node target)
	{
		target = TakeAction.unwrapParentheses(target);
		if (target is Bracket bracket) return bracket.isValueOf;
		var name = target as Name;
		if (target is DotOperator dot) name = dot.nodeB as Name;
		if (name == null || name is TypeName || name.define is not DataDefine data) return false;
		return !data.isRef();
	}

	internal static DataDefine? findRebound(Node target)
	{
		target = TakeAction.unwrapParentheses(target);
		if (target is not Name { isMe: false } name || name is TypeName) return null;
		if (name.define is not DataDefine data || data.nameToken.kind == Token.Kind.MeKeyword) return null;
		if (data is VarDefine variable && !variable.isLocal()) return null;
		if (data is ReturnDefine) return null;
		return data.isIndirectRef(name.getTypeName()) ? data : null;
	}

	// A `ref` re-aimed at a local of an inner scope would outlive what it refers to.
	// The local or parameter whose own storage `place` is part of (`a`, `a.b.c` through inline fields), or null.
	internal static DataDefine? findStorageRoot(Node place)
	{
		Node root = TakeAction.unwrapParentheses(place);
		while (root is DotOperator dot)
		{
			// A member reached through a reference is storage that the local does not hold. So is what a `ref` field refers to.
			if (dot.nodeB is Name { define: DataDefine member } && member.isRef()) return null;
			var ownerType = dot.nodeA.getTypeName();
			var ownerDefine = ownerType?.getTypeDefine();
			ownerDefine = ownerDefine?.getTypeDefine() ?? ownerDefine;
			if (ownerType == null || ownerType.isWeak() || ownerType.hasPointerMarks() || ownerDefine == null || ownerDefine.isPointerWhenMember()) return null;
			root = TakeAction.unwrapParentheses(dot.nodeA);
		}
		if (root is not Name { isMe: false, define: DataDefine data } name || name is TypeName) return null;
		if (data is VarDefine variable && !variable.isLocal()) return null;
		if (data is ReturnDefine) return null;
		if (data.isIndirectRef(data.getTypeName())) return null; // Another borrow: it refers to storage further out.
		return data;
	}

	// A `ref` of an inline type bound to an owner's storage dangles once that owner is moved or freed.
	internal static void recordBorrowSource(DataDefine borrow, Node source)
	{
		var root = findStorageRoot(source);
		if (root == null) return;
		if (borrow.borrowSources == null) borrow.borrowSources = new System.Collections.Generic.List<DataDefine>();
		if (!borrow.borrowSources.Contains(root)) borrow.borrowSources.Add(root);
	}

	private static void validateRebindLifetime(DataDefine rebound, Node source, Token token)
	{
		if (findStorageRoot(source) is not VarDefine local) return;

		var targetScope = rebound.ownScope;
		if (rebound is ParamDefine) return; // Checked by the scope walk below only for locals.
		for (var scope = targetScope; scope != null; scope = scope.owner?.ownScope)
		{
			if (scope == local.ownScope) return;
			if (scope.owner is FuncDefine) break;
		}
		throw new Compiler.Error($"`{rebound.nameToken.toText()}` would outlive `{local.nameToken.toText()}`, which is declared in an inner scope: {token.toError()}");
	}

	internal static bool isConstTarget(Node node)
	{
		node = TakeAction.unwrapParentheses(node);
		if (node.getTypeName()?.isConst() == true) return true;
		if (node.findTail<Name>()?.define is ParamDefine { isSpecializationParameter: true }) return true;
		if (node is DotOperator dot) return isConstTarget(dot.nodeA);
		if (node is Bracket { indexCall: not null } indexed) return isConstTarget(indexed.node); // An index operator reaches into its receiver.
		if (node is Bracket and not Call) return isConstTarget(((Bracket)node).node); // So does a raw index.
		return false;
	}

	private static bool isReference(TypeName name)
	{
		return name.hasPointerMarks() || name.isWeak() || name.hasQuestionMark();
	}

	// `a == b` and `a != b` on values of a type that declares `==`, or of a type parameter that is `Equal`,
	// call that function. References, numbers, `Bool`, enums and `Text` compare as they always have.
	private void resolveEquality(Module? ownModule)
	{
		var left = TakeAction.unwrapParentheses(this.nodeA);
		var right = TakeAction.unwrapParentheses(this.nodeB);
		if (left is Literal { token.kind: Token.Kind.NoneLiteral } || right is Literal { token.kind: Token.Kind.NoneLiteral }) return;
		var aName = this.nodeA.getTypeName();
		var bName = this.nodeB.getTypeName();
		if (aName == null || bName == null || isReference(aName) || isReference(bName)) return;
		var a = aName.getTypeDefine();
		a = a?.getTypeDefine() ?? a;
		var b = bName.getTypeDefine();
		b = b?.getTypeDefine() ?? b;
		if (a == null || b == null) return;

		if (a is GenericDefine parameter)
		{
			if (parameter.valueType != null || b.isNumeric) return;
			if (parameter.getBuiltInConstraint() == GenericDefine.BuiltIn.Numeric) return;
			var trait = parameter.getConstraintTrait();
			var declared = trait?.findEqualOperator();
			if (declared == null)
				throw new Compiler.Error($"`{this.token.toText()}` needs to know that `{parameter.nameToken.toText()}` can be compared. Declare the type parameter as `{parameter.nameToken.toText()} Equal`: {this.token.toError()}");
			if (b != a)
				throw new Compiler.Error($"`{this.token.toText()}` compares two values of `{parameter.nameToken.toText()}`: {this.token.toError()}");
			this.funcDefine = declared;
			return;
		}
		if (b is GenericDefine || a.isNumeric || a.isBoolean || a.isEnum() || a.isTrait()) return;
		if (isPlainText(aName)) return;

		FuncDefine? found = null;
		for (TypeDefine? search = a; search != null && found == null; search = search.getBaseDefine())
		{
			if (search.definition is CodeScope scope) found = scope.findOperatorFuncDefine(Token.Kind.IsEqualOperator, a, b, aName);
		}
		if (found != null)
		{
			if (found.getTypeDefine() != Compiler.ezType_Bool)
				throw new Compiler.Error($"`==` of `{a.nameToken.toText()}` must return a `Bool` ({found.nameToken.toError()}): {this.token.toError()}");
			this.funcDefine = found;
			ownModule!.addUsedFuncDefine(found);
			if (found.ownModule != ownModule) found.isUsedByOtherModules = true;
			return;
		}

		// An `object` or `entity` without `==` compares as the instance. A `struct` of plain values compares field
		// by field. Any other value type has nothing to compare with.
		if (a.isAlias() || a.hasAttribute<CAttribute>()) return;
		if (b == a && TypeDefine.comparesByFields(aName)) return;
		if (a.isStruct() || a.isUnion() || a.isTuple() || a.keyToken.kind == Token.Kind.PieceKeyword)
		{
			var name = a.nameToken.toText();
			var other = b == a ? name : b.nameToken.toText();
			var why = (a.isStruct() || a.keyToken.kind == Token.Kind.PieceKeyword) && b == a ? $" The compiler compares a `{a.keyToken.toText()}` by its fields only when each one compares, and one of these does not." : "";
			throw new Compiler.Error($"`{name}` has no `==` for a `{other}`.{why} Declare `func me == (other {other}) Bool` in `{name}`: {this.token.toError()}");
		}
	}

	public override TypeName? getTypeName()
	{
		if (this.funcDefine != null)
		{
			if (this.funcDefine.nameToken.kind == Token.Kind.IsEqualOperator) return Compiler.ezType_Bool?.getTypeName();
			return this.funcDefine.getTypeName()?.substituteGenerics(this.nodeA.getTypeName());
		}

		if (this.token.kind == Token.Kind.CastOperator) return this.nodeB.getTypeName();
		if (this.concatCall != null || this.foldedLiteral != null) return Compiler.ezType_Text!.getTypeDefine()!.getTypeName();
		if (this.token.kind == Token.Kind.NilHandlerOperator)
		{
			var sideType = this.nilHandlerSide().getTypeName();
			// `a ?? <exit>` continues only with a value, so the result is no longer optional.
			if (sideType != null && sideType.hasQuestionMark() && FailHandler.isExit(this.nodeB))
			{
				var required = new TypeName(sideType.token, sideType.genericArgs, sideType.pointerTokens, null, sideType.qualifierTokens);
				required.define = sideType.define;
				required.typeDefine = sideType.typeDefine;
				required.usedGenerics = sideType.usedGenerics;
				return required;
			}
			return sideType;
		}
		return this.isBooleanResult() ? Compiler.ezType_Bool?.getTypeName() : this.getArithmeticType() ?? this.nodeA.getTypeName();
	}

	public override TypeDefine? getTypeDefine()
	{
		if (this.funcDefine != null)
		{
			if (this.funcDefine.nameToken.kind == Token.Kind.IsEqualOperator) return Compiler.ezType_Bool;
			return this.funcDefine.getTypeDefine();
		}

		if (this.token.kind == Token.Kind.CastOperator) return this.nodeB.getTypeDefine();
		if (this.token.kind == Token.Kind.NilHandlerOperator) return this.nilHandlerSide().getTypeDefine();
		return this.isBooleanResult() ? Compiler.ezType_Bool : this.getArithmeticType()?.getTypeDefine() ?? this.nodeA.getTypeDefine();
	}

	private TypeName? getArithmeticType()
	{
		if (this.token.kind is not (Token.Kind.PlusOperator or Token.Kind.MinusOperator or
			Token.Kind.MultiplyOperator or Token.Kind.DivideOperator or Token.Kind.ModuloOperator or
			Token.Kind.BitAndOperator or Token.Kind.BitOrOperator)) return null;
		
		var left = this.nodeA.getTypeName();
		var right = this.nodeB.getTypeName();
		if (left == null || right == null || left.hasDecorations() || right.hasDecorations()) return null;
		
		var leftType = left.getTypeDefine()?.getTypeDefine();
		var rightType = right.getTypeDefine()?.getTypeDefine();
		if (leftType?.isNumeric != true || rightType?.isNumeric != true) return null;

		var leftInteger = leftType.getAttribute<IntegerAttribute>();
		var rightInteger = rightType.getAttribute<IntegerAttribute>();
		var leftSize = MemoryLayout.resolve(left).size;
		var rightSize = MemoryLayout.resolve(right).size;
		if (leftInteger == null) return rightInteger != null || leftSize >= rightSize ? left : right;
		if (rightInteger == null) return right;

		// Narrow integer operands undergo C integer promotion before arithmetic.
		if (leftSize < 4)
		{
			left = Compiler.ezType_Int32!.getTypeName()!;
			leftSize = 4;
		}
		
		if (rightSize < 4)
		{
			right = Compiler.ezType_Int32!.getTypeName()!;
			rightSize = 4;
		}
		
		if (leftSize != rightSize) return leftSize > rightSize ? left : right;
		var leftUnsigned = left.getTypeDefine()?.getTypeDefine()?.getAttribute<IntegerAttribute>()?.signed == false;
		var rightUnsigned = right.getTypeDefine()?.getTypeDefine()?.getAttribute<IntegerAttribute>()?.signed == false;
		return !leftUnsigned && rightUnsigned ? right : left;
	}

	// `a ?? b` has the type of its fallback; a `nil` fallback keeps the type of the left side.
	private Node nilHandlerSide()
	{
		if (TakeAction.unwrapParentheses(this.nodeB) is Literal { token.kind: Token.Kind.NoneLiteral }) return this.nodeA;
		if (FailHandler.isExit(this.nodeB)) return this.nodeA;
		return this.nodeB;
	}

	internal static bool isBoolType(TypeName? type)
	{
		if (type == null || type.isOptional() || type.isWeak() || type.hasPointerMarks()) return false;
		var define = type.getTypeDefine();
		define = define?.getTypeDefine() ?? define;
		return define != null && define == Compiler.ezType_Bool?.getTypeDefine();
	}

	private bool isBooleanResult()
	{
		return this.token.kind is Token.Kind.AndKeyword or Token.Kind.OrKeyword or
			Token.Kind.IsEqualOperator or Token.Kind.NotEqualOperator or Token.Kind.LessThanOperator or
			Token.Kind.LessThanOrEqualOperator or Token.Kind.GreaterThanOperator or Token.Kind.GreaterThanOrEqualOperator;
	}

	public override bool isTypeName() { return false; }

	public override bool hasMemoryAddress()
	{
		// `a ?? b` selects one of two existing values.
		if (this.token.kind == Token.Kind.NilHandlerOperator) return this.nodeA.hasMemoryAddress() && (FailHandler.isExit(this.nodeB) || this.nodeB.hasMemoryAddress());
		return this.foldedLiteral != null; // A chain of literals is one literal.
	}

	public override int getPointerDepth(DefineContext context, int depth)
	{
		if (this.funcDefine != null)
			return this.funcDefine.getPointerDepth(context, depth);

		if (this.token.kind == Token.Kind.CastOperator)
			return this.nodeB.getPointerDepth(context, depth);
		
		var nodeADepth = this.nodeA.getPointerDepth(context, depth);
		if (this.nodeA is Name nameA && nameA.define is DataDefine dataA && dataA.isIndirectRef())
		{
			return nodeADepth - 1;
		}
		return nodeADepth;
	}
}

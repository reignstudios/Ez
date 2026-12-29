namespace Ez;

using System.Collections.Generic;

// The generated code of a host with a mode. See `Mode` for how the rows are laid out.
public partial class TypeDefine
{
	public bool isMode() { return this.keyToken.kind == Token.Kind.EnumKeyword && this.hasAttribute<ModeAttribute>(); }

	internal VarDefine? modeField; // On a host: its field of a `@mode` enum.
	internal FuncDefine? modeFuncDefine; // On a host: `_mode`, which moves the row of an instance to the range of its mode.

	internal TypeDefine? modeEnum() { return this.modeField == null ? null : Mode.typeOf(this.modeField.getTypeName()); }
	internal int modeCount() { return this.modeField == null ? 0 : Mode.valueCount(this.modeEnum()!); }

	private static Node modeNumber(int value) { return new IntegerLiteral(Token.IntLiteral(value.ToString())); }
	private static Node modeName(Token name) { return new Name(name); }
	private static Node modeIntType() { return new TypeName(Token.Ez_Int, null, null); }

	private Node modeIndex() { return heapMember(Token.MeKeyword, this.indexToken().toText()); }

	private void injectMode()
	{
		if (this.ownModule == null || this.definition is not CodeScope code) return;
		this.modeField = Mode.findField(this);
		if (this.modeField == null || this.modeFuncDefine == null) return;
		if (this.modeFuncDefine.definition is not CodeScope body) return;
		Compiler.usesModes = true;

		var count = this.modeCount();
		for (var range = 1; range < count; ++range)
		{
			var start = code.injectVarDefine(Mode.startToken(range), Compiler.ezType_Int!.nameToken, null, this.ownModule, this, true);
			start.resolveStructure(this.ownModule, code, null);
		}
		foreach (var name in new[] { Mode.at_NameToken, Mode.held_NameToken })
		{
			var field = code.injectVarDefine(name, Compiler.ezType_UInt8!.nameToken, null, this.ownModule, this, false);
			field.resolveStructure(this.ownModule, code, null);
		}

		var function = this.modeFuncDefine;
		var toToken = Token.Name("_to");
		var atToken = Token.Name("_at");

		// Inside a `free { }` the move waits: the instance goes on the list and the function returns.
		body.addNode(new ModeRuntime(false, new Name(Token.MeKeyword), heapMember(Token.MeKeyword, Mode.held_NameToken.toText()), function));
		body.addNode(assign(heapMember(Token.MeKeyword, Mode.held_NameToken.toText()), modeNumber(0)));

		// Ez: `var _to Int = (count - 1) - Int::me.stage`, `var _at Int = Int::me._modeAt`
		body.addNode(new VarDefine(
			this.ownModule, function, body, Token.VarKeyword, null, toToken, modeIntType(), null,
			new Assignment(Token.EqualOperator, new BinaryOperator(
				Token.MinusOperator,
				modeNumber(count - 1),
				new BinaryOperator(Token.CastOperator, heapMember(Token.MeKeyword, this.modeField.nameToken.toText()), modeIntType())))) { isCompilerGenerated = true });
		body.addNode(new VarDefine(
			this.ownModule, function, body, Token.VarKeyword, null, atToken, modeIntType(), null,
			new Assignment(Token.EqualOperator, new BinaryOperator(Token.CastOperator, heapMember(Token.MeKeyword, Mode.at_NameToken.toText()), modeIntType()))) { isCompilerGenerated = true });

		var move = new LocalScope();
		body.addNode(new IfAction(this.ownModule, function, body, Token.IfKeyword, new BinaryOperator(Token.NotEqualOperator, modeName(toToken), modeName(atToken)), move));

		// The row is kept in the spare slot at `count` while the rows between the two ranges close up over its place.
		foreach (var slot in this.aspectSlots())
		{
			var array = Token.Name(slot.arrayName);
			move.addNode(assign(ecsSlot(array, new Name(entityCount_NameToken)), ecsSlot(array, this.modeIndex())));
		}

		// Toward the end: each range between gives its last row to the gap, and starts one row sooner.
		for (var range = 1; range < count; ++range)
		{
			var inner = this.modeStepScope(function, move, new BinaryOperator(Token.LessThanOperator, modeName(atToken), modeNumber(range)),
				new BinaryOperator(Token.LessThanOrEqualOperator, modeNumber(range), modeName(toToken)));
			this.injectModeStep(function, inner, range, true);
		}
		// Toward the start: each range between gives its first row to the gap, and starts one row later.
		for (var range = count - 1; range >= 1; --range)
		{
			var inner = this.modeStepScope(function, move, new BinaryOperator(Token.LessThanOperator, modeName(toToken), modeNumber(range)),
				new BinaryOperator(Token.LessThanOrEqualOperator, modeNumber(range), modeName(atToken)));
			this.injectModeStep(function, inner, range, false);
		}

		// The gap is in the new range now: the row goes in.
		move.addNode(assign(ecsSlot(entityArray_NameToken, this.modeIndex()), new Name(Token.MeKeyword)));
		foreach (var slot in this.aspectSlots())
		{
			var array = Token.Name(slot.arrayName);
			move.addNode(assign(ecsSlot(array, this.modeIndex()), ecsSlot(array, new Name(entityCount_NameToken))));
			move.addNode(assign(slotMember(Token.MeKeyword, slot), ecsSlot(array, this.modeIndex())));
		}
		move.addNode(assign(
			heapMember(Token.MeKeyword, Mode.at_NameToken.toText()),
			new BinaryOperator(Token.CastOperator, modeName(toToken), new TypeName(Compiler.ezType_UInt8!.nameToken, null, null) { define = Compiler.ezType_UInt8, isPrebound = true })));

		body.resolveStructure(this.ownModule, code);
	}

	// Ez: `if first { if second { ... } }`
	private LocalScope modeStepScope(FuncDefine function, LocalScope scope, Node first, Node second)
	{
		var outer = new LocalScope();
		scope.addNode(new IfAction(this.ownModule, function, scope, Token.IfKeyword, first, outer));
		var inner = new LocalScope();
		outer.addNode(new IfAction(this.ownModule, function, outer, Token.IfKeyword, second, inner));
		return inner;
	}

	// One range passes the gap on. The gap is at `me.index`, which is free to say so: the instance has no row there now.
	// - `toEnd`: the last row of the range before `range` fills the gap, and `range` starts one row sooner.
	// - otherwise: the first row of `range` fills the gap, and `range` starts one row later.
	private void injectModeStep(FuncDefine function, LocalScope scope, int range, bool toEnd)
	{
		var fromToken = Token.Name("_from");
		Node from = modeName(Mode.startToken(range));
		if (toEnd) from = new BinaryOperator(Token.MinusOperator, from, modeNumber(1));
		scope.addNode(new VarDefine(
			this.ownModule, function, scope, Token.VarKeyword, null, fromToken, modeIntType(), null,
			new Assignment(Token.EqualOperator, from)) { isCompilerGenerated = true });

		var fill = new LocalScope();
		scope.addNode(new IfAction(this.ownModule, function, scope, Token.IfKeyword, new BinaryOperator(Token.NotEqualOperator, modeName(fromToken), this.modeIndex()), fill));
		this.injectRowMove(function, fill, modeName(fromToken));

		scope.addNode(assign(this.modeIndex(), modeName(fromToken)));
		Node start = modeName(fromToken);
		if (!toEnd) start = new BinaryOperator(Token.PlusOperator, start, modeNumber(1));
		scope.addNode(assign(modeName(Mode.startToken(range)), start));
	}

	// The row at `from` moves into the gap at `me.index`.
	private void injectRowMove(FuncDefine function, LocalScope scope, Node from)
	{
		Node source() { return from is Name name ? new Name(name.token) : from; }

		scope.addNode(
			new VarDefine(
				this.ownModule, function, scope, this.isPiece() ? Token.RefKeyword : Token.VarKeyword, null,
				entityMove_NameToken,
				new TypeName(this.nameToken, null, null) { define = this }, null,
				new Assignment(Token.EqualOperator, ecsSlot(entityArray_NameToken, source()))) { isCompilerGenerated = true }
		);
		scope.addNode(assign(ecsSlot(entityArray_NameToken, this.modeIndex()), ecsSlot(entityArray_NameToken, source())));
		scope.addNode(assign(heapMember(entityMove_NameToken, this.indexToken().toText()), this.modeIndex()));
		foreach (var slot in this.aspectSlots())
		{
			var array = Token.Name(slot.arrayName);
			scope.addNode(assign(ecsSlot(array, this.modeIndex()), ecsSlot(array, source())));
			scope.addNode(assign(slotMember(entityMove_NameToken, slot), ecsSlot(array, this.modeIndex())));
		}
	}

	// Before the row of `me` is removed: it is taken off the list of held moves, and the gap it leaves is passed to
	// the last range, where the removal that follows fills it with the last row of the type.
	private void injectModeRemoval(CodeScope scope, FuncDefine destructor)
	{
		if (this.modeField == null || this.modeFuncDefine == null) return;
		scope.addNode(new ModeRuntime(true, new Name(Token.MeKeyword), heapMember(Token.MeKeyword, Mode.held_NameToken.toText()), this.modeFuncDefine));

		var atToken = Token.Name("_modeRange");
		var all = scope;
		all.addNode(new VarDefine(
			this.ownModule, destructor, all, Token.VarKeyword, null, atToken, modeIntType(), null,
			new Assignment(Token.EqualOperator, new BinaryOperator(Token.CastOperator, heapMember(Token.MeKeyword, Mode.at_NameToken.toText()), modeIntType()))) { isCompilerGenerated = true });
		for (var range = 1; range < this.modeCount(); ++range)
		{
			var inner = new LocalScope();
			all.addNode(new IfAction(this.ownModule, destructor, all, Token.IfKeyword, new BinaryOperator(Token.LessThanOperator, modeName(atToken), modeNumber(range)), inner));
			this.injectModeStep(destructor, inner, range, true);
		}
	}

	// A new instance is appended, so its row is in the last range: the first value of the enum.
	private Node[] modeRegistrationNodes(Token instance)
	{
		if (this.modeField == null) return [];
		var first = ((EnumScope)this.modeEnum()!.definition!).valueDefines![0];
		return
		[
			assign(heapMember(instance, Mode.at_NameToken.toText()), modeNumber(this.modeCount() - 1)),
			assign(heapMember(instance, Mode.held_NameToken.toText()), modeNumber(0)),
			assign(
				heapMember(instance, this.modeField.nameToken.toText()),
				new DotOperator(Token.DotOperator, new TypeName(this.modeEnum()!.nameToken, null, null) { define = this.modeEnum(), isPrebound = true }, new Name(first.nameToken)))
		];
	}
}

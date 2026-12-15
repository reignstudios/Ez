namespace Ez;

using System.Collections.Generic;

// Symbol spelling is shared with the old writer while both paths exist.
internal interface IrNames
{
	string functionSymbol(FuncDefine function);
	string globalSymbol(VarDefine variable);
}

// Migration scaffolding: raised when a function uses something the lowering pass does not cover yet.
// The caller falls back to the old writer. Removed with the fallback in step 1h.
internal sealed class IrUnsupported(string reason) : System.Exception(reason) { }

// Turns one resolved function into IR. It never modifies the AST.
internal sealed class Lowering
{
	private readonly IrNames names;
	private readonly Dictionary<TypeDefine, IrType> types = new();

	private IrFunction function = null!;
	private List<IrStatement> statements = null!;
	private readonly Dictionary<NamedDefine, IrLocal> locals = new();
	private readonly HashSet<string> usedNames = new();
	private readonly List<int> loops = new();

	internal string? fallbackReason;

	internal Lowering(IrNames names)
	{
		this.names = names;
	}

	internal IrFunction? tryLowerFunction(FuncDefine funcDef)
	{
		this.fallbackReason = null;
		try
		{
			return this.lowerFunction(funcDef);
		}
		catch (IrUnsupported unsupported)
		{
			this.fallbackReason = unsupported.Message;
			return null;
		}
	}

	private static IrUnsupported unsupported(string reason)
	{
		return new IrUnsupported(reason);
	}

	// ---

	private IrFunction lowerFunction(FuncDefine funcDef)
	{
		var isModuleInit = funcDef.keyToken.kind == Token.Kind.InitKeyword && funcDef.ownDefine is Module;
		if (funcDef.keyToken.kind != Token.Kind.FuncKeyword && !isModuleInit) throw unsupported("function kind");
		if (funcDef.meToken != null) throw unsupported("receiver");
		if (funcDef.isAlias) throw unsupported("alias");
		if (funcDef.hasAttribute<ExternAttribute>()) throw unsupported("extern");
		if (funcDef.ownDefine is TypeDefine owner && owner.isGeneric()) throw unsupported("generic owner");
		if (funcDef.definition is not CodeScope body) throw unsupported("no body");

		var returnType = IrType.voidType;
		if (funcDef.returnDefine != null)
		{
			if (funcDef.returnDefine.hasKeyToken() || funcDef.returnDefine.isIndirectRef()) throw unsupported("return mode");
			returnType = this.lowerType(funcDef.getTypeName());
		}

		this.function = new IrFunction(this.names.functionSymbol(funcDef), returnType);
		this.function.isLocal = !funcDef.isUsedByOtherModules;
		this.function.token = funcDef.nameToken;
		this.statements = this.function.body;
		this.locals.Clear();
		this.usedNames.Clear();
		this.loops.Clear();

		if (funcDef.parameters != null)
		{
			foreach (var parameter in funcDef.parameters)
			{
				this.checkValueParameter(parameter, parameter.getTypeName());
				var name = "_" + parameter.nameToken.toText();
				this.usedNames.Add(name);
				this.locals[parameter] = this.function.addParameter(name, this.lowerType(parameter.getTypeName()));
			}
		}

		this.lowerScope(body);
		return this.function;
	}

	private void checkValueParameter(ParamDefine parameter, TypeName? type)
	{
		if (parameter.isSpecializationParameter) throw unsupported("specialization parameter");
		if (parameter.hasKeyToken() && !parameter.isVar()) throw unsupported("parameter mode");
		if (parameter.isIndirectRef(type)) throw unsupported("reference parameter");
	}

	// ---

	// Step 1b covers undecorated numeric types only.
	private IrType lowerType(TypeName? typeName)
	{
		if (typeName == null) throw unsupported("untyped");
		if (typeName.hasDecorations()) throw unsupported("decorated type");

		var typeDefine = typeName.getTypeDefine()?.getTypeDefine();
		if (typeDefine == null || typeDefine is GenericDefine) throw unsupported("unresolved type");
		if (this.types.TryGetValue(typeDefine, out var known)) return known;

		var externAttr = typeDefine.getAttribute<ExternAttribute>();
		if (!typeDefine.isNumeric || externAttr == null) throw unsupported("non-numeric type");

		var numeric = IrNumeric.Decimal;
		var integer = typeDefine.getAttribute<IntegerAttribute>();
		if (integer != null) numeric = integer.signed ? IrNumeric.Signed : IrNumeric.Unsigned;

		var type = IrType.primitive(externName(externAttr), numeric, MemoryLayout.resolve(typeName).size);
		this.types[typeDefine] = type;
		return type;
	}

	private static string externName(ExternAttribute externAttr)
	{
		return externAttr.nameLiteral.token.toText().Trim('"');
	}

	// ---

	private void lowerScope(CodeScope scope)
	{
		if (scope.scopeExitFrees != null && scope.scopeExitFrees.Length > 0) throw unsupported("scope cleanup");

		for (int i = 0; i < scope.nodes.Length; ++i)
		{
			var node = scope.nodes[i];
			if (node is IfAction ifAction)
			{
				// Gather the `else` nodes that follow this `if`.
				var chain = new List<BranchAction> { ifAction };
				while (i + 1 < scope.nodes.Length && scope.nodes[i + 1] is ElseAction elseAction)
				{
					chain.Add(elseAction);
					++i;
				}
				this.lowerBranchChain(chain, 0);
			}
			else
			{
				this.lowerStatement(node);
			}
		}
	}

	private List<IrStatement> lowerBlock(CodeScope scope)
	{
		var outer = this.statements;
		var block = new List<IrStatement>();
		this.statements = block;
		this.lowerScope(scope);
		this.statements = outer;
		return block;
	}

	private void lowerBranchChain(List<BranchAction> chain, int index)
	{
		var branch = chain[index];
		if (branch.condition == null) throw unsupported("branch without condition");

		var condition = this.lowerValue(branch.condition);
		var body = this.lowerBlock(branch.definition);

		List<IrStatement>? elseBody = null;
		if (index + 1 < chain.Count)
		{
			var next = chain[index + 1];
			if (next.condition == null)
			{
				elseBody = this.lowerBlock(next.definition);
			}
			else
			{
				// `else if`: its condition may need statements, so it nests inside the `else` body.
				var outer = this.statements;
				elseBody = new List<IrStatement>();
				this.statements = elseBody;
				this.lowerBranchChain(chain, index + 1);
				this.statements = outer;
			}
		}

		this.statements.Add(IrStatement.branch(condition, body, elseBody));
	}

	private void lowerStatement(Node node)
	{
		if (node is VarDefine varDef) this.lowerLocal(varDef);
		else if (node is ForAction forAction) this.lowerLoop(forAction);
		else if (node is BreakAction breakAction) this.lowerBreak(breakAction);
		else if (node is ReturnAction returnAction) this.lowerReturn(returnAction);
		else if (node is BinaryOperator binary) this.lowerAssignment(binary);
		else if (node is Call call) this.lowerCall(call, null, false);
		else if (node is DotOperator { nodeB: Call memberCall } dot && dot.nodeA.isTypeName()) this.lowerCall(memberCall, null, false);
		else throw unsupported("statement " + node.GetType().Name);
	}

	private void lowerLocal(VarDefine varDef)
	{
		if (varDef.isDef()) return; // Constants are substituted where they are used.
		if (!varDef.isVar() || varDef.meToken != null || varDef.isIteratorBinding || varDef.flexibleArrayToken != null || varDef.isIndirectRef())
			throw unsupported("local binding");

		var type = this.lowerType(varDef.getTypeName());
		var name = "_" + varDef.nameToken.toText();
		var unique = name;
		for (int n = 1; !this.usedNames.Add(unique); ++n) unique = name + "_" + n; // An inner local may shadow an outer one.
		var local = this.function.addLocal(unique, type);

		// The initializer is lowered before the name is visible, so it can still read a shadowed outer binding.
		if (varDef.assignment != null) this.lowerStore(IrPlace.ofLocal(local), varDef.assignment.node);
		this.locals[varDef] = local;
	}

	private void lowerStore(IrPlace place, Node source)
	{
		if (TakeAction.unwrapParentheses(source) is Call call)
		{
			this.lowerCall(call, place, true);
			return;
		}
		this.statements.Add(IrStatement.assign(place, this.convert(this.lowerValue(source), place.type)));
	}

	private void lowerLoop(ForAction forAction)
	{
		if (forAction.iteratorCall != null) throw unsupported("iterator loop");

		var label = this.function.addLabel();
		var outer = this.statements;
		var body = new List<IrStatement>();
		this.statements = body;
		this.loops.Add(label);

		if (forAction.condition != null)
		{
			var condition = this.lowerValue(forAction.condition);
			body.Add(IrStatement.branch(IrValue.unary(IrUnaryOp.Not, condition, condition.type), new List<IrStatement> { IrStatement.leave(label) }, null));
		}
		this.lowerScope(forAction.definition);

		this.loops.RemoveAt(this.loops.Count - 1);
		this.statements = outer;
		this.statements.Add(IrStatement.loop(label, body));
	}

	private void lowerBreak(BreakAction breakAction)
	{
		if (breakAction.iteratorTarget != null) throw unsupported("iterator break");
		if ((breakAction.scopeExitFrees != null && breakAction.scopeExitFrees.Length > 0) || breakAction.freeScopeExits.Count > 0)
			throw unsupported("break cleanup");
		if (this.loops.Count == 0) throw unsupported("break outside loop");
		this.statements.Add(IrStatement.leave(this.loops[this.loops.Count - 1]));
	}

	private void lowerReturn(ReturnAction returnAction)
	{
		if (returnAction.isYield) throw unsupported("yield");
		if ((returnAction.scopeExitFrees != null && returnAction.scopeExitFrees.Length > 0) || returnAction.freeScopeExits.Count > 0)
			throw unsupported("return cleanup");

		if (returnAction.result == null)
		{
			this.statements.Add(IrStatement.ret(null));
			return;
		}
		if (this.function.returnType.kind == IrTypeKind.Void) throw unsupported("value return in void function");
		this.statements.Add(IrStatement.ret(this.convert(this.lowerValue(returnAction.result), this.function.returnType)));
	}

	private void lowerAssignment(BinaryOperator oper)
	{
		if (oper.funcDefine != null) throw unsupported("overloaded operator");

		if (oper.token.kind == Token.Kind.EqualOperator)
		{
			this.lowerStore(this.lowerPlace(oper.nodeA), oper.nodeB);
			return;
		}

		IrBinaryOp op;
		switch (oper.token.kind)
		{
			case Token.Kind.PlusEqualOperator: op = IrBinaryOp.Add; break;
			case Token.Kind.MinusEqualOperator: op = IrBinaryOp.Subtract; break;
			case Token.Kind.MultiplyEqualOperator: op = IrBinaryOp.Multiply; break;
			case Token.Kind.DivideEqualOperator: op = IrBinaryOp.Divide; break;
			case Token.Kind.ModuloEqualOperator: op = IrBinaryOp.Modulo; break;
			default: throw unsupported("expression statement");
		}

		var place = this.lowerPlace(oper.nodeA);
		var current = IrValue.read(place);
		if (containsCall(oper.nodeB) && !isStable(current)) current = this.spill(current);
		var operand = this.lowerValue(oper.nodeB);
		this.statements.Add(IrStatement.assign(place, IrValue.binary(op, current, operand, place.type)));
	}

	// ---

	private IrPlace lowerPlace(Node node)
	{
		node = TakeAction.unwrapParentheses(node);
		if (node is DotOperator dot && dot.nodeA.isTypeName() && dot.implicitInitializer == null && dot.memoryLayoutType == null) node = dot.nodeB;
		if (node is not Name name || name is TypeName) throw unsupported("place " + node.GetType().Name);
		if (name.implicitInitializer != null || name.isMe || name.define == null) throw unsupported("place name");

		if (name.define is ParamDefine || name.define is VarDefine { } local && local.isLocal())
		{
			if (!this.locals.TryGetValue(name.define, out var known)) throw unsupported("unknown local");
			return IrPlace.ofLocal(known);
		}

		if (name.define is VarDefine variable && variable.isGlobal() && !variable.isDef())
		{
			var type = this.lowerType(name.getTypeName());
			var externAttr = variable.getAttribute<ExternAttribute>();
			return IrPlace.ofGlobal(externAttr != null ? externName(externAttr) : this.names.globalSymbol(variable), type);
		}

		throw unsupported("place define " + name.define.GetType().Name);
	}

	private IrValue lowerValue(Node node)
	{
		if (node is Parentheses parentheses) return this.lowerValue(parentheses.node);
		if (node is Literal literal) return this.lowerLiteral(literal);
		if (node is TypeName) throw unsupported("type as value");
		if (node is Name name) return this.lowerName(name);
		if (node is Call call) return this.lowerCall(call, null, true)!;
		if (node is BinaryOperator binary) return this.lowerBinary(binary);

		if (node is UnaryOperator unary)
		{
			if (unary.funcDefine != null) throw unsupported("overloaded operator");
			var operand = this.lowerValue(unary.node);
			switch (unary.token.kind)
			{
				case Token.Kind.MinusOperator: return IrValue.unary(IrUnaryOp.Negate, operand, operand.type);
				case Token.Kind.ExclamationMark: return IrValue.unary(IrUnaryOp.Not, operand, operand.type);
				default: throw unsupported("unary operator");
			}
		}

		if (node is DotOperator dot)
		{
			if (dot.implicitInitializer != null || dot.memoryLayoutType != null || !dot.nodeA.isTypeName()) throw unsupported("member access");
			if (dot.nodeB is Call memberCall) return this.lowerCall(memberCall, null, true)!;
			if (dot.nodeB is Name member && member is not TypeName) return this.lowerName(member);
		}

		throw unsupported("value " + node.GetType().Name);
	}

	private IrValue lowerLiteral(Literal literal)
	{
		if (literal is IntegerLiteral integer) return IrValue.ofInteger(integer.value, this.lowerType(literal.getTypeName()));
		if (literal is DecimalLiteral) return IrValue.ofDecimal(literal.token.toText(), this.lowerType(literal.getTypeName()));
		if (literal is BooleanLiteral boolean) return IrValue.ofBool(boolean.value, this.lowerType(literal.getTypeName()));
		if (literal.token.kind == Token.Kind.CharLiteral) return IrValue.ofText(literal.token.toText(), this.lowerType(literal.getTypeName()));
		throw unsupported("literal " + literal.token.kind);
	}

	private IrValue lowerName(Name name)
	{
		if (name.implicitInitializer != null || name.isMe || name.define == null) throw unsupported("name");

		if (name.define is VarDefine { } constant && constant.isDef())
		{
			var type = this.lowerType(name.getTypeName());
			var externAttr = constant.getAttribute<ExternAttribute>();
			if (externAttr != null) return IrValue.ofSymbol(externName(externAttr), type);
			if (constant.assignment == null) throw unsupported("constant without value");
			return this.convert(this.lowerValue(constant.assignment.node), type);
		}

		return IrValue.read(this.lowerPlace(name));
	}

	private IrValue lowerBinary(BinaryOperator oper)
	{
		if (oper.funcDefine != null) throw unsupported("overloaded operator");

		IrBinaryOp op;
		switch (oper.token.kind)
		{
			case Token.Kind.AsKeyword:
				var source = this.lowerValue(oper.nodeA);
				var target = this.lowerType(oper.nodeB.getTypeName());
				return source.type == target ? source : IrValue.cast(source, target);

			case Token.Kind.AndKeyword:
			case Token.Kind.OrKeyword:
				return this.lowerShortCircuit(oper);

			case Token.Kind.PlusOperator: op = IrBinaryOp.Add; break;
			case Token.Kind.MinusOperator: op = IrBinaryOp.Subtract; break;
			case Token.Kind.MultiplyOperator: op = IrBinaryOp.Multiply; break;
			case Token.Kind.DivideOperator: op = IrBinaryOp.Divide; break;
			case Token.Kind.ModuloOperator: op = IrBinaryOp.Modulo; break;
			case Token.Kind.BitAndOperator: op = IrBinaryOp.BitAnd; break;
			case Token.Kind.BitOrOperator: op = IrBinaryOp.BitOr; break;
			case Token.Kind.IsEqualOperator: op = IrBinaryOp.Equal; break;
			case Token.Kind.NotEqualOperator: op = IrBinaryOp.NotEqual; break;
			case Token.Kind.LessThanOperator: op = IrBinaryOp.Less; break;
			case Token.Kind.LessThanOrEqualOperator: op = IrBinaryOp.LessEqual; break;
			case Token.Kind.GreaterThanOperator: op = IrBinaryOp.Greater; break;
			case Token.Kind.GreaterThanOrEqualOperator: op = IrBinaryOp.GreaterEqual; break;
			default: throw unsupported("assignment as value");
		}

		var a = this.lowerValue(oper.nodeA);
		if (containsCall(oper.nodeB) && !isStable(a)) a = this.spill(a);
		var b = this.lowerValue(oper.nodeB);
		return IrValue.binary(op, a, b, this.lowerType(oper.getTypeName()));
	}

	private IrValue lowerShortCircuit(BinaryOperator oper)
	{
		var isAnd = oper.token.kind == Token.Kind.AndKeyword;
		var type = this.lowerType(oper.getTypeName());
		var a = this.lowerValue(oper.nodeA);

		if (!containsCall(oper.nodeB))
		{
			return IrValue.binary(isAnd ? IrBinaryOp.And : IrBinaryOp.Or, a, this.lowerValue(oper.nodeB), type);
		}

		// The right side needs statements, and they must only run when the left side does not decide.
		var result = IrPlace.ofLocal(this.function.addTemporary(type));
		this.statements.Add(IrStatement.assign(result, this.convert(a, type)));

		var outer = this.statements;
		var body = new List<IrStatement>();
		this.statements = body;
		body.Add(IrStatement.assign(result, this.convert(this.lowerValue(oper.nodeB), type)));
		this.statements = outer;

		var test = IrValue.read(result);
		if (!isAnd) test = IrValue.unary(IrUnaryOp.Not, test, type);
		this.statements.Add(IrStatement.branch(test, body, null));
		return IrValue.read(result);
	}

	// ---

	// Arguments are evaluated left to right, each once. Returns the result value when `needValue` is set.
	private IrValue? lowerCall(Call call, IrPlace? result, bool needValue)
	{
		var callee = call.funcDefine;
		if (callee == null) throw unsupported("unresolved call");
		if (callee.keyToken.kind != Token.Kind.FuncKeyword) throw unsupported("call kind");
		if (call.isIteratorCall || call.isImplicitInitializer || call.baseInitOwner != null || call.valueSpecialization != null)
			throw unsupported("special call");
		if (callee.meToken != null || call.node.findMeNode() != null) throw unsupported("method call");
		if (callee.ownDefine is TypeDefine owner && owner.isGeneric()) throw unsupported("generic owner");

		var returnType = IrType.voidType;
		if (callee.returnDefine != null)
		{
			if (callee.returnDefine.hasKeyToken() || callee.returnDefine.isIndirectRef()) throw unsupported("return mode");
			returnType = this.lowerType(callee.getTypeName());
		}
		if (needValue && returnType.kind == IrTypeKind.Void) throw unsupported("void call as value");

		var count = call.arguments == null ? 0 : call.arguments.Length;
		if (count != (callee.parameters == null ? 0 : callee.parameters.Length)) throw unsupported("argument count");

		var arguments = new IrValue[count];
		for (int i = 0; i < count; ++i)
		{
			var parameter = callee.parameters![i];
			this.checkValueParameter(parameter, parameter.getTypeName());
			var value = this.convert(this.lowerValue(call.arguments![i]), this.lowerType(parameter.getTypeName()));

			// A later argument's call must not change what this one already read.
			if (!isStable(value))
			{
				for (int later = i + 1; later < count; ++later)
				{
					if (!containsCall(call.arguments[later])) continue;
					value = this.spill(value);
					break;
				}
			}
			arguments[i] = value;
		}

		var symbol = this.names.functionSymbol(callee);
		if (!needValue)
		{
			this.statements.Add(IrStatement.call(symbol, arguments, null));
			return null;
		}

		if (result != null && result.type == returnType)
		{
			this.statements.Add(IrStatement.call(symbol, arguments, result));
			return IrValue.read(result);
		}

		var temporary = IrPlace.ofLocal(this.function.addTemporary(returnType));
		this.statements.Add(IrStatement.call(symbol, arguments, temporary));
		if (result != null) this.statements.Add(IrStatement.assign(result, this.convert(IrValue.read(temporary), result.type)));
		return IrValue.read(temporary);
	}

	// ---

	private IrValue spill(IrValue value)
	{
		var temporary = IrPlace.ofLocal(this.function.addTemporary(value.type));
		this.statements.Add(IrStatement.assign(temporary, value));
		return IrValue.read(temporary);
	}

	// The IR has no implicit conversions, so a change of numeric representation becomes a cast.
	private IrValue convert(IrValue value, IrType target)
	{
		if (value.type == target) return value;

		if (target.numeric == IrNumeric.Decimal)
		{
			if (value.kind == IrValueKind.Decimal) return IrValue.ofDecimal(value.text!, target);
			if (value.kind == IrValueKind.Unary && value.unaryOp == IrUnaryOp.Negate && value.a!.kind == IrValueKind.Decimal)
				return IrValue.unary(IrUnaryOp.Negate, IrValue.ofDecimal(value.a.text!, target), target);
		}
		else if (value.kind == IrValueKind.Integer)
		{
			return IrValue.ofInteger(value.integer, target);
		}

		if (value.type.numeric == target.numeric && value.type.size == target.size) return value;
		return IrValue.cast(value, target);
	}

	// True when no call can change the value. Locals qualify because step 1b never takes their address.
	private static bool isStable(IrValue value)
	{
		switch (value.kind)
		{
			case IrValueKind.Integer:
			case IrValueKind.Decimal:
			case IrValueKind.Bool:
			case IrValueKind.Nil:
			case IrValueKind.Text:
				return true;
			case IrValueKind.Read: return value.place!.kind == IrPlaceKind.Local;
			case IrValueKind.Unary:
			case IrValueKind.Cast:
				return isStable(value.a!);
			case IrValueKind.Binary: return isStable(value.a!) && isStable(value.b!);
			default: return false;
		}
	}

	private static bool containsCall(Node node)
	{
		if (node is Literal) return false;
		if (node is Call || node is CopyAction || node is TakeAction) return true;
		if (node is Parentheses parentheses) return containsCall(parentheses.node);
		if (node is Name name) return name.implicitInitializer != null;
		if (node is UnaryOperator unary) return unary.funcDefine != null || containsCall(unary.node);
		if (node is BinaryOperator binary) return binary.funcDefine != null || containsCall(binary.nodeA) || containsCall(binary.nodeB);
		if (node is DotOperator dot) return dot.implicitInitializer != null || containsCall(dot.nodeA) || containsCall(dot.nodeB);
		if (node is Bracket bracket)
		{
			if (containsCall(bracket.node)) return true;
			if (bracket.arguments != null)
			{
				foreach (var argument in bracket.arguments)
				{
					if (containsCall(argument)) return true;
				}
			}
			return false;
		}
		return true;
	}
}

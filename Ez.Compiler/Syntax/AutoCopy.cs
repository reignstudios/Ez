namespace Ez;

// Automatic copies: a type marked `@autoCopy` is copied without `copy` being written where a value that keeps
// its owner (a `var`, a borrow, a field, an item, a literal) is given to another owner.
// It is meant for a type whose `copy` is constant-time, such as `Text`, where a copy is one increment.
internal static class AutoCopy
{
	// True for a plain value type (no marks) that is marked `@autoCopy`.
	internal static bool applies(TypeName? typeName)
	{
		if (typeName == null || typeName.hasPointerMarks() || typeName.isWeak()) return false;
		var define = typeName.getTypeDefine();
		define = define?.getTypeDefine() ?? define;
		return define != null && define is not GenericDefine && define.hasAttribute<AutoCopyAttribute>();
	}

	internal static void validate(TypeDefine type)
	{
		if (!type.hasAttribute<AutoCopyAttribute>()) return;
		if (type.copier == null)
			throw new Compiler.Error($"`@autoCopy` marks a type that declares `copy`: {type.nameToken.toError()}" + Compiler.guide("autoCopy"));
	}

	// True when `value` names storage that keeps its owner: reading it into another owner needs a copy.
	// A new value, an explicit `copy` or `take`, and a binding that hands its owner over (`out`, `in`) do not.
	private static bool keepsOwner(Node value, bool literalToo)
	{
		value = TakeAction.unwrapParentheses(value);
		if (value is CopyAction || value is TakeAction) return false;
		if (value is TextLiteral) return literalToo;
		if (value is BinaryOperator { foldedLiteral: not null }) return literalToo;
		if (value is Name name)
		{
			if (name is TypeName || name.isMe || name.implicitInitializer != null) return false;
			if (name.define is not DataDefine data || data.hasAttribute<UnsafeAttribute>()) return false;
			if (data is ParamDefine parameter) return !parameter.isIn() && !parameter.isSpecializationParameter;
			if (data is VarDefine variable)
			{
				if (variable.isCompilerGenerated && !variable.isIteratorBinding) return false;
				// A local `out` gives its owner up; a `var`, a `ref` and a global keep theirs.
				return !(variable.isLocal() && variable.isOut());
			}
			return false;
		}
		if (value is DotOperator dot)
		{
			if (dot.implicitInitializer != null || dot.nodeB is Call) return false;
			return dot.nodeB is Name { define: VarDefine } and not TypeName;
		}
		if (value is Bracket bracket and not Call)
		{
			// `r[]` is the value a `ref` points at; `list[i]` is an item, when the index returns a borrow.
			if (bracket.isValueOf) return true;
			if (bracket.indexCall != null) return bracket.indexCall.funcDefine?.returnDefine?.isOut() != true;
			return true;
		}
		return false;
	}

	// A value of an owning type that is not marked `@autoCopy` is never given a second owner silently:
	// two owners of one value would drop it, or what it owns, twice.
	private static void rejectSharedRecord(Node value, TypeName? target, Token where)
	{
		if (target == null || target.hasPointerMarks() || target.isWeak()) return;
		var define = target.getTypeDefine();
		define = define?.getTypeDefine() ?? define;
		if (define == null || define is GenericDefine || !define.isOwningModifierAllowed()) return;
		if (define.hasAttribute<AutoCopyAttribute>() || define.hasAttribute<CAttribute>()) return;
		var valueType = value.getTypeName();
		if (valueType == null || valueType.hasPointerMarks() || valueType.isWeak()) return;
		if (!keepsOwner(value, false)) return;

		var plain = TakeAction.unwrapParentheses(value);
		// A plain `var` or parameter name has its own, older error.
		if (plain is Name { define: ParamDefine }) return;
		if (plain is Name { define: VarDefine { isIteratorBinding: false } local } && local.isLocal() && local.isVar()) return;
		// An optional owning field, and an `out` field of a tuple, are moved out by the implied `take`.
		if (plain is DotOperator { nodeB: Name { define: VarDefine field } } && field.isMember() && !field.hasAttribute<UnsafeAttribute>())
		{
			var isTupleOut = field.isOut() && field.ownDefine is TypeDefine tuple && tuple.keyToken.kind == Token.Kind.TupleKeyword;
			if ((field.isVar() || isTupleOut) && valueType.hasQuestionMark()) return;
		}

		if (define.nodeHost != null)
			throw new Compiler.Error($"A node of `{define.nodeHost.nameToken.toText()}` is part of it and cannot be given to another owner; bind it with `ref` to borrow it: {where.toError()}" + Compiler.guide("autoCopy"));
		var name = define.nameToken.toText();
		var move = define.isOwningInlineType() ? "" : " `take` to move it out where that is allowed,";
		throw new Compiler.Error($"This `{name}` keeps its owner, so giving it to another owner would make two owners of one value; use `copy` for a value of its own,{move} or bind it with `ref` to borrow it: {where.toError()}" + Compiler.guide("ref"));
	}

	// `value` as it is, or wrapped in a copy when it is given to an owner of an `@autoCopy` type.
	internal static Node wrap(Node value, TypeName? target, Module? ownModule, Scope? ownScope, Token where, bool literalToo = false)
	{
		if (where.isGenerated() || where.line < 0) return value;
		rejectSharedRecord(value, target, where);
		if (!applies(target) || !applies(value.getTypeName())) return value;
		if (!keepsOwner(value, literalToo)) return value;
		Strict.checkCopy(value, target, ownModule, where);

		var scope = ownScope as CodeScope;
		var copy = new CopyAction(ownModule, scope?.owner as KeyDefine, scope, where, value);
		copy.isAutomatic = true;
		copy.resolveStatements(ownModule, ownScope, null, null);
		return copy;
	}
}

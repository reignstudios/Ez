namespace Ez;

using System.Collections.Generic;

// Field access: a field or module-level `var` is written only by the module family that declares it.
// `@public`, `@private` and `@hidden` refine the rule. See `Ez.Design/Specification/Modules.md`.
internal static class AccessAnalysis
{
	internal enum Relation
	{
		Own, // The declaring module.
		Child, // A module nested in the declaring module, at any depth.
		Sibling, // A module (or a module nested in one) that shares the declaring module's parent, in the same package.
		Outside // Everyone else.
	}

	// A borrowed argument waits for the mutation analysis: it is a write only when the callee changes the parameter.
	private sealed record BorrowedArgument(Call call, int index, Node argument, Module user);

	private static readonly List<BorrowedArgument> borrowedArguments = new();

	// Compiler development: report every write from outside the declaring module instead of rejecting any.
	internal static readonly bool reportOnly = System.Environment.GetEnvironmentVariable("EZ_ACCESS_REPORT") == "1";

	internal static void begin()
	{
		borrowedArguments.Clear();
	}

	internal static Relation relate(Module? declaring, Module? user)
	{
		if (declaring == null || user == null || declaring == user) return Relation.Own;

		// A child sees what its parents see.
		for (Module? module = user.ownModule; module != null; module = module.ownModule)
		{
			if (module == declaring) return Relation.Child;
		}

		// Modules of different packages are never siblings.
		if (packageOf(declaring) != packageOf(user)) return Relation.Outside;

		var parent = declaring.ownModule;
		for (Module? module = user; module != null; module = module.ownModule)
		{
			if (module != declaring && module.ownModule == parent) return Relation.Sibling;
		}
		return Relation.Outside;
	}

	private static Module? packageOf(Module module)
	{
		if (module is Package) return module;
		return module.ownPackage;
	}

	// The module whose access rights apply to code in `scope`. An `impl` gets the rights of the module it is written in.
	internal static Module? userModule(Module? ownModule, Scope? scope)
	{
		var function = scope?.findEnclosingFunction();
		if (function != null && function.ownModule != null) return function.ownModule;
		return ownModule;
	}

	// The fields of a `struct` and a `union` are plain data. An `aspect` is a component shared across the program.
	private static bool isPublicByDefault(VarDefine field)
	{
		return field.isMember() && field.ownDefine is TypeDefine owner && (owner.isStruct() || owner.isUnion() || owner.isAspect());
	}

	internal static bool canRead(VarDefine field, Module? user)
	{
		if (field.isLocal() || field.isDef()) return true;
		var relation = relate(field.ownModule, user);
		if (field.hasAttribute<HiddenAttribute>()) return relation == Relation.Own;
		if (field.hasAttribute<PrivateAttribute>()) return relation == Relation.Own || relation == Relation.Child;
		return true;
	}

	internal static bool canWrite(VarDefine field, Module? user)
	{
		if (field.isLocal() || field.isDef()) return true;
		if (field.isCompilerGenerated && !field.isMember()) return true;
		var relation = relate(field.ownModule, user);
		if (field.hasAttribute<HiddenAttribute>()) return relation == Relation.Own;
		if (field.hasAttribute<PrivateAttribute>()) return relation == Relation.Own || relation == Relation.Child;
		if (field.hasAttribute<PublicAttribute>()) return true;
		if (isPublicByDefault(field)) return true;
		return relation != Relation.Outside;
	}

	// True when `node` is a value stored inline in whatever holds it, so writing inside it writes its holder.
	private static bool isInlineValue(Node node)
	{
		var type = node.getTypeName();
		if (type == null || type.isWeak() || type.hasPointerMarks()) return false;
		var define = type.getTypeDefine();
		define = define?.getTypeDefine() ?? define;
		if (define == null || define is GenericDefine) return false;
		return !define.isPointerWhenMember();
	}

	// The field or global that `user` may not write and that a write to `place` would change, or null.
	internal static VarDefine? findBlocked(Node place, Module? user)
	{
		place = TakeAction.unwrapParentheses(place);

		if (place is DotOperator dot)
		{
			if (dot.nodeB is not Name { define: VarDefine field } || dot.nodeB is TypeName) return null;
			if (!canWrite(field, user)) return field;
			// A member of an inline field is part of that field: `a.position.x = 1` writes `a.position`.
			if (field.isMember() && isInlineValue(dot.nodeA)) return findBlocked(dot.nodeA, user);
			return null;
		}

		if (place is Name name and not TypeName)
		{
			if (name.define is VarDefine variable && variable.isGlobal() && !canWrite(variable, user)) return variable;
			return (name.define as DataDefine)?.readOnlySource; // A `ref` bound to a place that cannot be written.
		}

		if (place is Bracket bracket and not Call)
		{
			if (bracket.isValueOf)
			{
				// The value a `ref` points at. What a pointer refers to is other storage, guarded by `const`.
				if (bracket.node.getTypeName()?.pointerTokens != null) return null;
				if (TakeAction.unwrapParentheses(bracket.node) is Name { define: DataDefine bound } and not TypeName) return bound.readOnlySource;
				return null;
			}
			// An index operator reaches into its receiver, and a flexible array is stored in its instance.
			if (bracket.indexCall != null) return isInlineValue(bracket.node) ? findBlocked(bracket.node, user) : null;
			if (bracket.node.findTail<Name>()?.define is VarDefine { flexibleArrayToken: not null }) return findBlocked(bracket.node, user);
			return null; // An element reached through a pointer is other storage.
		}

		return null;
	}

	// True when a write to `place` would change the static record of a text literal.
	internal static bool refersToLiteral(Node place)
	{
		place = TakeAction.unwrapParentheses(place);
		if (place is TextLiteral or BinaryOperator { foldedLiteral: not null }) return true;
		if (place is Bracket { isValueOf: true } valueOf) return refersToLiteral(valueOf.node);
		return place is Name { define: DataDefine { refersToLiteral: true } } and not TypeName;
	}

	private static string describe(VarDefine field)
	{
		var name = field.nameToken.toText();
		var moduleName = field.ownModule != null ? field.ownModule.textPath() : "?";
		if (field.isMember() && field.ownDefine != null)
			return $"field `{name}` of `{field.ownDefine.nameToken.toText()}` (declared in module `{moduleName}`)";
		return $"variable `{name}` (declared in module `{moduleName}`)";
	}

	private static void report(string verdict, VarDefine field, Module? user, Token token, string action)
	{
		var relation = relate(field.ownModule, user);
		var owner = field.isMember() && field.ownDefine != null ? field.ownDefine.nameToken.toText() + "." : "";
		var kind = field.isMember() && field.ownDefine is TypeDefine type ? type.keyToken.toText() : "global";
		System.Console.Error.WriteLine($"ACCESS\t{verdict}\t{relation}\t{kind}\t{field.ownModule?.textPath()}\t{owner}{field.nameToken.toText()}\t{user?.textPath()}\t{action}\t{token.toError()}");
	}

	// Rejects a write to `place` from `user`. `action` names the kind of write.
	internal static void validateWrite(Node place, Module? user, Token token, string action = "an assignment")
	{
		if (token.isGenerated()) return; // Code the compiler makes is not checked.

		if (!reportOnly && refersToLiteral(place))
			throw new Compiler.Error($"Cannot change a text literal with {action}; `copy` it into a `var` first: {token.toError()}");

		var blocked = findBlocked(place, user);
		if (reportOnly)
		{
			// What the rule rejects, and separately what it would reject if siblings could not write.
			if (blocked != null) report("REJECT", blocked, user, token, action);
			else if (findWritten(place) is VarDefine written && relate(written.ownModule, user) == Relation.Sibling && !isPublicByDefault(written))
				report("SIBLING", written, user, token, action);
			return;
		}
		if (blocked == null) return;

		if (!canRead(blocked, user)) throw new Compiler.Error(describeHidden(blocked, token));
		var fix = blocked.isMember()
			? $"Change it through a function of `{blocked.ownDefine?.nameToken.toText()}`, or mark the field `@public`"
			: "Change it through a function of that module, or mark it `@public`";
		throw new Compiler.Error($"Cannot write {describe(blocked)} with {action}: it is read-only outside the module family that declares it. {fix}: {token.toError()}");
	}

	// Report mode: the first field or global on the path, whatever its access.
	private static VarDefine? findWritten(Node place)
	{
		place = TakeAction.unwrapParentheses(place);
		if (place is DotOperator dot)
		{
			if (dot.nodeB is Name { define: VarDefine field } && dot.nodeB is not TypeName && !field.isDef()) return field;
			return null;
		}
		if (place is Name { define: VarDefine variable } and not TypeName && variable.isGlobal() && !variable.isDef()) return variable;
		if (place is Bracket { indexCall: not null } bracket and not Call) return isInlineValue(bracket.node) ? findWritten(bracket.node) : null;
		return null;
	}

	internal static string describeHidden(VarDefine field, Token token)
	{
		var attribute = field.hasAttribute<HiddenAttribute>() ? "@hidden" : "@private";
		return $"The {describe(field)} exists but is not visible here: it is marked `{attribute}`: {token.toError()}";
	}

	// Rejects a use of a `@hidden` or `@private` name that `user` cannot see.
	internal static void validateRead(NamedDefine? define, Module? user, Token token)
	{
		if (token.isGenerated() || reportOnly) return;
		if (define is VarDefine field && !canRead(field, user)) throw new Compiler.Error(describeHidden(field, token));
	}

	// An argument that is bound to a parameter instead of copied.
	internal static void validateArgument(Call call, int index, ParamDefine parameter, TypeName? parameterType, Node argument, Module? user)
	{
		if (call.openToken.isGenerated() || user == null || parameterType == null) return;
		if (parameterType.isConst()) return;

		if (parameterType.hasPointerMarks())
		{
			// An instance passed where a pointer is expected goes by address, and the callee may write through it.
			if (takesAddress(parameterType, argument)) validateWrite(argument, user, call.openToken, "a writable pointer argument");
			return;
		}

		if (!parameter.isIndirectRef(parameterType)) return;
		if (findBlocked(argument, user) == null && !refersToLiteral(argument) && !(reportOnly && findWritten(argument) != null)) return;
		borrowedArguments.Add(new BorrowedArgument(call, index, argument, user));
	}

	// True when binding `source` to a pointer of type `target` takes the address of `source`.
	internal static bool takesAddress(TypeName target, Node source)
	{
		source = TakeAction.unwrapParentheses(source);
		if (source is Literal) return false;
		var sourceType = source.getTypeName();
		if (sourceType == null) return false;
		var sourceCount = sourceType.pointerTokens == null ? 0 : sourceType.pointerTokens.Length;
		if (source.findTail<Name>()?.define is VarDefine { flexibleArrayToken: not null } && source is Name or DotOperator) ++sourceCount;
		var targetCount = target.pointerTokens == null ? 0 : target.pointerTokens.Length;
		if (sourceCount >= targetCount) return false;

		// A heap instance is already a reference: binding a pointer to it reads the field.
		var define = sourceType.getTypeDefine();
		define = define?.getTypeDefine() ?? define;
		if (sourceCount == 0 && define != null && define is not GenericDefine && define.isPointerWhenMember()) return false;
		return true;
	}

	// Runs after the mutation analysis.
	internal static void resolve()
	{
		foreach (var entry in borrowedArguments)
		{
			if (entry.call.funcDefine == null || !MutationAnalysis.mutatesParameter(entry.call.funcDefine, entry.index)) continue;
			validateWrite(entry.argument, entry.user, entry.call.openToken, "an argument the function changes");
		}
		borrowedArguments.Clear();
	}
}

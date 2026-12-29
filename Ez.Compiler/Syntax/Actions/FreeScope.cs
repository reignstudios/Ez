using Ez;

public sealed class FreeScope(Module? module, KeyDefine? owner, CodeScope? scope, Token token, LocalScope body) : BranchAction(module, owner, scope, token, null, body)
{
	// For `lock a, b { }`: what is locked, as written. The block is a `free` scope too: what is freed in it
	// is destroyed when it is left, after the locks are released.
	internal Node[]? lockTargets;
	internal readonly System.Collections.Generic.List<VarDefine> locks = new(); // The `@shared` variables, in the order they are taken.

	internal bool isLock() { return this.lockTargets != null; }

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		if (this.ownDefine is not FuncDefine) throw new Compiler.Error($"`{this.keyToken.toText()}` scopes must be inside a function: {this.keyToken.toError()}" + Compiler.guide("freeScope"));

		if (this.lockTargets != null && this.locks.Count == 0)
		{
			foreach (var target in this.lockTargets)
			{
				ThreadAnalysis.resolvingLockTarget = true;
				target.resolveStatements(ownModule, ownScope, null, null);
				ThreadAnalysis.resolvingLockTarget = false;

				Node tail = TakeAction.unwrapParentheses(target);
				if (tail is DotOperator dot) tail = dot.nodeB;
				if (tail is not Name { define: VarDefine variable } || tail is TypeName || !variable.hasAttribute<SharedAttribute>())
					throw new Compiler.Error($"`lock` takes a module-level `var` that is marked `@shared`: {this.keyToken.toError()}" + Compiler.guide("lock"));
				if (this.locks.Contains(variable))
					throw new Compiler.Error($"`{variable.nameToken.toText()}` is named twice in this `lock`: {this.keyToken.toError()}" + Compiler.guide("freeScope"));
				this.locks.Add(variable);
			}
		}

		base.resolveStatements(ownModule, ownScope, context, caller);
	}

	// True when `scope` is inside a `lock` that holds `variable`, in the same function.
	internal static bool isLocked(Scope? scope, VarDefine variable)
	{
		while (scope != null)
		{
			var owner = scope.owner;
			if (owner == null || owner is FuncDefine) return false;
			if (owner is FreeScope free && free.locks.Contains(variable)) return true;
			scope = owner.ownScope;
		}
		return false;
	}

	// The innermost `free` scope around `scope` in the same function, or null.
	internal static FreeScope? findEnclosing(Scope? scope)
	{
		while (scope != null)
		{
			var owner = scope.owner;
			if (owner == null || owner is FuncDefine) return null;
			if (owner is FreeScope free) return free;
			if (owner.ownScope == scope) return null;
			scope = owner.ownScope;
		}
		return null;
	}

	// True when `binding` is a local declared inside this scope, so it cannot outlive the drain.
	internal bool declares(DataDefine binding)
	{
		if (binding is not VarDefine local || !local.isLocal()) return false;

		var scope = local.ownScope;
		while (scope != null)
		{
			if (scope == this.definition) return true;
			var owner = scope.owner;
			if (owner == null || owner is FuncDefine || owner.ownScope == scope) return false;
			scope = owner.ownScope;
		}
		return false;
	}

	// True for a `tuple` type that holds a non-weak `ref` field: a value of it carries a borrow.
	internal static bool carriesBorrow(TypeName? typeName)
	{
		if (typeName == null || typeName.isWeak() || typeName.hasPointerMarks()) return false;

		var define = typeName.getTypeDefine();
		var type = define?.getTypeDefine() ?? define;
		if (type == null || !type.isTuple()) return false;

		while (type != null)
		{
			if (type.definition is CodeScope body && body.varDefines != null)
			{
				foreach (var field in body.varDefines)
				{
					if (!field.isMember() || !field.isRef()) continue;
					var fieldType = field.getTypeName();
					if (fieldType == null || (!fieldType.isWeak() && !fieldType.hasPointerMarks())) return true;
				}
			}
			type = type.getBaseDefine();
		}
		return false;
	}

	// A borrow taken inside a `free` scope may refer to an instance the scope destroys when it drains,
	// so it cannot be stored in a binding that outlives the scope.
	internal static void validateRefEscape(Node targetNode, Node valueNode, Scope? scope, Token token)
	{
		if (TakeAction.unwrapParentheses(valueNode) is Literal { token.kind: Token.Kind.NoneLiteral }) return;

		var free = findEnclosing(scope);
		if (free == null) return;

		var target = TakeAction.unwrapParentheses(targetNode);
		if (target is Name name && name is not TypeName)
		{
			if (name.define is not VarDefine local || !local.isLocal()) return;

			var type = local.getTypeName();
			if (type == null || type.isWeak() || type.hasPointerMarks()) return;

			// Assigning to a `ref` re-aims it, in every type category.
			var rebinds = local.isRef();
			if (!rebinds && !carriesBorrow(type)) return;
			if (free.declares(local)) return;

			throw new Compiler.Error($"A `ref` assigned inside a `{free.keyToken.toText()}` scope cannot outlive it; `{local.nameToken.toText()}` is declared outside the scope: {token.toError()}" + Compiler.guide("ref"));
		}

		if (target is DotOperator dot && dot.nodeB is Name { define: VarDefine field } && field.isMember() && field.isRef())
		{
			var fieldType = field.getTypeName();
			if (fieldType != null && (fieldType.isWeak() || fieldType.hasPointerMarks())) return;

			Node root = TakeAction.unwrapParentheses(dot.nodeA);
			while (root is DotOperator inner) root = TakeAction.unwrapParentheses(inner.nodeA);

			if (root is Name { isMe: false, define: VarDefine owner } rootName && rootName is not TypeName &&
				owner.isVar() && free.declares(owner)) return;

			throw new Compiler.Error($"A `ref` field assigned inside a `{free.keyToken.toText()}` scope cannot outlive it; its tuple must be a `var` local of the scope: {token.toError()}" + Compiler.guide("ref"));
		}
	}

	// A `return` or `yield` inside a `free` scope cannot hand out a borrow: the scope drains first.
	internal static void validateReturnEscape(ReturnAction action, FuncDefine function, Scope? scope)
	{
		var returnDefine = function.returnDefine;
		if (action.result == null || returnDefine == null || action == function.constructorReturn || action.keyToken.isGenerated()) return;
		if (TakeAction.unwrapParentheses(action.result) is Literal { token.kind: Token.Kind.NoneLiteral }) return;
		var enclosing = findEnclosing(scope);
		if (enclosing == null) return;

		var type = returnDefine.getTypeName();
		if (type == null || type.isWeak() || type.hasPointerMarks()) return;

		var define = type.getTypeDefine();
		var actual = define?.getTypeDefine() ?? define;
		if (actual == null || actual is GenericDefine) return;

		var isBorrow = !returnDefine.isOut() && (returnDefine.isRef() || actual.isPointerWhenPassed());
		if (!isBorrow && !carriesBorrow(type)) return;

		if (enclosing.isLock())
			throw new Compiler.Error($"A `ref` result cannot leave a `lock` scope: what it refers to is no longer locked. Return a value, or take the lock in the caller: {action.keyToken.toError()}" + Compiler.guide("ref"));
		throw new Compiler.Error($"A `ref` result cannot leave a `free` scope, which drains first; move the `{action.keyToken.toText()}` after the scope: {action.keyToken.toError()}" + Compiler.guide("ref"));
	}
}

namespace Ez;

using System.Collections.Generic;

// Threads: `@shared` variables, `lock`, and what the code of a thread may reach.
// A `@shared` module-level `var` is used only inside a `lock` of it. Three facts are kept for each function and
// solved over the calls: "may lock" (it has a `lock`, or calls a function that has), "may wait" (for a thread or
// for tasks) and "touches the global G". From them:
//   1. Inside a `lock` nothing may lock: no `lock`, and no call of a function that may lock.
//   2. So several variables are locked by one statement, which takes them in one fixed order.
//   3. Inside a `lock` nothing may wait.
//   Reach: what the `run` of a `Task` can reach touches no global that is not `@shared`.
// See `Ez.Design/Specification/Threads.md`.
internal static class ThreadAnalysis
{
	private sealed class LockBlock
	{
		public FreeScope node = null!;
		public readonly List<Call> calls = new();
	}

	private sealed class Facts
	{
		public readonly List<Call> calls = new();
		public readonly List<LockBlock> blocks = new();
		public readonly List<(VarDefine global, Token token)> globals = new();

		public bool mayLock;
		public Token lockCause; // The `lock`, or the call that may lock.
		public FuncDefine? lockVia;
		public bool mayWait;
		public Token waitCause;
		public FuncDefine? waitVia;
	}

	private static readonly Dictionary<FuncDefine, Facts> functions = new();
	internal static bool resolvingLockTarget;

	internal static void begin()
	{
		functions.Clear();
		resolvingLockTarget = false;
	}

	private static Facts factsOf(FuncDefine function)
	{
		if (!functions.TryGetValue(function, out var facts))
		{
			facts = new Facts();
			functions.Add(function, facts);
		}
		return facts;
	}

	internal static bool isThreadsModule(Module? module)
	{
		return module != null && module.textPath() == "Ez.Threads";
	}

	// A module-level `var` that belongs to the program: not a constant, not a C symbol, not one the compiler made.
	private static bool isProgramGlobal(VarDefine variable)
	{
		if (!variable.isGlobal() || variable.isDef() || variable.isCompilerGenerated || variable.isIteratorBinding) return false;
		if (variable.hasAttribute<CAttribute>()) return false;
		return variable.ownDefine is Module;
	}

	// Called for every name that is resolved.
	internal static void recordName(Name name, Scope? scope)
	{
		if (name is TypeName || name.define is not VarDefine variable || !isProgramGlobal(variable)) return;

		if (variable.hasAttribute<SharedAttribute>())
		{
			if (!resolvingLockTarget && !FreeScope.isLocked(scope, variable))
			{
				var text = variable.nameToken.toText();
				throw new Compiler.Error($"`{text}` is `@shared`, so it is used only inside a `lock` of it. Write `lock {text} {{ ... }}`: {name.token.toError()}");
			}
			return;
		}

		var function = scope?.findEnclosingFunction();
		if (function == null) return;
		factsOf(function).globals.Add((variable, name.token));
	}

	// `@shared` is for a module-level `var` of plain data.
	internal static void validateShared(VarDefine variable)
	{
		if (!variable.hasAttribute<SharedAttribute>()) return;
		var where = variable.nameToken.toError();
		if (!variable.isGlobal() || variable.ownDefine is not Module || variable.keyToken.kind != Token.Kind.VarKeyword || variable.isDef())
			throw new Compiler.Error($"`@shared` is for a module-level `var`: {where}");
		if (variable.hasAttribute<CAttribute>())
			throw new Compiler.Error($"`@shared` is not for a variable of C: {where}");
	}

	// Once its type is known. A shared value holds plain data for now: numbers, `Bool`, an `enum`, a `struct` of those.
	internal static void validateSharedType(VarDefine variable, TypeName? typeName)
	{
		if (!variable.hasAttribute<SharedAttribute>() || typeName == null) return;
		var reason = notPlain(typeName, 0);
		if (reason != null)
			throw new Compiler.Error($"A `@shared` variable holds plain data for now (numbers, `Bool`, an `enum`, a `struct` of those), and {reason}: {variable.nameToken.toError()}");
	}

	private static string? notPlain(TypeName typeName, int depth)
	{
		if (typeName.hasPointerMarks()) return "a pointer is not";
		if (typeName.isWeak() || typeName.hasQuestionMark()) return "a reference is not";
		var define = typeName.getTypeDefine();
		define = define?.getTypeDefine() ?? define;
		if (define == null || define is GenericDefine || depth > 16) return "this type is not known to be";
		if (define.definition is EnumScope) return null;
		if (define == Compiler.ezType_Text?.getTypeDefine()) return "a `Text` is not";
		if (define.hasAttribute<CAttribute>()) return null; // A number type of C.
		if (!define.isStruct()) return $"`{define.nameToken.toText()}` is declared as `{define.keyToken.toText()}`";
		if (define.definition is CodeScope body && body.varDefines != null)
		{
			foreach (var field in body.varDefines)
			{
				if (!field.isMember()) continue;
				if (field.isRef()) return $"`{define.nameToken.toText()}` holds a `ref`";
				var fieldType = field.getTypeName();
				if (fieldType == null) continue;
				var reason = notPlain(fieldType, depth + 1);
				if (reason != null) return reason + $" (field `{field.nameToken.toText()}` of `{define.nameToken.toText()}`)";
			}
		}
		return null;
	}

	internal static void resolve(IEnumerable<FuncDefine> registered)
	{
		foreach (var function in registered)
		{
			if (function.definition is not CodeScope scope) continue;
			walkScope(scope, factsOf(function), function, null);
		}

		bool changed;
		do
		{
			changed = false;
			foreach (var entry in functions)
			{
				var facts = entry.Value;
				foreach (var call in facts.calls)
				{
					foreach (var callee in targetsOf(call))
					{
						if (!functions.TryGetValue(callee, out var calleeFacts)) continue;
						if (!facts.mayLock && calleeFacts.mayLock)
						{
							facts.mayLock = true;
							facts.lockCause = call.openToken;
							facts.lockVia = callee;
							changed = true;
						}
						if (!facts.mayWait && calleeFacts.mayWait)
						{
							facts.mayWait = true;
							facts.waitCause = call.openToken;
							facts.waitVia = callee;
							changed = true;
						}
					}
				}
			}
		} while (changed);

		foreach (var entry in functions)
		{
			foreach (var block in entry.Value.blocks) validateBlock(block);
		}

		validateTasks();
		validateReach();
	}

	// The functions a call may run: the one it names, or every implementation of a trait's function.
	private static IEnumerable<FuncDefine> targetsOf(Call call)
	{
		var callee = call.funcDefine;
		if (callee == null) yield break;
		yield return callee;
		if (callee.ownDefine is TypeDefine owner && owner.isTrait())
		{
			foreach (var impl in TraitImpl.all)
			{
				if (impl.trait == owner && impl.functions.TryGetValue(callee, out var target)) yield return target;
			}
		}
	}

	private static bool isWaitCall(FuncDefine callee)
	{
		if (!isThreadsModule(callee.ownModule) || !callee.hasAttribute<CAttribute>()) return false;
		var name = callee.nameToken.toText();
		return name == "awaitThread" || name == "closeThread" || name == "awaitTasks" || name == "closeTasks";
	}

	private static string lockChain(FuncDefine function)
	{
		var text = "";
		var current = function;
		for (var depth = 0; depth < 8 && current != null; ++depth)
		{
			if (!functions.TryGetValue(current, out var facts) || !facts.mayLock) break;
			if (facts.lockVia == null) return text + $"`{current.nameToken.toText()}`{(text.Length != 0 ? ", which" : "")} has a `lock` at {facts.lockCause.toError()}";
			text += $"`{current.nameToken.toText()}` calls ";
			current = facts.lockVia;
		}
		return text + "a function that locks";
	}

	private static string waitChain(FuncDefine function)
	{
		var text = "";
		var current = function;
		for (var depth = 0; depth < 8 && current != null; ++depth)
		{
			if (!functions.TryGetValue(current, out var facts) || !facts.mayWait) break;
			if (facts.waitVia == null) return text + $"`{current.nameToken.toText()}`{(text.Length != 0 ? ", which" : "")} waits at {facts.waitCause.toError()}";
			text += $"`{current.nameToken.toText()}` calls ";
			current = facts.waitVia;
		}
		return text + "a function that waits";
	}

	private static string lockedNames(FreeScope scope)
	{
		var text = "";
		foreach (var variable in scope.locks)
		{
			if (text.Length != 0) text += ", ";
			text += variable.nameToken.toText();
		}
		return text;
	}

	private static void validateBlock(LockBlock block)
	{
		foreach (var call in block.calls)
		{
			foreach (var callee in targetsOf(call))
			{
				if (!functions.TryGetValue(callee, out var facts)) continue;
				if (facts.mayLock)
					throw new Compiler.Error($"This call may lock, inside `lock {lockedNames(block.node)}` ({lockChain(callee)}). Call it after the block, or take every lock in one statement, `lock a, b {{ }}`, and pass the values down: {call.openToken.toError()}");
				if (facts.mayWait)
					throw new Compiler.Error($"This call may wait for a thread, inside `lock {lockedNames(block.node)}` ({waitChain(callee)}). The thread may need the lock: wait after the block: {call.openToken.toError()}");
			}
		}
	}

	// --- Sendable

	// A task moves to another thread with everything it holds. Why a value of this type may not, or null.
	// A type may move when each of its fields may. A `ref`, a weak reference, a raw pointer and an entity may not.
	// `@sends` on a type says it may although it holds a pointer (a collection: when its type arguments may),
	// and `@stays` says it may not although its fields could.
	internal static string? notSendable(TypeName? typeName, HashSet<TypeDefine> seen)
	{
		if (typeName == null) return null;
		if (typeName.hasPointerMarks()) return "a raw pointer does not move to another thread";
		if (typeName.isWeak()) return "a weak reference does not move to another thread";
		if (typeName.genericArgs != null)
		{
			foreach (var argument in typeName.genericArgs)
			{
				var reason = notSendable(argument.typeName, seen);
				if (reason != null) return reason;
			}
		}
		var define = typeName.getTypeDefine();
		define = define?.getTypeDefine() ?? define;
		if (define == null || define is GenericDefine) return null;
		return notSendable(define, seen);
	}

	private static string? notSendable(TypeDefine define, HashSet<TypeDefine> seen)
	{
		var name = define.nameToken.toText();
		if (define.hasAttribute<StaysAttribute>()) return $"`{name}` is marked `@stays`";
		if (define.hasAttribute<SendsAttribute>()) return null;
		if (define.definition is EnumScope || define.hasAttribute<CAttribute>() || define.isTrait()) return null;
		if (define.isEntity() || define.isAspect()) return $"`{name}` is an `{define.keyToken.toText()}`, which belongs to the main thread";
		if (!seen.Add(define)) return null;

		for (TypeDefine? current = define; current != null && !InitDefault.isHeaderType(current); current = current.getBaseDefine())
		{
			if (current.hasAttribute<StaysAttribute>()) return $"`{current.nameToken.toText()}` is marked `@stays`";
			if (current.definition is not CodeScope { varDefines: not null } body) continue;
			foreach (var field in body.varDefines)
			{
				if (!field.isMember() || field.isCompilerGenerated) continue;
				var where = $" (field `{field.nameToken.toText()}` of `{current.nameToken.toText()}`)";
				if (field.isRef()) return "a `ref` does not move to another thread" + where;
				var reason = notSendable(field.getTypeName(), seen);
				if (reason != null) return reason.Contains(" (field ") ? reason : reason + where;
			}
		}
		return null;
	}

	private static void validateTasks()
	{
		foreach (var impl in TraitImpl.all)
		{
			if (!isThreadsModule(impl.trait.ownModule) || impl.trait.nameToken.toText() != "Task") continue;
			var reason = notSendable(impl.type, new HashSet<TypeDefine>());
			if (reason != null)
				throw new Compiler.Error($"A task moves to its thread with everything it holds, and {reason}. Keep a value or an owner in `{impl.type.nameToken.toText()}` instead: {impl.token.toError()}");
		}
	}

	// --- Reach

	private static void validateReach()
	{
		foreach (var impl in TraitImpl.all)
		{
			if (!isThreadsModule(impl.trait.ownModule) || impl.trait.nameToken.toText() != "Task") continue;
			foreach (var entry in impl.functions.Values)
			{
				var seen = new HashSet<FuncDefine>();
				var path = new List<FuncDefine>();
				reach(entry, impl, seen, path);
			}
		}
	}

	private static void reach(FuncDefine function, TraitImpl task, HashSet<FuncDefine> seen, List<FuncDefine> path)
	{
		if (!seen.Add(function)) return;
		if (!functions.TryGetValue(function, out var facts)) return;
		path.Add(function);
		if (facts.globals.Count != 0)
		{
			var (global, token) = facts.globals[0];
			var route = "";
			foreach (var step in path)
			{
				if (route.Length != 0) route += ", which calls ";
				route += $"`{step.nameToken.toText()}`";
			}
			var name = global.nameToken.toText();
			throw new Compiler.Error($"`{name}` is a global that is not `@shared`, and the task `{task.type.nameToken.toText()}` can reach it on its thread through {route}. Mark it `var {name} ... @shared` and use it inside `lock {name} {{ }}`, or keep it in the task: {token.toError()}");
		}
		foreach (var call in facts.calls)
		{
			foreach (var callee in targetsOf(call)) reach(callee, task, seen, path);
		}
		path.RemoveAt(path.Count - 1);
	}

	// --- The walk

	private static void walkScope(CodeScope scope, Facts facts, FuncDefine function, LockBlock? inside)
	{
		foreach (var node in scope.nodes) walk(node, facts, function, inside);
	}

	private static void walk(Node? node, Facts facts, FuncDefine function, LockBlock? inside)
	{
		switch (node)
		{
			case FreeScope { lockTargets: not null } lockScope:
				if (inside != null)
					throw new Compiler.Error($"A `lock` is written inside `lock {lockedNames(inside.node)}` ({inside.node.keyToken.toError()}). Take them in one statement: `lock {lockedNames(inside.node)}, {lockedNames(lockScope)} {{ }}`: {lockScope.keyToken.toError()}");
				var block = new LockBlock();
				block.node = lockScope;
				facts.blocks.Add(block);
				if (!facts.mayLock)
				{
					facts.mayLock = true;
					facts.lockCause = lockScope.keyToken;
				}
				walkScope(lockScope.definition, facts, function, block);
				break;

			case FailHandler failHandler:
				walk(failHandler.node, facts, function, inside);
				walk(failHandler.handler, facts, function, inside);
				if (failHandler.block != null) walkScope(failHandler.block, facts, function, inside);
				break;
			case FaultHandler faultHandler:
				walk(faultHandler.node, facts, function, inside);
				walk(faultHandler.handler, facts, function, inside);
				if (faultHandler.block != null) walkScope(faultHandler.block, facts, function, inside);
				break;
			case FaultAction fault:
				walk(fault.value, facts, function, inside);
				break;

			case BranchAction branch:
				walk(branch.condition, facts, function, inside);
				walkScope(branch.definition, facts, function, inside);
				break;
			case MatchAction match:
				walk(match.value, facts, function, inside);
				foreach (var matchCase in match.cases) walkScope(matchCase.definition, facts, function, inside);
				break;
			case ForAction loop:
				walk(loop.condition, facts, function, inside);
				walkScope(loop.definition, facts, function, inside);
				break;
			case AllAction all:
				walkScope(all.definition, facts, function, inside);
				break;

			case VarDefine variable:
				walk(variable.assignment?.node, facts, function, inside);
				break;
			case ReturnAction ret:
				walk(ret.result, facts, function, inside);
				break;
			case FreeAction free:
				walk(free.node, facts, function, inside);
				break;
			case TakeAction take:
				walk(take.node, facts, function, inside);
				break;
			case CopyAction copy:
				walk(copy.node, facts, function, inside);
				break;

			case Parentheses paren:
				walk(paren.node, facts, function, inside);
				break;
			case Bracket { indexCall: not null } indexed:
				walk(indexed.indexCall, facts, function, inside);
				break;
			case Bracket bracket:
				walk(bracket.node, facts, function, inside);
				if (bracket.arguments != null)
				{
					foreach (var argument in bracket.arguments) walk(argument, facts, function, inside);
				}
				if (bracket is Call call) recordCall(call, facts, inside);
				break;

			case UnaryOperator unary:
				walk(unary.node, facts, function, inside);
				break;
			case BinaryOperator binary:
				walk(binary.nodeA, facts, function, inside);
				walk(binary.nodeB, facts, function, inside);
				break;
			case DotOperator dot:
				walk(dot.nodeA, facts, function, inside);
				walk(dot.nodeB, facts, function, inside);
				if (dot.implicitInitializer != null) recordCall(dot.implicitInitializer, facts, inside);
				break;
			case Name name:
				if (name.implicitInitializer != null) recordCall(name.implicitInitializer, facts, inside);
				break;
		}
	}

	private static void recordCall(Call call, Facts facts, LockBlock? inside)
	{
		facts.calls.Add(call);
		if (inside != null) inside.calls.Add(call);
		if (call.funcDefine != null && isWaitCall(call.funcDefine) && !facts.mayWait)
		{
			facts.mayWait = true;
			facts.waitCause = call.openToken;
		}
	}
}

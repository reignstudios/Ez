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

	// The body of an `all ... by` loop, which runs on the workers.
	private sealed class ByBlock
	{
		public AllAction all = null!;
		public readonly List<Call> calls = new();
		public readonly List<(VarDefine global, Token token)> globalReads = new(); // In the body, and in what it calls.
		public readonly List<(VarDefine global, Token token)> globalWrites = new(); // In the body.
		public readonly List<PendingWrite> pending = new();
		public readonly HashSet<FuncDefine> reached = new();
	}

	// A global handed to a function, which is a write when the function changes what it is given.
	// `index` is the argument, or -1 for the receiver. Settled in `finish`, once `MutationAnalysis` knows.
	private sealed class PendingWrite
	{
		public VarDefine global = null!;
		public Token token;
		public FuncDefine? callee;
		public int index;
	}

	private sealed class Facts
	{
		public readonly List<Call> calls = new();
		public readonly List<LockBlock> blocks = new();
		public readonly List<ByBlock> loops = new();
		public readonly List<(VarDefine global, Token token)> globals = new();
		public readonly List<(VarDefine global, Token token)> globalWrites = new();
		public readonly List<PendingWrite> pending = new();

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
		walkingBy = null;
		hasBy = false;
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
				throw new Compiler.Error($"`{text}` is `@shared`, so it is used only inside a `lock` of it. Write `lock {text} {{ ... }}`: {name.token.toError()}" + Compiler.guide("thread"));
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
			throw new Compiler.Error($"`@shared` is for a module-level `var`: {where}" + Compiler.guide("shared"));
		if (variable.hasAttribute<CAttribute>())
			throw new Compiler.Error($"`@shared` is not for a variable of C: {where}" + Compiler.guide("shared"));
	}

	// Once its type is known. A shared value holds plain data for now: numbers, `Bool`, an `enum`, a `struct` of those.
	internal static void validateSharedType(VarDefine variable, TypeName? typeName)
	{
		if (!variable.hasAttribute<SharedAttribute>() || typeName == null) return;
		var reason = notPlain(typeName, 0);
		if (reason != null)
			throw new Compiler.Error($"A `@shared` variable holds plain data for now (numbers, `Bool`, an `enum`, a `struct` of those), and {reason}: {variable.nameToken.toError()}" + Compiler.guide("shared"));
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
		foreach (var entry in functions)
		{
			foreach (var loop in entry.Value.loops) validateByCalls(loop);
		}
	}

	// The functions a call may run: the one it names, or every implementation of a trait's function.
	// An `@inline` function that reaches itself through `@inline` functions only has no body to put in place of the call.
	internal static void validateInline()
	{
		foreach (var entry in functions)
		{
			if (!entry.Key.hasAttribute<InlineAttribute>()) continue;
			var path = new List<FuncDefine>();
			if (!inlineReaches(entry.Key, entry.Key, new HashSet<FuncDefine>(), path)) continue;
			var route = $"`{entry.Key.nameToken.toText()}`";
			foreach (var step in path) route += $", which calls `{step.nameToken.toText()}`";
			throw new Compiler.Error($"`@inline` cannot be on a function that calls itself: {route}. Remove `@inline` from one of them: {entry.Key.nameToken.toError()}" + Compiler.guide("inline"));
		}
	}

	private static bool inlineReaches(FuncDefine from, FuncDefine target, HashSet<FuncDefine> seen, List<FuncDefine> path)
	{
		if (!functions.TryGetValue(from, out var facts)) return false;
		foreach (var call in facts.calls)
		{
			var callee = call.funcDefine;
			if (callee == null || !callee.hasAttribute<InlineAttribute>()) continue;
			path.Add(callee);
			if (callee == target) return true;
			if (seen.Add(callee) && inlineReaches(callee, target, seen, path)) return true;
			path.RemoveAt(path.Count - 1);
		}
		return false;
	}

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
					throw new Compiler.Error($"This call may lock, inside `lock {lockedNames(block.node)}` ({lockChain(callee)}). Call it after the block, or take every lock in one statement, `lock a, b {{ }}`, and pass the values down: {call.openToken.toError()}" + Compiler.guide("thread"));
				if (facts.mayWait)
					throw new Compiler.Error($"This call may wait for a thread, inside `lock {lockedNames(block.node)}` ({waitChain(callee)}). The thread may need the lock: wait after the block: {call.openToken.toError()}" + Compiler.guide("thread"));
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
				throw new Compiler.Error($"A task moves to its thread with everything it holds, and {reason}. Keep a value or an owner in `{impl.type.nameToken.toText()}` instead: {impl.token.toError()}" + Compiler.guide("thread"));
		}
	}

	// --- `all ... by`

	private static ByBlock? walkingBy;
	private static bool hasBy; // The program has an `all ... by` loop.

	// Once the modules of the program are known: a `by` loop makes it a program with threads.
	internal static void validateProgram()
	{
		if (hasBy) Compiler.usesThreads = true;
	}

	private static int userLoops; // The loops of the program around the node being walked, inside the `by` body.

	// At the header, once its parameters are resolved.
	internal static void validateBy(AllAction all)
	{
		var where = all.byToken.toError();
		hasBy = true;

		// The loop is a use of `Ez.Threads`, whose workers run it: what that module links is linked.
		FuncDefine? workers = null;
		Module? module = null;
		try { module = Compiler.ezModule?.findModule("Threads"); }
		catch (Compiler.Error) { } // Not loaded: no module of the program names it.
		if (module?.definition is CodeScope { funcDefines: not null } threads)
		{
			foreach (var candidate in threads.funcDefines)
			{
				if (candidate.nameToken.toText() == "workers") workers = candidate;
			}
		}
		if (workers == null) throw new Compiler.Error($"An `all ... by` loop runs on the workers of `Ez.Threads`. Add `using Ez.Threads`: {where}" + Compiler.guide("by"));
		all.ownModule?.addUsedFuncDefine(workers);
		if (all.ownDefine is FuncDefine function)
		{
			if (function.keyToken.kind == Token.Kind.IterKeyword)
				throw new Compiler.Error($"An `all ... by` loop in an iterator is not supported yet: {where}");
			if (function.ownDefine is TypeDefine { genericDefines.Length: > 0 })
				throw new Compiler.Error($"An `all ... by` loop in a generic type is not supported yet: {where}");
		}

		// A row that reads its parent's aspect while another thread writes that parent's row.
		foreach (var up in all.parameters)
		{
			if (!up.isUp) continue;
			var upType = up.getTypeDefine();
			foreach (var other in all.parameters)
			{
				if (other.isUp || other.getTypeDefine() != upType || upType == null) continue;
				throw new Compiler.Error($"This loop reads `{upType.nameToken.toText()}` of the node above through `up {up.nameToken.toText()}` and may write it through `{other.nameToken.toText()}`, so its rows cannot run at the same time. Remove `by`: {where}" + Compiler.guide("thread"));
			}
		}
	}

	private static bool isDeclaredInside(DataDefine variable, AllAction all)
	{
		for (var scope = variable.ownScope; scope != null; )
		{
			if (scope == all.definition) return true;
			var owner = scope.owner;
			if (owner == null || owner is FuncDefine || owner.ownScope == scope) return false;
			scope = owner.ownScope;
		}
		return false;
	}

	private static bool isUpBinding(DataDefine variable, AllAction all)
	{
		foreach (var parameter in all.parameters)
		{
			if (parameter.isUp && parameter.nameToken.isText(variable.nameToken)) return true;
		}
		return false;
	}

	private static Name? rootOf(Node? node)
	{
		for (;;)
		{
			node = TakeAction.unwrapParentheses(node!);
			if (node is DotOperator dot) node = dot.nodeA;
			else if (node is Bracket bracket and not Call) node = bracket.node;
			else break;
		}
		return node as Name;
	}

	private static bool isAssignment(Token token)
	{
		switch (token.kind)
		{
			case Token.Kind.EqualOperator:
			case Token.Kind.PlusEqualOperator:
			case Token.Kind.MinusEqualOperator:
			case Token.Kind.MultiplyEqualOperator:
			case Token.Kind.DivideEqualOperator:
			case Token.Kind.ModuloEqualOperator:
				return true;
		}
		return false;
	}

	// A name in the body of a `by` loop. The body reads what is around the loop only when it is plain data,
	// and assigns none of it.
	private static void checkByName(Name name, FuncDefine function, bool isAssigned)
	{
		var all = walkingBy!.all;
		var by = $"`all ... by` ({all.byToken.toError()})";
		if (name is TypeName) return;

		DataDefine? outer = null;
		var isMe = name.isMe;
		if (!isMe && name.define is DataDefine data)
		{
			if (data is VarDefine global && isProgramGlobal(global))
			{
				// Read here, and checked in `finish`: nothing the body can reach may assign it.
				if (!global.hasAttribute<SharedAttribute>()) walkingBy.globalReads.Add((global, name.token));
				return;
			}
			if (data.isMember()) isMe = true;
			else if (data.isLocal() && !isDeclaredInside(data, all)) outer = data;
			else if (isAssigned && isUpBinding(data, all))
				throw new Compiler.Error($"`{name.token.toText()}` is the node above, which other rows of the {by} read at the same time, so it is not assigned here: {name.token.toError()}" + Compiler.guide("thread"));
		}

		if (isMe)
		{
			if (function.ownDefine is not TypeDefine owner) return;
			if (isAssigned)
				throw new Compiler.Error($"The body of an {by} runs on several threads at once, so it does not assign a field of `me`. Write to an aspect the loop names: {name.token.toError()}" + Compiler.guide("thread"));
			var reason = notPlain(owner.selfTypeName, 0);
			if (reason != null)
				throw new Compiler.Error($"The body of an {by} runs on other threads and reads what is around the loop only when it is plain data, and {reason}. Read the field of `me` into a local before the loop: {name.token.toError()}" + Compiler.guide("thread"));
			return;
		}
		if (outer == null) return;

		var text = outer.nameToken.toText();
		if (isAssigned)
			throw new Compiler.Error($"`{text}` is declared outside the {by}, whose body runs on several threads at once, so it is not assigned here. Write to an aspect the loop names: {name.token.toError()}" + Compiler.guide("thread"));
		var why = notPlain(outer.getTypeName(), 0);
		if (why != null)
			throw new Compiler.Error($"The body of an {by} runs on other threads and reads what is around the loop only when it is plain data (numbers, `Bool`, an `enum`, a `struct` of those), and {why}: {name.token.toError()}" + Compiler.guide("enum"));
	}

	private static void validateByCalls(ByBlock loop)
	{
		var by = $"`all ... by` ({loop.all.byToken.toError()})";
		foreach (var call in loop.calls)
		{
			foreach (var callee in targetsOf(call))
			{
				if (functions.TryGetValue(callee, out var facts) && facts.mayWait)
					throw new Compiler.Error($"This call may wait for a thread, in the body of an {by} ({waitChain(callee)}). The body runs on the workers, which a wait would hold up: {call.openToken.toError()}" + Compiler.guide("thread"));
				reach(callee, $"the body of an {by}", loop.reached, new List<FuncDefine>(), loop);
			}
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
				reach(entry, $"the task `{impl.type.nameToken.toText()}`", seen, path, null);
			}
		}
	}

	// `loop` is the `by` loop whose body is followed. Its body may read a global, so those are gathered for `finish`.
	private static void reach(FuncDefine function, string who, HashSet<FuncDefine> seen, List<FuncDefine> path, ByBlock? loop)
	{
		if (!seen.Add(function)) return;
		if (!functions.TryGetValue(function, out var facts)) return;
		path.Add(function);
		var route = "";
		foreach (var step in path)
		{
			if (route.Length != 0) route += ", which calls ";
			route += $"`{step.nameToken.toText()}`";
		}
		if (loop != null)
		{
			foreach (var used in facts.globals) loop.globalReads.Add(used);
		}
		else if (facts.globals.Count != 0)
		{
			var (global, token) = facts.globals[0];
			var name = global.nameToken.toText();
			throw new Compiler.Error($"`{name}` is a global that is not `@shared`, and {who} can reach it on another thread through {route}. Mark it `var {name} ... @shared` and use it inside `lock {name} {{ }}`, or pass the value in: {token.toError()}" + Compiler.guide("thread"));
		}
		// The storage of entities is the main thread's.
		var entities = AllLoopAnalysis.entityUse(function);
		if (entities != null)
			throw new Compiler.Error($"`{function.nameToken.toText()}` {entities}, and {who} can reach it on another thread through {route}. Entities are created, freed and looped over on the main thread only: {function.nameToken.toError()}" + Compiler.guide("thread"));
		foreach (var call in facts.calls)
		{
			foreach (var callee in targetsOf(call)) reach(callee, who, seen, path, loop);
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
					throw new Compiler.Error($"A `lock` is written inside `lock {lockedNames(inside.node)}` ({inside.node.keyToken.toError()}). Take them in one statement: `lock {lockedNames(inside.node)}, {lockedNames(lockScope)} {{ }}`: {lockScope.keyToken.toError()}" + Compiler.guide("lock"));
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
				var isUserLoop = walkingBy != null && !loop.keyToken.isGenerated();
				if (isUserLoop) userLoops += 1;
				walkScope(loop.definition, facts, function, inside);
				if (isUserLoop) userLoops -= 1;
				break;
			case AllAction all:
				if (walkingBy != null)
					throw new Compiler.Error($"An `all` loop is written in the body of an `all ... by` ({walkingBy.all.byToken.toError()}), which runs on other threads. Entities are looped over on the main thread only: {all.keyToken.toError()}" + Compiler.guide("all"));
				if (!all.isBy)
				{
					walkScope(all.definition, facts, function, inside);
					break;
				}
				// The loop waits for the workers, and its body may lock.
				if (inside != null)
					throw new Compiler.Error($"An `all ... by` loop is written inside `lock {lockedNames(inside.node)}`. It waits for the workers, and its body may need the lock: run the loop after the block: {all.byToken.toError()}" + Compiler.guide("by"));
				if (!facts.mayWait)
				{
					facts.mayWait = true;
					facts.waitCause = all.byToken;
				}
				var byBlock = new ByBlock();
				byBlock.all = all;
				facts.loops.Add(byBlock);
				walkingBy = byBlock;
				userLoops = 0;
				walkScope(all.definition, facts, function, null);
				walkingBy = null;
				break;
			case BreakAction leave:
				if (walkingBy != null && !leave.isContinue && userLoops == 0)
					throw new Compiler.Error($"The rows of an `all ... by` ({walkingBy.all.byToken.toError()}) run on several threads at once, so `break` cannot end the loop. Use `continue` to skip a row: {leave.keyToken.toError()}" + Compiler.guide("by"));
				break;

			case VarDefine variable:
				// A `ref` or a pointer to a global may be written through.
				if (variable.assignment != null && variable.isLocal() && (variable.isIndirectRef() || variable.getTypeName()?.hasPointerMarks() == true))
					noteWrite(globalRoot(variable.assignment.node), variable.nameToken, facts);
				walk(variable.assignment?.node, facts, function, inside);
				break;
			case ReturnAction ret:
				if (function.returnDefine != null && (function.returnDefine.isIndirectRef() || function.returnDefine.getTypeName()?.hasPointerMarks() == true))
					noteWrite(globalRoot(ret.result), ret.keyToken, facts);
				if (walkingBy != null)
					throw new Compiler.Error($"The body of an `all ... by` ({walkingBy.all.byToken.toError()}) runs on other threads, so nothing in it leaves the function around the loop: no `return`, `fail` or `yield`: {ret.keyToken.toError()}" + Compiler.guide("by"));
				walk(ret.result, facts, function, inside);
				break;
			case FreeAction free:
				if (walkingBy != null && AllLoopAnalysis.freedTypes(free.node).Count != 0)
					throw new Compiler.Error($"An entity is freed in the body of an `all ... by` ({walkingBy.all.byToken.toError()}), which runs on other threads. Entities are freed on the main thread only: mark the row and free it in a loop without `by`: {free.keyToken.toError()}" + Compiler.guide("by"));
				noteWrite(globalRoot(free.node), free.keyToken, facts);
				walk(free.node, facts, function, inside);
				break;
			case TakeAction take:
				noteWrite(globalRoot(take.node), take.keyToken, facts);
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
				if (isAssignment(binary.token))
				{
					noteWrite(globalRoot(binary.nodeA), binary.token, facts);
					// A `ref` or a pointer that is aimed at a global may be written through.
					var targetType = binary.nodeA.getTypeName();
					var aimed = TakeAction.unwrapParentheses(binary.nodeA) is Name { define: DataDefine holder } && holder.isIndirectRef();
					if (aimed || targetType?.hasPointerMarks() == true) noteWrite(globalRoot(binary.nodeB), binary.token, facts);
					if (walkingBy != null)
					{
						var target = rootOf(binary.nodeA);
						if (target != null) checkByName(target, function, true);
					}
				}
				walk(binary.nodeA, facts, function, inside);
				walk(binary.nodeB, facts, function, inside);
				break;
			case DotOperator dot:
				walk(dot.nodeA, facts, function, inside);
				// The name after the dot is a field of what is before it, not a name of its own.
				if (dot.nodeB is Name field and not TypeName)
				{
					// A global named through its module.
					if (walkingBy != null && field.define is VarDefine named && isProgramGlobal(named)) checkByName(field, function, false);
					if (field.implicitInitializer != null) recordCall(field.implicitInitializer, facts, inside);
				}
				else walk(dot.nodeB, facts, function, inside);
				if (dot.implicitInitializer != null) recordCall(dot.implicitInitializer, facts, inside);
				break;
			case Name name:
				if (walkingBy != null) checkByName(name, function, false);
				if (name.implicitInitializer != null) recordCall(name.implicitInitializer, facts, inside);
				break;
		}
	}

	// The global that `node` names, or names a part of. A `@shared` one is not followed: a `lock` guards it.
	private static VarDefine? globalRoot(Node? node)
	{
		while (node != null)
		{
			node = TakeAction.unwrapParentheses(node);
			if (node is DotOperator dot)
			{
				if (dot.nodeB is Name tail and not TypeName && tail.define is VarDefine named && isProgramGlobal(named))
					return named.hasAttribute<SharedAttribute>() ? null : named;
				node = dot.nodeA;
			}
			else if (node is Bracket bracket and not Call) node = bracket.node;
			else break;
		}
		if (node is Name name and not TypeName && name.define is VarDefine global && isProgramGlobal(global) && !global.hasAttribute<SharedAttribute>()) return global;
		return null;
	}

	private static void noteWrite(VarDefine? global, Token token, Facts facts)
	{
		if (global == null) return;
		facts.globalWrites.Add((global, token));
		if (walkingBy != null) walkingBy.globalWrites.Add((global, token));
	}

	// A global handed to a call, as an argument or as the receiver.
	private static void notePasses(Call call, Facts facts)
	{
		if (call.arguments != null)
		{
			for (var i = 0; i < call.arguments.Length; ++i) notePass(globalRoot(call.arguments[i]), call, i, facts);
		}
		notePass(globalRoot(call.node.findMeNode()), call, -1, facts);
	}

	private static void notePass(VarDefine? global, Call call, int index, Facts facts)
	{
		if (global == null) return;
		var pass = new PendingWrite();
		pass.global = global;
		pass.token = call.openToken;
		pass.callee = call.funcDefine;
		pass.index = index;
		facts.pending.Add(pass);
		if (walkingBy != null) walkingBy.pending.Add(pass);
	}

	private static bool returnsBorrow(FuncDefine function)
	{
		var result = function.returnDefine;
		return result != null && (result.isIndirectRef() || result.getTypeName()?.hasPointerMarks() == true);
	}

	// True when the call may change the global it was handed, or hands back a way to.
	private static bool isWrite(PendingWrite pass)
	{
		var callee = pass.callee;
		if (callee == null) return true;
		if (pass.index < 0)
		{
			return MutationAnalysis.isMutating(callee) || returnsBorrow(callee);
		}
		if (callee.parameters == null || callee.parameters.Length == 0) return true;
		var parameter = callee.parameters[pass.index < callee.parameters.Length ? pass.index : callee.parameters.Length - 1];
		if (parameter is VarArgsParamDefine) return false;
		if (pass.index >= callee.parameters.Length) return true;
		var type = parameter.getTypeName();
		if (type == null) return true;
		if (type.isConst()) return false;
		if (type.hasPointerMarks() || parameter.isOut()) return true;
		if (!parameter.isIndirectRef(type)) return false;
		return MutationAnalysis.mutatesParameter(callee, pass.index) || returnsBorrow(callee);
	}

	private static void settle(List<PendingWrite> pending, List<(VarDefine global, Token token)> writes)
	{
		foreach (var pass in pending)
		{
			if (isWrite(pass)) writes.Add((pass.global, pass.token));
		}
	}

	// Runs after `MutationAnalysis`. The body of an `all ... by` reads a global when nothing it can reach assigns it:
	// while the loop runs, the only other code that runs is a task, which reaches no global of this kind.
	internal static void finish()
	{
		foreach (var facts in functions.Values)
		{
			settle(facts.pending, facts.globalWrites);
			foreach (var loop in facts.loops) settle(loop.pending, loop.globalWrites);
		}
		foreach (var facts in functions.Values)
		{
			foreach (var loop in facts.loops) validateByGlobals(loop);
		}
	}

	private static void validateByGlobals(ByBlock loop)
	{
		if (loop.globalReads.Count == 0) return;
		var by = $"`all ... by` ({loop.all.byToken.toError()})";
		var written = new Dictionary<VarDefine, Token>();
		foreach (var (global, token) in loop.globalWrites) written.TryAdd(global, token);
		foreach (var function in loop.reached)
		{
			if (!functions.TryGetValue(function, out var facts)) continue;
			foreach (var (global, token) in facts.globalWrites) written.TryAdd(global, token);
		}
		foreach (var (global, token) in loop.globalReads)
		{
			var name = global.nameToken.toText();
			if (written.TryGetValue(global, out var where))
				throw new Compiler.Error($"`{name}` is a global that the body of an {by} can change, at {where.toError()}, while its other threads read it. Assign it before the loop, or mark it `var {name} ... @shared` and use it inside `lock {name} {{ }}`: {token.toError()}" + Compiler.guide("thread"));
			var reason = notPlain(global.getTypeName(), 0);
			if (reason != null)
				throw new Compiler.Error($"The body of an {by} runs on other threads and reads a global only when it is plain data (numbers, `Bool`, an `enum`, a `struct` of those), and {reason}. Read what it needs of `{name}` into a local before the loop: {token.toError()}" + Compiler.guide("enum"));
		}
	}

	private static void recordCall(Call call, Facts facts, LockBlock? inside)
	{
		facts.calls.Add(call);
		notePasses(call, facts);
		if (walkingBy != null)
		{
			walkingBy.calls.Add(call);
			if (call.funcDefine is { keyToken.kind: Token.Kind.InitKeyword, ownDefine: TypeDefine made } && made.isEntity())
				throw new Compiler.Error($"An entity is created in the body of an `all ... by` ({walkingBy.all.byToken.toError()}), which runs on other threads. Entities are created on the main thread only: {call.openToken.toError()}" + Compiler.guide("by"));
		}
		if (inside != null) inside.calls.Add(call);
		if (call.funcDefine != null && isWaitCall(call.funcDefine) && !facts.mayWait)
		{
			facts.mayWait = true;
			facts.waitCause = call.openToken;
		}
	}
}

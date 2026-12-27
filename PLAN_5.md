# PLAN_5: threading

Step 5 of `PLAN_ALL.md`. Rewritten on 2026-12-27 from the design talk between Philip and Claude (`DRAFT_THREADS.md` and `PLAN_THREADS.md`, working notes that are not committed). Nothing here is built. Code samples show the intended language and do not compile today.

**Order (Philip, 2026-12-27):** the platform probes of `PLAN_P.md` come first, since 5a depends on what each target offers. See "Order of work".

## Principles (Philip, 2026-12-26)

- **Thread-local heaps.** Needed for the share count of `Text`, among others.
- **Single ownership tracks lifetime, and a lifetime is bound where a thing is declared**, so the checks are made at compile time and cost nothing when the program runs: as convenient as possible, with hard boundaries.
- **No accidental foot-guns.** What is shared between threads needs a lock, and the compiler must be able to prove the lock is held.
- **The category, or a trait, states the intent.** Standard practice is welcome for locks and parallel iteration.
- **Restrictions that fit the common case first** (2026-12-27). Improvements come when we run into a barrier ourselves.

## The design on one page

```ez
using Ez.Threads

var count Int @shared = 0              # Shared between threads. Usable only inside `lock`.

object Counter
{
	var me.steps Int                   # Input: moves in with the object.
	var me.done Int                    # Result: read after the thread has ended.
	init(steps Int) { me.steps = steps  me.done = 0 }

	impl as Task
	{
		func me.run()
		{
			for i = Int.countTo(me.steps)
			{
				lock count { count += 1 }
				me.done += 1
			}
		}
	}
}

init main()
{
	var tasks = Tasks<Counter>()
	for i = Int.countTo(10) { tasks.add(Counter(3)) }

	var done = 0
	for task = tasks.each() { done += task.done }       # Waits for every task first.

	lock count { IO.print("Final count: `count`, steps done: `done`") }
}
```

- **Locking is the language's**: one attribute, `@shared`, and one statement, `lock`. There is no lock type in the library.
- **A thread is the library's**: a trait, `Task`, and two types, `Thread<T Task>` and `Tasks<T Task>`, in `Ez.Threads`. There is no `thread` category.
- **The compiler's part is three facts about functions and one about types**: what a thread can reach, what may lock, what may wait; and what is `Sendable`.

## 5a. Runtime state for each thread

**Checked** (2026-12-26) in `Ez.Library.C/Ez.h` and the generated C: the process-wide state is `Ez__failed`, `Ez__faulted`, `Ez__fault`, `Ez__free_depth`, `Ez__lost_chain`, `Ez__lost_pool` and the fixed allocator `EzFixedAlloc_heap`; each heap type's `_lost`, `_lost_depth` and `_dead` lists; each `entity` and `aspect` type's storage, counts and `all` tables. Nothing starts a thread or uses thread-local storage today.

- All of the first two groups is declared through one macro, `EZ_THREAD`: `_Thread_local`, `__thread` or `__declspec(thread)` by compiler and standard.
- **A program that starts no thread pays nothing.** The compiler sees the whole program, so it knows whether any type implements `Task`. If none does, `EZ_THREAD` is empty and the C is what it is today.
- **To measure before choosing** (the probe, `PLAN_P.md`, prints it as `ThreadLocalCost`): older MinGW GCC emulates thread-local storage with a function call for each access, which could be felt in `free` and in every error check. **Measured on Windows x64 with GCC 16.2 (2026-12-27): about 1.2 times a plain read**, so not emulated there. **Measured on Linux x64 with GCC 16.2.1 and Clang 23.1.8 (2026-12-27): 0.93 to 1.00 times a plain read**, so a thread-local read is free there. Where a target does show a high cost, the state moves into one struct for each thread, and generated functions fetch its pointer once.
- **What "a heap for each thread" means** (checked in `Ez.h`, 2026-12-27). There are two allocators:
	- **Flexible** (`RAM.allocFlex`: `List`, `Text` buffers) is `malloc`, `realloc` and `free`. Those are safe from any thread, and a block may be freed by another thread than the one that made it. Nothing changes.
	- **Fixed** (heap instances) is `EzFixedAlloc`, a bump allocator on one global page chain, with a list of freed blocks (`_dead`) for each type. Neither has a lock. Each thread gets its own page chain and its own lists.
- **Memory moves between heaps.** A block is freed into the lists of the thread that frees it. An object made on a worker can outlive it (a result in its task), so a thread that ends does not unmap its pages: it hands its page chain and its lists to a shared pool, and the next thread that starts takes them from there. That is the only moment that takes a lock. Pages are unmapped at exit, as today.
- **For the optimisation phase, not now** (Philip): a switch for one shared fixed heap with a lock at each allocation, to measure against this, beside other switches for A/B comparison. `TODO.md`.
- **Entity and aspect storage stays the main thread's.** Code a thread can reach may not create, free or loop over entities until 5e.

**Built 2026-12-27**, except the handing over at a thread's end: `EZ_THREAD` in `Ez.h` on the fixed heap, the open `free` scopes and the raised errors, and on each heap type's `_lost`, `_lost_depth` and `_dead` (`VarDefine.isThreadLocal`). The compiler writes `#define EZ_THREADS` at the top of every file when `Ez.Threads` is among the built modules (`Compiler.usesThreads`). `Ez__failed` and `Ez__faulted` are only addresses and stay as they are. A thread that ends leaves its pages mapped and what it had freed unused: taking those over needs each type's lists to be reachable from one place, which they are not while they are separate variables. Workers of `Tasks` live as long as the program, so this is felt only by a program that starts and ends many `Thread`s.

## 5b. `Task`, `Thread` and `Tasks`

**Built 2026-12-27: `Task` and `Thread`** (`Ez.Library/Ez/Threads.z`, the C layer at the end of `Ez.h`, tests `Pass/Threads/ThreadTask` and `ThreadHeaps`). A thread is started with the task as a reference of the trait, and the C entry calls entry 2 of its table. `Tasks` and the shared workers were built the same day (test `Pass/Threads/TasksPool`): one queue and one lock for the program, in `Ez.h`. `Task` is declared `trait Task Object`, since a reference of a trait is to an `object` or `entity` only (`Fail/TaskStruct`). Not built: the checks the compiler makes at `impl as Task`. A waiting thread does not help with queued tasks, so a task must not wait for a `Tasks` itself: with every worker waiting, nothing would run. Rule 3 of 5c will refuse that inside a `lock`; outside one it is not refused yet.

```ez
# Ez/Threads.z
trait Task Object { func me.run() }

object Thread<T Task>
{
	var me.task T @hidden               # Nobody outside this module can name it while the thread runs.

	init(in task T) { ... }             # The task moves in. Starts the thread.
	func me.await() ref T { ... }       # Waits until the thread has ended, then lends the task.
	fini() { ... }                      # Waits too: a thread is never left running behind its owner.
}

object Tasks<T Task>
{
	init() { ... }
	func me.add(in task T) { ... }      # Queues the task.
	func me.await() { ... }             # Waits until every task has run.
	iter me.each() ref T { ... }        # Waits, then lends each task.
	fini() { ... }
}
```

- **Workers are shared.** A program has several `Tasks`, one for each kind of task. They all hand their work to one set of worker threads, one for each core but the main one, made when the first is needed. A parallel `all` (5e) uses the same workers.
- **The task's fields are the thread's own state**: inputs, working data, results. A task is an object, so several workers of one kind are several objects, and no thread-local variable is needed.
- **The task cannot be reached while it runs.** `await()` is the only way to it, and it waits first. It can be called any number of times.
- **No function values and no closures are needed.** A closure in other languages is the code plus what it captured; here the trait function is the code and the object's fields are what it carries.
- **The compiler knows `Ez.Threads.Task` by type**, as it knows `GPU.Shader`. Where a type writes `impl as Task`:
	- the type must be `Sendable` (5d);
	- its `run` is a thread entry: what it can reach is checked by the reach rule (5c);
	- `run` cannot `fail` or `fault` out, by the rule every trait function has today. When `@may(fault)` exists for trait functions, a fault that leaves `run` arrives at `await()`.
- **Why generic and not a trait-typed owner**: `run` is called directly, and `await()` lends the task with its real type. Ez has no downcast.

## 5c. Shared values: `@shared` and `lock`

**Built 2026-12-27** (`ThreadAnalysis.cs`; the `lock` block is a `FreeScope` with `lockTargets`; `struct EzLock` in `Ez.h`; tests `Pass/Threads/SharedLock` and eight under `Fail`: `SharedOutsideLock`, `SharedLocal`, `SharedNotPlain`, `LockInsideLock`, `LockCallLocks`, `LockAwait`, `LockBorrowEscapes`, `TaskReachesGlobal`). How it differs from the text below:

- **A `lock` block is a `free` scope too.** That gave every way out of the block, and the rule that a borrow does not leave it, from code that existed. Its effect: an object freed inside the block is destroyed when the block is left, after the locks are released.
- **The fixed order of several locks is by the variable's full name**, not by where it is declared.
- **`lock` is not a reserved word.** It starts a statement only inside a function, where a name follows it on the same line.
- **Not followed by "may lock", "may wait" and the reach rule**: a function that runs without a written call (a `fini`, an operator, `_copy`).
- A type-level `var` is not counted as a global by the reach rule yet.

### `@shared`

```ez
var count Int @shared = 0
var best Score @shared                 # A struct of plain data.
```

- **Only a module-level `var` takes it.** So a shared value is always a global, its life is the program's, and nothing is counted.
- **The compiler keeps a lock beside the variable.** It is a constant in the program's data (Windows and pthreads both have a constant initial value for one), so it exists before `main` runs and needs no setup.
- **The name may be used only inside a `lock` of it**, on every thread, the main one included. This is the rule a checked optional follows: outside the block the name can do nothing, inside it is the value. Assigning it is a use like any other.
- **The type is plain data at first**: numbers, `Bool`, an `enum`, a `struct` of those, a fixed array of those. A type that holds a `Text` or an owner follows with `_send` (5d).
- **Later, if needed**: a lock kind of the program's own, as `@shared(SpinLock)` naming a type with `lock()` and `unlock()`.

### `lock`

```ez
lock count { count += 1 }

lock count, best                       # Several at once: always taken in one fixed order.
{
	if count > best.value { best.value = count }
}

lock n = Stats.count { n += 1 }        # A shorter name for a long path. The same statement.
```

- The lock is released on every way out of the block: its end, `return`, `break`, `continue`, `fail`, `fault`.
- A borrow of the value does not outlive the block: it may not be assigned to a `ref` declared outside, or returned. Handing the value to a function as a parameter is how a helper works on it:

```ez
func raise(ref score Score, value Int) { if value > score.value { score.value = value } }

func finish(value Int) { lock best { raise(best, value) } }
```

- `lock` has the shape of `for name = ... { }`: something bound for a block. A later `use name = ... { }` would be the third of that family, with its own word.

### The three rules

Each function gets two facts of the kind the compiler already keeps ("may free X", "may fault"): **may lock**, true when it has a `lock` statement or calls a function that has; and **may wait**, the same for `await`.

1. **Inside a `lock` block nothing may lock**: no `lock` statement, and no call of a function that may lock. The error names the function and the line of its `lock`.
2. **Several locks are taken in one statement**, in an order the compiler fixes (the order the variables are declared in the program).
3. **Inside a `lock` block nothing may wait** for a thread.

What they give:

- **No deadlock between `lock` statements, proven at compile time.** A thread holds the locks of at most one statement, and a statement takes them in a fixed order. Taking a lock twice, and taking two in opposite orders, cannot be written.
- **No hidden lock in a call made under a lock.**
- **Locks rise.** When a helper locks and its caller holds a lock, the compiler asks for what is wanted anyway: lock once, higher up, and hand the values down as parameters. A function that takes `ref score Score` says in its signature what it works on, and cannot lock.

What they cost: logging or counting from inside a lock is refused when the logger locks too. It is done after the block, or both are locked together. If rule 1 proves too strict, it can be relaxed to "when the order is provable" without breaking a program that compiles.

A lock inside the C runtime or a library's C code (the allocator, a queue's own mutex) is not a `lock` statement and takes no part. Those are leaf locks that call nothing back.

### What a thread can reach

**The reach rule: code that the `run` of a `Task` can reach may touch a global only if it is `@shared`**, and then inside `lock`. A plain global, and a type-level `var`, belong to the main thread. The error names the global and the path of calls from `run`.

- A `def` is not a global and is read from anywhere.
- The facts are of the kind step A and step 3 introduced ("may free X"), with one more: "touches global G". A call through a trait takes the union of the functions it may reach.
- "Tracking what code a thread can reach will be important information for us in other ways going forward" (Philip). It is kept as a set of functions, not only as an error check.
- **To check when this is built**: which functions of `Ez.Library` touch a plain global, since those become main-thread functions. `IO` through C's `stdio` is safe from any thread.

## 5d. `Sendable` and `_send`

**Built 2026-12-27: the question, asked at `impl as Task`** (`ThreadAnalysis.notSendable`; `@sends` and `@stays`; the collections and `Text` are marked `@sends`; tests `Fail/TaskHoldsRef` and `Fail/TaskHoldsPointer`). **Not built: `_send`**, so a `Text` that is given to a task while someone else holds it is still a race on its count, and `@shared` still takes plain data only. `Sendable` is not yet a name that can be written as a constraint.

**Built 2026-12-27, the second part: `send`.** Philip chose a member a type writes itself over the compiler knowing the collections, so that a collection of the program is no different from one of the library. `send() { }` is a member beside `copy()`, `send x` is a statement beside `free x`, and the compiler writes `_send` for each `object`, `piece` and `tuple` from its fields (`SendAction`, `TypeDefine.injectSendFuncCode`, `Lowering.lowerSend`). `Text`, `Array`, `Cache`, `List`, `Many` and `Some` declare `send()`. **The crossings are written in the library, not injected**: `Thread` and `Tasks` say `send task`. Tests `Pass/Threads/SendValue`, `Pass/Threads/TaskTexts` (fails 2 runs in 4 without the sends), `Fail/SendMissing`, `Fail/SendPointer`. **Still not built**: a `@shared` variable of more than plain data, which needs the compiler to send what passes into and out of a `lock`.

**`Sendable` is a question the compiler answers about a type from its fields**, as it answers `Zeroable`. Nobody writes it on a type, and nothing is checked when the program runs. It is used as a constraint: `Channel<T Sendable>`, and every `Task`.

- **Never sendable**: a `ref`, a weak reference to something outside the value, a raw pointer, an entity.
- **Two attributes for what the compiler cannot see**:
	- `@sends` on a type that holds a raw pointer its author knows may move (a handle of a C library that is safe on any thread).
	- `@stays` on a type that must stay on its thread although its fields look movable: a window, a GPU device (SDL's main-thread rule).

**Being sendable costs nothing. Crossing costs something for `Text` only.** An owner has one holder by the rules of the language, so moving it to another thread is handing over a pointer. A `Text` can have several holders in one thread, through its count, which is not atomic. So where a value crosses, each `Text` in it must have one holder: a literal and a buffer with one holder are left as they are, and a buffer with several holders has its bytes copied, once.

**`_send` is the function the compiler writes for each type to do that**, beside `_copy`, `_free` and `_kill`. It walks the value that crosses, never the shared value it came from, and is linear in it, as `_copy` and `_free` are. For a type with no `Text` in it the function is empty and no call is written.

Where it is written:

```ez
var names List<Text> @shared

func first() Text
{
	lock names { return names[0] }      # _send here, on this one Text. Its bytes are copied: the list still holds it.
}

func add(name Text)
{
	lock names { names.add(name) }      # _send here, on `name`. The caller still holds it: its bytes are copied.
}

func addMine(in name Text)
{
	lock names { names.add(take name) } # _send here. One holder: one check, no copy.
}

func snapshot() List<Text>
{
	lock names { return copy names }    # _send here, on the new list: every entry is checked and copied.
}                                       # The `copy` is written, so the cost is visible.

func longest() Int
{
	lock names
	{
		var most = 0
		for name = names.each() { most = most.max(name.count) }
		return most                     # An Int. Nothing is sent.
	}
}
```

```ez
var paths = readPaths()                 # A thousand Texts, each held by this list alone.
var thread = Thread<Loader>(Loader(take paths))    # _send here, on the Loader: a thousand count checks, no copy.
```

- **The crossings**: a value given to an `in` parameter whose type is a `Sendable` type parameter (starting a thread, adding to a pool, a channel's `send`), and a value that passes into or out of a `lock` block of a shared value that is not plain data.
- A task coming back through `await()` needs no `_send`: its thread has ended, so nobody else holds what it made.
- **Order**: plain data in `@shared` needs no `_send`, so 5c is built first with that limit. `_send` is needed for a task that holds a `Text` at all, so it comes with or right after 5b.

## 5e. Parallel `all`: `by`

```ez
all place Place3D, orbit Orbit by 64        # Pieces of 64 rows, handed to the workers.
{
	place.position = orbit.at(time)
}

all place Place3D, orbit Orbit by * { ... }   # The runtime picks the size.
```

**Built 2026-12-27** (`Lowering.lowerByLoop`, the checks in `ThreadAnalysis.cs`, `Ez_all_run` in `Ez.h`; tests `Pass/Threads/AllBy` and nine under `Fail`: `ByAssignsOuter`, `ByReadsObject`, `ByGlobal`, `ByUpWrites`, `ByCreates`, `ByReturn`, `ByBreak`, `ByInsideLock`, `TaskLoopsEntities`). How it was built, and how it differs from the text below:

- **The loop becomes a C function of its own**, written after the function that holds it. Every worker and the calling thread run all of it, and each takes the pieces that are its: piece `p` of an entity type's rows belongs to thread `p % threads`. Nothing is queued for each piece, and no thread takes another's pieces when it runs out, so rows of very unequal cost are evened out only by pieces being small (`by *` makes four for each thread).
- **What the body reads of the function around it is reached through a pointer**, which holds because that function waits. So the body may read plain locals, and may assign none: the compiler refuses both an assignment and a read of anything that is not plain data.
- **A total cannot be summed in a local.** It goes through a `@shared` variable today, which is a lock for each row that adds. A sum that each thread keeps and the loop adds up at the end is the obvious next thing to design.
- **Freeing an entity in the body is an error**, not deferred to a list for each worker.
- **The `up` rule is by type**: an `up` parameter of an aspect type that the loop also binds. The compiler does not yet find what a body writes.
- **Measured on this machine (32 cores)**: 200000 rows, a body of 2000 multiplications, five passes: 12.8 s without `by`, 0.49 s with `by *`.
- Not supported yet: a `by` loop in an iterator, in a generic type's function, or inside another `by` loop.

- **An `all` without `by` runs on one thread.** `by` takes a number of rows or `*`. The slot can take more later. (An attribute after the last parameter, `@parallel`, would read as that parameter's.)
- The rows are split among the shared workers, which borrow the storage for the length of the loop.
- **The compiler finds what the body writes.** It may write and read only the aspects the loop names. A `const` in the header (`orbit const Orbit`) as a written promise is in `TODO.md` until it is needed.
- **A loop whose body reads, through `up`, an aspect the loop writes cannot take `by`** (the transform loop of Fleet). Running such a loop level by level down the tree can come later.
- **Built 2026-12-27, asked for by Philip: the body reads a plain-data global that nothing it can reach changes** (`ThreadAnalysis.finish`, which runs after `MutationAnalysis`; tests `Pass/Threads/AllByGlobal`, `Fail/ByGlobal`, `Fail/ByGlobalRef`, `Fail/ByGlobalText`). A task still reaches no plain global, because the main thread runs on beside it.
- The body may not change a plain global, create an entity, or start an `all` loop over an aspect it writes. A `free` of an entity is deferred, as in cases 1 and 3 of step 3: each worker keeps a list, merged after the loop.
- The body is thread code, so the reach rule and the three `lock` rules apply to it as they do to a `run`.

**Where this leads** (not planned, recorded so the door stays open): whole tasks running in parallel on different aspects. The compiler knows from each `all` header which aspects a body reads and writes, so a task's claim needs no syntax: it is the union of its loops. `Tasks` would run two tasks together when their claims do not clash, and queue creating and freeing until they have ended. Until then, code a thread can reach may not create, free or loop over entities.

## Channels

Left out of the first version: a task carries its input in and its result out. A library type for talking to a thread while it runs (`Channel<T Sendable>`) is to be designed with Philip later.

## What is not in the design, and why

| Dropped | Why |
|---|---|
| A `thread` category | A thread has no storage rule of its own. Everything it needs is about crossing (types) or reach (functions). A category would add a row to every table of the type rules for a type most programs declare a few times. |
| `module Loader Thread` | One module is one thread. A task object gives the same isolation and can be made several times. It can return as sugar over a task. |
| A `Shared<T>` type, a `Lock` guard, a `Lockable` trait | The statement does their work, and a statement's held region is its block, which is what makes the three rules provable. A guard is a value that can move. |
| A counted shared value (Rust's `Arc`) | A second counted type beside `Text`, and two owners of one value. A shared value is a global. |
| Function values as a thread's entry | A bare function carries no inputs, so every input becomes a global. |
| Atomic counts for `Text` | Costs every program. Heaps are per thread instead. |

Kept open on purpose: scoped threads that borrow a local (a real lifetime rule, and probably another `tuple`), and per-thread globals reached without passing the task along (`@perThread`). Neither is blocked by this design.

A general rule came out of the talk that threading no longer depends on: **a borrow read from a `tuple` that has a `fini` ends with that tuple.** It is right for guards a program writes itself (a mapped buffer, a scope object). It breaks nothing that exists (checked 2026-12-27: no tuple in the library, the examples, Rain or the tests has both a borrow and a `fini`). It is recorded in `TODO.md`.

## Order of work

| Part | Gives | Needs first |
|---|---|---|
| P | The probe run on each platform, with what it says about threads (`PLAN_P.md`, section 7) | AgentSSH |
| 5a | Runtime state for each thread, at a measured cost | P: which thread-local form each target has |
| 5b | `Task`, `Thread`, `Tasks`, a C layer for Windows threads and pthreads | 5a. A constructor that finds its type argument makes `Thread(Counter(3))` possible, and is not required |
| 5c | `@shared`, `lock`, the three rules, the reach rule; plain data only | 5b for a test with two threads. The checks themselves need only the compiler |
| 5d | `Sendable`, `_send`, `@sends` | 5b |
| 5e | `all ... by` | 5c, 5d |

- 5c's compile-time rules can be built and tested before any thread exists, since they are checks on source.
- From 5b on, the thread tests run under a thread checker (`-fsanitize=thread` with Clang on Linux): a suite that passes proves little about races.

## Gotchas

- SDL and the GPU API have main-thread rules whatever Ez allows: the window, events and most GPU calls stay on the main thread. A loader task hands bytes back, and the main thread uploads them.
- `Ez.Library.C` gains its first system-specific code (Windows threads and pthreads). Step P's claimed files select it.
- `@shared` data is locked even on the main thread before any thread exists. An uncontended lock is a few nanoseconds; one rule for every thread is worth that.

## Decided on the way (Philip, 2026-12-27)

- A `@shared` variable needs `lock` on the main thread too, before any thread exists: "expected, consistent and simple".
- A `Thread` that goes out of scope waits for its task. It is never detached.
- `run` cannot `fail` or `fault` out for now. The rules for that are for later.
- Plain globals are the main thread's. A global dedicated to one other thread is worth exploring later.
- No channels, and no entities in thread code, in the first version.
- The first real program for this is a ray tracing benchmark (with Rust, C++ and C# versions, threaded) that will be the goal post of an optimisation step after this one, and later for SIMD.

No question is open.

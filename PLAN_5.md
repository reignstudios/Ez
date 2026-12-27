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
	var pool = TaskPool<Counter>()
	for i = Int.countTo(10) { pool.add(Counter(3)) }

	var done = 0
	for task = pool.each() { done += task.done }       # Waits for every task first.

	lock count { IO.print("Final count: `count`, steps done: `done`") }
}
```

- **Locking is the language's**: one attribute, `@shared`, and one statement, `lock`. There is no lock type in the library.
- **A thread is the library's**: a trait, `Task`, and two types, `Thread<T Task>` and `TaskPool<T Task>`, in `Ez.Threads`. There is no `thread` category.
- **The compiler's part is three facts about functions and one about types**: what a thread can reach, what may lock, what may wait; and what is `Sendable`.

## 5a. Runtime state for each thread

**Checked** (2026-12-26) in `Ez.Library.C/Ez.h` and the generated C: the process-wide state is `Ez__failed`, `Ez__faulted`, `Ez__fault`, `Ez__free_depth`, `Ez__lost_chain`, `Ez__lost_pool` and the fixed allocator `EzFixedAlloc_heap`; each heap type's `_lost`, `_lost_depth` and `_dead` lists; each `entity` and `aspect` type's storage, counts and `all` tables. Nothing starts a thread or uses thread-local storage today.

- All of the first two groups is declared through one macro, `EZ_THREAD`: `_Thread_local`, `__thread` or `__declspec(thread)` by compiler and standard.
- **A program that starts no thread pays nothing.** The compiler sees the whole program, so it knows whether any type implements `Task`. If none does, `EZ_THREAD` is empty and the C is what it is today.
- **To measure before choosing** (the probe, `PLAN_P.md`, prints it as `ThreadLocalCost`): older MinGW GCC emulates thread-local storage with a function call for each access, which could be felt in `free` and in every error check. **Measured on Windows x64 with GCC 16.2 (2026-12-27): about 1.2 times a plain read**, so not emulated there. **Measured on Linux x64 with GCC 16.2.1 and Clang 23.1.8 (2026-12-27): 0.93 to 1.00 times a plain read**, so a thread-local read is free there. Where a target does show a high cost, the state moves into one struct for each thread, and generated functions fetch its pointer once.
- **Memory moves between heaps.** A block is freed into the lists of the thread that frees it. A thread that ends hands its lists to a shared pool, and a list over a size limit is trimmed to it. Those two moments are the only ones that take a lock.
- **Entity and aspect storage stays the main thread's.** Code a thread can reach may not create, free or loop over entities until 5e.

## 5b. `Task`, `Thread` and `TaskPool`

```ez
# Ez/Threads.z
trait Task { func me.run() }

object Thread<T Task>
{
	var me.task T @hidden               # Nobody outside this module can name it while the thread runs.

	init(in task T) { ... }             # The task moves in. Starts the thread.
	func me.await() ref T { ... }       # Waits until the thread has ended, then lends the task.
	fini() { ... }                      # Waits too: a thread is never left running behind its owner.
}

object TaskPool<T Task>
{
	init() { ... }                      # One worker for each core but the main one.
	func me.add(in task T) { ... }      # Queues the task.
	func me.await() { ... }             # Waits until every task has run.
	iter me.each() ref T { ... }        # Waits, then lends each task.
	fini() { ... }
}
```

- **The task's fields are the thread's own state**: inputs, working data, results. A task is an object, so several workers of one kind are several objects, and no thread-local variable is needed.
- **The task cannot be reached while it runs.** `await()` is the only way to it, and it waits first. It can be called any number of times.
- **No function values and no closures are needed.** A closure in other languages is the code plus what it captured; here the trait function is the code and the object's fields are what it carries.
- **The compiler knows `Ez.Threads.Task` by type**, as it knows `GPU.Shader`. Where a type writes `impl as Task`:
	- the type must be `Sendable` (5d);
	- its `run` is a thread entry: what it can reach is checked by the reach rule (5c);
	- `run` cannot `fail` or `fault` out, by the rule every trait function has today. When `@may(fault)` exists for trait functions, a fault that leaves `run` arrives at `await()`.
- **Why generic and not a trait-typed owner**: `run` is called directly, and `await()` lends the task with its real type. Ez has no downcast.

## 5c. Shared values: `@shared` and `lock`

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
func raise(score ref Score, value Int) { if value > score.value { score.value = value } }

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
- **Locks rise.** When a helper locks and its caller holds a lock, the compiler asks for what is wanted anyway: lock once, higher up, and hand the values down as parameters. A function that takes `score ref Score` says in its signature what it works on, and cannot lock.

What they cost: logging or counting from inside a lock is refused when the logger locks too. It is done after the block, or both are locked together. If rule 1 proves too strict, it can be relaxed to "when the order is provable" without breaking a program that compiles.

A lock inside the C runtime or a library's C code (the allocator, a queue's own mutex) is not a `lock` statement and takes no part. Those are leaf locks that call nothing back.

### What a thread can reach

**The reach rule: code that the `run` of a `Task` can reach may touch a global only if it is `@shared`**, and then inside `lock`. A plain global, and a type-level `var`, belong to the main thread. The error names the global and the path of calls from `run`.

- A `def` is not a global and is read from anywhere.
- The facts are of the kind step A and step 3 introduced ("may free X"), with one more: "touches global G". A call through a trait takes the union of the functions it may reach.
- "Tracking what code a thread can reach will be important information for us in other ways going forward" (Philip). It is kept as a set of functions, not only as an error check.
- **To check when this is built**: which functions of `Ez.Library` touch a plain global, since those become main-thread functions. `IO` through C's `stdio` is safe from any thread.

## 5d. `Sendable` and `_send`

**`Sendable` is a question the compiler answers about a type from its fields**, as it answers `Zeroable`. Nobody writes it on a type, and nothing is checked when the program runs. It is used as a constraint: `Channel<T Sendable>`, and every `Task`.

- **Never sendable**: a `ref`, a weak reference to something outside the value, a raw pointer, an entity.
- **Two attributes for what the compiler cannot see**:
	- `@sends` on a type that holds a raw pointer its author knows may move (a handle of a C library that is safe on any thread).
	- The reverse, for a type that must stay on its thread although its fields look movable: a window, a GPU device (SDL's main-thread rule). The name is open; Rain needs it.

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

## 5e. Parallel `all` (still a sketch)

```ez
all place Place3D, const orbit Orbit @parallel
{
	place.position = orbit.at(time)
}
```

- The rows are split among the workers of the pool, which borrow the storage for the length of the loop.
- The body may write only the aspects it names without `const`, and read only those it names. It may not touch a plain global, create an entity, or start an `all` loop over an aspect it writes. A `free` of an entity is deferred, as in cases 1 and 3 of step 3: each worker keeps a list, merged after the loop.
- The body is thread code, so the reach rule and the three `lock` rules apply to it as they do to a `run`.
- `@parallel` is a placeholder spelling.

## Channels

A library type, `Channel<T Sendable>`, with `send(in value T)` and `receive() out T`, for talking to a thread while it runs. Its lock is inside its C code. Not needed for the first version: a task carries its input in and its result out.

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
| 5b | `Task`, `Thread`, `TaskPool`, a C layer for Windows threads and pthreads | 5a. A constructor that finds its type argument makes `Thread(Counter(3))` possible, and is not required |
| 5c | `@shared`, `lock`, the three rules, the reach rule; plain data only | 5b for a test with two threads. The checks themselves need only the compiler |
| 5d | `Sendable`, `_send`, `@sends` | 5b |
| 5e | Parallel `all` | 5c, 5d, and the two questions below |

- 5c's compile-time rules can be built and tested before any thread exists, since they are checks on source.
- From 5b on, the thread tests run under a thread checker (`-fsanitize=thread` with Clang on Linux): a suite that passes proves little about races.

## Gotchas

- SDL and the GPU API have main-thread rules whatever Ez allows: the window, events and most GPU calls stay on the main thread. A loader task hands bytes back, and the main thread uploads them.
- `Ez.Library.C` gains its first system-specific code (Windows threads and pthreads). Step P's claimed files select it.
- `@shared` data is locked even on the main thread before any thread exists. An uncontended lock is a few nanoseconds; one rule for every thread is worth that.

## Open questions

1. **Parallel `all`: may a body read its parent's aspect when the loop writes that aspect** (`place` and `up parent Place3D?` in Fleet)? Allowing it means the loop runs level by level down the tree. Refusing it keeps transform updates on one thread.
2. **How is a parallel loop marked**: `@parallel`, a word before `all`, or nothing, with the compiler splitting every loop whose body passes the checks?
3. **`TaskPool`: how many workers, and may a program make more than one pool?**
4. **The name of the "stays on its thread" attribute.**

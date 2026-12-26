# PLAN_5: threading (draft for discussion)

Step 5 of `PLAN_ALL.md`. Nothing here is built, and nothing below "Already decided" is decided. Every code sample is a proposal and does not compile today.

## Already decided (from `PLAN_ALL.md`)

- **Isolated by default.** Each thread has its own heap: its own per-type lists, allocator state and `free { }` state, with no guard on any of them. Values cross between threads by transfer of an owner. Sharing is the marked exception, and `lock` exists for it.
- **Manual threads and parallel `all` loops are planned together**, the manual form first.
- Philip's leaning: a `thread` category as the home of thread-local state, with plain globals staying a main-thread thing.

## Philip's principles for this step (2026-12-26)

Whatever form is chosen stands on these. Philip is open to standard practice for locks and parallel iteration, as other languages have them.

- **Thread-local heaps.** Needed for the share count of `Text`, among others.
- **Single ownership tracks lifetime, and a lifetime is bound where a thing is declared**, so the checks are made at compile time and cost nothing when the program runs: as convenient as possible, with hard boundaries.
- **No accidental foot-guns.** What is shared between threads needs a lock, and the compiler must be able to prove the lock is held.
- **The category states the intent.** More keywords are acceptable if they help. A trait may do it instead, as `GPU.Shader` does for shaders: a `Thread` trait for a `module`, which isolates its global state and its root owners from other threads, in a way the compiler can guard and a user can extend. See "5b, second form".

## What exists today

**Checked** in `Ez.Library.C/Ez.h` and the generated C (2026-12-26):

- Process-wide runtime state: `Ez__failed`, `Ez__faulted`, `Ez__fault` (the pending error), `Ez__free_depth`, `Ez__lost_chain`, `Ez__lost_pool`, and the fixed allocator `EzFixedAlloc_heap`.
- Per heap type, in the generated C: `_lost`, `_lost_depth` and `_dead` lists.
- Per `entity` and `aspect` type: the storage arrays, their counts, and the `all` tables.
- `Text` shares its buffer with a count that is not atomic.
- Nothing in the compiler, the library or the C runtime starts a thread, uses thread-local storage or an atomic. The only neighbour is `C/Signal.z`.
- The build has a `[C] Standard` setting (C90 to C23). Thread-local storage is `_Thread_local` from C11, and `__thread` or `__declspec(thread)` as an extension before that.

## Proposal

Four parts, each usable when it is built. 5a changes no language rule.

### 5a. Runtime state for each thread

- Everything in the first three bullets above is declared through one macro, `EZ_THREAD`, which is `_Thread_local`, `__thread` or `__declspec(thread)` by compiler and standard.
- **A program that starts no thread pays nothing.** The compiler sees the whole program, so it knows whether any `thread` type is constructed. If none is, `EZ_THREAD` is empty and the C is what it is today.
- **To measure before choosing**: MinGW GCC on Windows emulates thread-local storage with a function call for each access, which could be felt in `free` and in every error check. If it is, the state moves into one struct for each thread, and generated functions fetch its pointer once. The step P profile says which form a target uses.
- A freed object goes to the dead list of the thread that freed it. With owners moving between threads, memory migrates: a thread that only receives and frees grows its lists, and one that only makes and sends never reuses. Proposed answer: a thread hands its lists back to a shared pool when it ends, and a list over a size limit is trimmed to it. This needs a lock only at those two moments.

### 5b. A `thread` is a category

```ez
thread Loader
{
	var me.pending List<Text>     # This thread's own state: what a "thread-local global" is.
	var me.cache MeshCache

	init(paths List<Text>)        # Runs on the thread that starts it. The arguments move in.
	{
		me.pending = paths
	}

	func me.run() List<Mesh>      # Runs on the new thread. What it gives back moves out.
	{
		var meshes List<Mesh>
		for path in me.pending { meshes.add(me.cache.load(path)) }
		return meshes
	}
}

init main()
{
	var loader = Loader(paths)    # Starts the thread.
	var meshes = loader.join()    # Waits, and takes what `run` gave back.
}
```

- **The fields are the thread's state.** They are made on the starting thread by `init`, then belong to the new thread until `join`. This is the answer to "an easy construct for thread-local globals": they are fields, reached through `me`, and no new kind of variable is needed.
- **Constructing starts it; `join()` ends it.** A thread value that goes out of scope without `join` is joined there, as an owner is dropped there. There is no detached thread.
- **`run` is the one entry.** Its result type is what `join()` gives. With no result, `join()` gives nothing.
- **A fault that leaves `run` arrives at `join()`**, which is then a function that may fault (question 5.5 of `PLAN_ALL.md`, answered the obvious way). The same for `fail`.
- **Talking while it runs**: a library type, `Channel<T>`, with `send(value)` that moves the value in and `receive()` that moves it out. A channel is a field of the thread or an argument of its `init`. It is the only library type in this plan that holds a lock inside.

### 5b, second form: a module with the `Thread` trait

Philip's idea (2026-12-26), in the shape `GPU.Shader` already has:

```ez
module Loader Thread
{
	var pending List<Text>        # A module variable here belongs to this thread, and to no other.
	var cache MeshCache

	func run() List<Mesh>         # The entry, found by name as `vert` and `frag` are.
	{
		var meshes List<Mesh>
		for path in pending { meshes.add(cache.load(path)) }
		return meshes
	}
}
```

- **The module's variables are the thread's state**, so "global state" and "root owners" have a home that is isolated by where they are declared. Code outside the module cannot name them, which is the hard boundary; functions of the module called from another thread are an error by the same call-tree facts as in 5c.
- **It reuses what exists**: a module kind with entry functions found by name, checked as a whole, as a shader module is. A user can write a trait of `Thread` (a worker with a queue, a job pool) the way `GPU.CustomLitShader` extends `GPU.Shader`.
- **What differs from the category form**: a module is one thing, so `module Loader Thread` is one thread, not a type that can be made several times. Several workers of one kind need a generic module (`module Worker<T> Thread`, step G) or a count on the trait. The category form makes several by constructing several.
- **How it is started and handed its input** is open: `Loader.start(paths)` with the arguments moved into the module's variables, and `Loader.join()` for the result, is the direct translation.

Both forms give the same guarantees. The choice is between "a thread is a value you make" and "a thread is a place in the program". Question 1 asks which.

### 5c. What may cross, and globals

- **`Sendable`** is a constraint the compiler answers, as it does `Zeroable`: a value type of numbers, or an owner whose whole graph holds no `ref`, no weak reference to outside the graph, and no pointer. The arguments of a thread's `init`, the result of `run` and the `T` of a `Channel<T>` must be `Sendable`.
	- A weak reference never crosses: its check would race with a free on the other thread.
	- A `Text` crosses as a literal, or as a buffer that is unshared at the boundary, because its count is not atomic.
	- An `entity` never crosses: its storage belongs to one thread (see 5d for how workers still read it).
- **A plain global belongs to the main thread.** Code that `run` can reach and that reads or writes a plain global is an error, which names the global and the path of calls. The call-tree facts are the ones step A and step 3 already keep for each function ("may free X"); this adds "touches global G".
	- A module constant (`def`) is not a global and is read from anywhere.
- **A shared global is marked, and touched only inside `lock`:**

```ez
var scores List<Int> @shared

func add(score Int)
{
	lock scores { scores.add(score) }
}
```

- `lock name { }` takes the lock of that one global. Two names take both in a fixed order, so two blocks cannot wait on each other. This answers question 5.3 with "one lock for each shared global, named at the block", which keeps the cost visible where it is paid.
- A shared global's type must be `Sendable`, since any thread may come to hold what is in it.

### 5d. Parallel `all`

```ez
all place Place3D, const orbit Orbit @parallel
{
	place.position = orbit.at(time)
}
```

- The rows are split among a pool of workers, which borrow the storage for the length of the loop. The loop ends when every worker has.
- **What the body may do**, all checked from facts the compiler has:
	- Write only the aspects it names without `const`. Read only those it names.
	- Not call anything that touches a plain global, starts an `all` loop over an aspect it writes, or makes an entity.
	- A `free` of an entity is deferred, as in cases 1 and 3 of step 3: each worker keeps a list, and the lists are merged after the loop.
	- A parent binding (`up parent Place3D?`) may be read only. Whether a body that writes `place` may read its parent's `place` is question 4.
- The pool is the runtime's, made at the first parallel loop, with one worker for each core but the main one.
- `@parallel` on the loop is a placeholder spelling. See question 5.

## Order of work

| Part | Gives | Needs from Philip |
|---|---|---|
| 5a | Runtime state for each thread; a measured cost on each compiler | Nothing |
| 5b | `thread`, `join`, `Channel<T>`, with a C thread layer for Windows and pthreads | Questions 1 and 2 |
| 5c | `Sendable`, the global rule, `@shared` and `lock` | Question 3 |
| 5d | Parallel `all` on the pool | Questions 4 and 5 |

Tests are run under a thread checker (`-fsanitize=thread` with Clang on Linux) from 5b on, since a suite that passes proves little about races.

## Gotchas

- SDL and the GPU API have main-thread rules that Rain must keep whatever Ez allows: the window, events and most GPU calls stay on the main thread. A loader thread hands bytes back; the main thread uploads them.
- Linux is needed to test pthreads and the checker. Philip's Linux laptop covers that until AgentSSH is free.
- `Ez.Library.C` gains its first system-specific file pair (Windows threads and pthreads). Step P's "claimed files" would be the clean way to select it, and is not built; a `#if` in one C file does until then.

## Questions

1. **Which form is a thread**: the category (`thread Name { fields, init, run }`, a value that can be made several times) or a module with the `Thread` trait (`module Name Thread { variables, run }`, one isolated place)? In both, the thread's own state replaces a separate thread-local variable.
2. **Should constructing start the thread**, or should it be `var loader = Loader(paths)` then `loader.start()`? Starting at construction has no "made but not started" state to check for. A separate start lets a program make its threads first and start them together.
3. **Shared globals: `@shared` with `lock name { }`, as above?** The other choice is no shared globals at all at first, and channels only. That is less to build and may be all Rain needs.
4. **In a parallel loop, may a body read its parent's aspect when the loop writes that aspect** (`place` and `up parent Place3D?` in Fleet)? Allowing it means the loop runs level by level down the tree. Refusing it means transform updates stay on one thread, which is the loop Rain would most like to split.
5. **How is a parallel loop marked?** `@parallel` after the bindings, a word before them (`parallel all place Place3D`), or nothing, with the compiler splitting every loop whose body passes the checks?
6. **Which parts do you want first?** 5a and 5b are useful alone (loading assets off the main thread). 5d is the payoff for Rain and the largest.

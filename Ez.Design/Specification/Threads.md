# Threads

A program starts threads through the library module `Ez.Threads`. This file holds what is built. The whole design, and the order of the parts still to come, is in `PLAN_5.md`.

**Not built yet, so not checked by the compiler today:** that a task holds only what may cross to another thread (`Sendable`), that code a thread can reach touches no plain global, and shared variables (`@shared`, `lock`). Until those are built, a task must work on its own fields only.

## State for each thread

- A program that has `Ez.Threads` in it keeps the runtime's state for each thread: the fixed allocator's pages, each heap type's lists of freed and of lost instances, the open `free` scopes, and the raised errors. A program without the module keeps one of each, as before, and pays nothing.
- An `object` made on one thread may be freed on another. Its storage joins the freed list of the thread that frees it.
- The flexible allocator (`RAM.allocFlex`) is C's `malloc`, which is safe from any thread. A block may be freed by another thread than the one that allocated it.
- The storage of `entity` and `aspect` types belongs to the main thread. A task does not create, free or loop over entities.
- When a thread ends, the pages of its fixed allocator stay mapped, since instances in them may live on. What it had freed is not handed to another thread yet (`PLAN_5.md`, 5a).

## `Task`

```ez
trait Task { func me.run() }
```

- A task is a value that a thread runs: its fields are the thread's inputs, its working state and its results.
- `run` cannot `fail` or `fault` out, as no trait function can.

## `Thread<T Task>`

- `Thread<T>(task)` takes the task (`in`) and starts a thread that calls its `run`. It is a `fatal` error when the system gives no thread.
- `await()` returns once the thread has ended, and lends the task (`ref T`). It may be called any number of times.
- The task is a hidden field: nothing outside `Ez.Threads` reaches it while the thread runs, and `await()` is the only way to it.
- A `Thread` that is freed waits for its thread to end first. A thread is never left running behind its owner.
- `Threads.cores()` is the number of threads the machine runs at once.

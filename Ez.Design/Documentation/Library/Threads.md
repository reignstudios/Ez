---
title: Threads
description: Running a task on another thread and waiting for its result.
nav_order: 7120
---

# Threads

`Ez.Threads` starts threads. A thread runs a `Task`: an object that carries its inputs in and its results out.

## Intent

A thread is for work that should not hold up the rest of the program: loading a file, building a mesh, a long calculation. In Ez the work is an object. Its fields are what the thread needs and what it produces, so nothing has to be shared to get a result back: the task moves into the thread, and `await()` lends it again once the thread has ended.

## Example

```ez
using Ez.Threads

object Summer
{
	var me.count Int        # Input: moves in with the object.
	var me.sum Int          # Result: read after the thread has ended.
	init(count Int) { me.count = count  me.sum = 0 }

	impl as Task
	{
		func me.run()
		{
			for i = Int.countTo(me.count) { me.sum += i }
		}
	}
}

init main()
{
	var small = Thread<Summer>(Summer(1000))       # Starts at once.
	var large = Thread<Summer>(Summer(10000))

	IO.print(small.await().sum)                    # 499500
	IO.print(large.await().sum)                    # 49995000
}
```

## Members

| Member | Does |
|---|---|
| `trait Task` | `func me.run()`: what the thread does |
| `Thread<T>(task)` | Takes the task and starts a thread that runs it |
| `await()` | Waits until the thread has ended, then lends the task |
| `Threads.cores()` | The number of threads the machine runs at once |

## Limits at a glance

- A task works on its own fields. The compiler does not yet stop a task from touching a global or from holding a reference to something outside itself; both are errors in waiting until those checks are built.
- The task cannot be reached while its thread runs. `await()` is the only way to it.
- A `Thread` that goes out of scope waits for its thread to end.
- A task does not create, free or loop over entities.
- `run` cannot `fail` or `fault` out.

## Specification

- [Threads](../../Specification/Threads.md)

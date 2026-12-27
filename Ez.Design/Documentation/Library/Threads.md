---
title: Threads
description: Running a task on another thread and waiting for its result.
nav_order: 7120
---

# Threads

`Ez.Threads` starts threads. A thread runs a `Task`: an object that carries its inputs in and its results out. `Thread` runs one task on a thread of its own, and `Tasks` hands many to the program's worker threads.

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

	var tasks = Tasks<Summer>()                    # Many tasks, run by the worker threads.
	for i = Int.countTo(100) { tasks.add(Summer(i)) }

	var total = 0
	for task = tasks.each() { total += task.sum }  # Waits for all of them first.
	IO.print(total)                                # 161700
}
```

## Members

| Member | Does |
|---|---|
| `trait Task` | `func me.run()`: what the thread does |
| `Thread<T>(task)` | Takes the task and starts a thread that runs it |
| `await()` | Waits until the thread has ended, then lends the task |
| `Tasks<T>()` | An empty set of tasks |
| `add(task)` | Takes the task and queues it for the workers |
| `await()` | Waits until every task has run, and runs tasks itself while it waits |
| `each()` | Waits, then lends each task in the order they were added |
| `count()` | Waits, then gives the number of tasks |
| `clear()` | Waits, then frees every task |
| `Threads.cores()` | The number of threads the machine runs at once |
| `Threads.workers()` | The number of worker threads: one for each core but the main one |

## Limits at a glance

- A task is an `object`.
- Every `Tasks` of a program shares one set of workers. Use `Thread` for work that should have a thread to itself, such as one that waits on a file or the network.
- A task works on its own fields. What it shares with other threads is a [`@shared` variable](SharedData.md); any other global it could reach is a compile error.
- A task holds only what may move to its thread: values and owners. A `ref`, a weak reference, a raw pointer or an entity in a task is a compile error.
- A `Text` in a task that someone else also holds is copied once when the task is handed over, so that no two threads count on one buffer. A `Text` held by the task alone is not copied.
- The task cannot be reached while its thread runs. `await()` is the only way to it.
- A `Thread` that goes out of scope waits for its thread to end.
- A task does not create, free or loop over entities.
- `run` cannot `fail` or `fault` out.

## Specification

- [Threads](../../Specification/Threads.md)

---
title: Shared data and lock
description: A variable shared between threads, and the statement that locks it.
nav_order: 7130
---

# Shared data and `lock`

`@shared` marks a module-level variable as shared between threads. `lock` is the only way to use it.

## Intent

Two threads that change the same value at the same moment corrupt it. In Ez a shared value says so where it is declared, and the compiler then refuses every use of it that is not inside a `lock`. There is no lock object to create, pass around or forget.

The rules around `lock` are strict on purpose. Nothing inside a `lock` may take another lock or wait for a thread, so two locks can never wait for each other: a deadlock between `lock` statements cannot be written. When a helper needs a lock and its caller holds one, the compiler asks for the lock to be taken once, in the caller, with the values passed down.

## Example

```ez
using Ez.Threads

struct Score
{
	var me.best Int
	var me.rounds Int
}

var count Int @shared = 0
var score Score @shared

object Counter
{
	var me.steps Int
	init(steps Int) { me.steps = steps }

	impl as Task
	{
		func me.run()
		{
			for i = Int.countTo(me.steps)
			{
				lock count { count += 1 }
			}
			lock n = count, score          # Two at once, and a short name for the first.
			{
				raise(score, n)
				score.rounds += 1
			}
		}
	}
}

# A helper works on what its caller locked.
func raise(ref score Score, value Int)
{
	if value > score.best { score.best = value }
}

init main()
{
	lock score { score.best = 0  score.rounds = 0 }

	var tasks = Tasks<Counter>()
	for i = Int.countTo(10) { tasks.add(Counter(1000)) }
	tasks.await()

	lock count, score { IO.print("`count` `score.rounds`") }      # 10000 10
}
```

## Limits at a glance

- `@shared` is for a module-level `var`, and the variable holds plain data for now: a number, a `Bool`, an `enum`, or a `struct` of those.
- The variable is used only inside a `lock` of it, on the main thread too.
- Inside a `lock`: no other `lock`, no call of a function that locks, and no waiting for a thread or for tasks.
- A borrow of a locked variable does not leave the block.
- An object freed inside a `lock` is destroyed when the block is left.

## Specification

- [`@shared`](../../Specification/Threads.md#shared), [`lock`](../../Specification/Threads.md#lock) and [what a thread can reach](../../Specification/Threads.md#what-a-thread-can-reach)

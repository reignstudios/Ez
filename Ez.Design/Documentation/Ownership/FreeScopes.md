---
title: Free scopes
description: The free block, which keeps every heap value lost inside it alive until the block ends and then releases them together.
nav_order: 3090
---

# Free scopes

Inside a `free { ... }` block, a heap value that would be destroyed is kept alive instead. When the block ends, everything lost inside it is destroyed together.

## Intent

Reach for a free scope around a unit of work that makes many short-lived values: the body of a loop, one frame of a game, one request. It bounds the memory spike to that unit, and the instances it releases are reused by the next pass instead of piling up.

It is also what makes borrowing relaxed inside the block. A value dropped in the scope, by this function or by anything it calls, is still there until the block ends, so a borrow of it cannot dangle within the scope.

## Example

```ez
object Item
{
	var me.id Int
	init(id Int) { me.id = id }
}

func work(item Item) { }

init main()
{
	for i = Int.countTo(1000) {
		free {
			var item = Item(i)
			work(item)
		}                       # `item` is released here, on every pass.
	}

	free {
		var outer = Item(1)
		free {
			var inner = Item(2)
		}                       # `inner` is destroyed here: the nearest scope wins.
		work(outer)
	}                           # `outer` is destroyed here.
}
```

## Limits at a glance

- It covers what Ez manages on the heap: `object`, `entity` and `memory` instances. Memory from C's `malloc` is not covered.
- A `piece` or `tuple` is stored inline, so its finalizer runs at the usual point. Only the heap values it owns wait.
- Every way out of the block drains it: the end, `return`, `break`, `fail` and `fault`.
- A borrow cannot leave the block. A `ref` to a heap value assigned inside must be declared inside, and `return` cannot give back a borrow from inside.
- Weak references to the lost values turn `nil` when the block ends, not when the value was dropped.
- A library that is always called below such a block says so once, with `Free = true` in `[Ez]` of its configuration file. Its code is then checked as if the block were open, and a call into it that frees must be inside one.

## Specification

- [Ownership operations: `free { ... }` scopes](../../Specification/Ownership.md#free----scopes)
- [Ownership operations: A module that is always inside a free scope](../../Specification/Ownership.md#a-module-that-is-always-inside-a-free-scope)
- [Ownership operations: Borrows inside a free scope](../../Specification/Ownership.md#borrows-inside-a-free-scope)
- [Heap management and allocation: Drop points and `free { ... }` scopes](../../Specification/Memory.md#drop-points-and-free----scopes)

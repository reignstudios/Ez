---
title: Parallel all loops
description: An all loop whose rows run on every core.
nav_order: 7140
---

# Parallel `all` loops

`by` at the end of an `all` loop's header hands the rows to every core of the machine.

## Intent

An `all` loop already says what a pass over the world reads and writes: the aspects in its header. That is what a compiler needs to know to run the rows side by side, so making a loop parallel is one word, and the compiler refuses the bodies that would not be safe: one that adds to a local outside the loop, reads an object another thread could change, or reads its parent's row while that row is being written.

There are no threads to start and nothing to join. The loop ends when every row has been visited.

## Example

```ez
using Ez.Threads

aspect Place
{
	var me.x Int
	var me.y Int
	init(x Int) { me.x = x  me.y = 0 }
}

aspect Speed
{
	var me.step Int
	init(step Int) { me.step = step }
}

entity Ship
{
	var me.place Place
	var me.speed Speed
	init(x Int, step Int) { me.place = Place(x)  me.speed = Speed(step) }
}

var moved Int @shared = 0

init main()
{
	for i = Int.countTo(10000) { ref ship = Ship(i, i % 7 + 1) }

	var push = 3
	all place Place, speed Speed by 64          # Pieces of 64 rows.
	{
		place.x += push * speed.step            # A plain local of the function is read.
	}

	all place Place by *                        # The size of a piece is picked for you.
	{
		place.y = place.x % 10
		if place.y == 0 { lock moved { moved += 1 } }
	}

	lock moved { IO.print("`moved`") }
}
```

## Limits at a glance

- The body writes to the aspects the loop names, and to nothing declared outside the loop.
- What it reads from outside the loop is plain data: a number, a `Bool`, an `enum`, a `struct` of those.
- It reads a global only when nothing the body can reach changes that global.
- No `return`, no `fail`, and no `break` out of the loop. `continue` skips a row.
- No entity is created or freed, and no other `all` loop runs, in the body or in what it calls.
- A loop that reads through `up` the aspect it writes cannot take `by`.
- A piece that is too small costs more than it gives: `by *` is the place to start.

## Specification

- [`all ... by`](../../Specification/Threads.md#all--by)

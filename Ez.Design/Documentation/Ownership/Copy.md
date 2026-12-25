---
title: Copy
description: Duplicating a value with copy, writing a copy for a type that manages memory, and @autoCopy.
nav_order: 3070
---

# Copy

`copy` makes a new, separately owned duplicate of a value, including what the value owns.

## Intent

A plain value such as a number or a `struct` is copied by assignment, because that costs nothing worth noticing. A value that owns something is different: duplicating it can allocate, so the duplicate is asked for by name. `var b = a` between two owners is an error that says so.

Two tools adjust this. A `piece` or `tuple` that manages memory by hand declares its own `copy` to say what a duplicate owns. And a type whose copy is constant-time can be marked `@autoCopy`, which lets the word be left out; `Text` is.

## Example

```ez
object Tag
{
	var me.code Int
	init(code Int) { me.code = code }
}

object Item
{
	var me.tag Tag
	init(code Int) { me.tag = Tag(code) }
}

piece Buffer
{
	var me.data Int[]
	var me.count Count

	init(count Count)
	{
		me.count = count
		me.data = C.Lib.malloc(count * C.sizeof(Int))
	}

	copy()      # Runs on the new value, after the fields were copied over.
	{
		var source = me.data
		me.data = C.Lib.malloc(me.count * C.sizeof(Int))
		for i = Count.countTo(me.count) { me.data[i] = source[i] }
	}

	fini() { C.Lib.free(me.data) }
}

init main()
{
	var a = Item(1)
	var b = copy a              # A deep copy: `b` has its own Tag.
	b.tag.code = 9              # `a.tag.code` is still 1.

	var buffer = Buffer(4)
	var twin = copy buffer      # Uses the `copy` above.

	var name = Text("Bob")
	var same = name             # `Text` is `@autoCopy`: no `copy` needed.
	IO.print("`a.tag.code` `b.tag.code` `twin.count` `same`")
}
```

## Limits at a glance

- `copy` duplicates an `object`, a `piece` or a `tuple` and everything it owns. Weak references and raw pointers are copied as they are.
- The result is a fresh owner and must go to an owner, not to a `ref`.
- A type with a `fini` beside a raw pointer field cannot be copied unless it declares `copy`. The library collections do not declare one yet.
- Only a `piece` or a `tuple` can declare `copy`, and only one that does can be `@autoCopy`.
- A `memory` and an `error` cannot be copied.

## Specification

- [Ownership operations: `copy`, `take` and `free`](../../Specification/Ownership.md#copy-take-and-free), under `copy`
- [Type categories: `Text`](../../Specification/Types.md#text), for how a text is shared

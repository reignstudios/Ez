---
title: Tuple
description: A stack-only bundle that carries owners, borrows and plain data together.
nav_order: 2060
---

# Tuple

A `tuple` is a value that lives only in a local. It may hold owners that move (`out` fields), borrows (`ref` fields) and plain data side by side.

## Intent

A tuple is for handing several things across a call as one unit, most often several results. Because it never leaves the stack it may carry a `ref` or an owner in transit, which no other category can hold in a field.

## Example

```ez
object Tag
{
	var me.code Int
	init(code Int) { me.code = code }
}

tuple Halves
{
	out me.left Tag?
	out me.right Tag?
	var me.count Int

	init(in left Tag?, in right Tag?)
	{
		me.left = take left
		me.right = take right
		me.count = 2
	}
}

func split(code Int) out Halves
{
	return Halves(Tag(code), Tag(code + 1))
}

init main()
{
	var halves = split(10)

	var left = take halves.left         # Each `out` field is taken by hand.
	var right = take halves.right

	if left and right { IO.print("`halves.count`: `left.code`, `right.code`") }
}
```

## Limits at a glance

- A tuple is a local, a parameter or a result. It cannot be a field or a global.
- A tuple cannot be a type argument of a generic type (`List<Halves>`).
- Every `out` field must be taken or freed before the tuple goes away. `var` fields are cleaned up for you.
- A plain tuple parameter borrows. Moving one takes `in`, `out` and `take`.
- Only a tuple can inherit from a tuple.
- A tuple with a `ref` field cannot be assigned inside a `free { ... }` scope unless it was declared there.

## Specification

- [Type categories: `tuple`](../../Specification/Types.md#tuple)
- [Ownership operations: `copy`, `take` and `free`](../../Specification/Ownership.md#copy-take-and-free), for taking and freeing tuple fields
- [Ownership operations: Borrows inside a free scope](../../Specification/Ownership.md#borrows-inside-a-free-scope)

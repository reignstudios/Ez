---
title: Ref
description: Borrowing with ref - a name that refers to a value without owning it, and how to write through it.
nav_order: 3020
---

# Ref

`ref` declares a name that borrows. It refers to a value that something else owns, never destroys it, and can be aimed at another value later.

## Intent

Most code only looks at a value or changes it in place, and neither needs ownership. A `ref` is a plain address with no run-time cost. Parameters of the types that pass by reference borrow without the keyword, so `ref` is mostly written for locals, and for parameters of value types that a function wants to change.

A `ref` holds an address in every type category. That gives `=` one meaning on it, re-aim, and gives writing through it a form of its own: `r[]`.

## Example

```ez
struct Point
{
	var me.x Int
	var me.y Int
	init(x Int, y Int) { me.x = x  me.y = y }
}

func reset(ref value Int) { value[] = 0 }

init main()
{
	var a = 1
	var b = 2

	ref number = a
	number = b              # Re-aims: `number` now refers to `b`. `a` is still 1.
	number[] = 10           # Writes the value: `b` is 10.
	number[] += 1           # `b` is 11.
	reset(a)                # `a` is 0.

	var point = Point(3, 4)
	ref p = point
	p.x = 20                # A field is written through the reference as it is.
	var sum = p.x + p.y     # So is a read.

	var names = List<Text>()
	names.add("Ann")
	ref first = names[0]    # Points into the list's items.
	names.add("Bob")        # May move the items...
	first = names[0]        # ...so aim it again before using it.
	IO.print("`first` `sum` `a` `b`")
}
```

## Limits at a glance

- A plain `ref` lives on the stack only: a local, a parameter or a result. A field can be a `ref` only when it is [weak](Weak.md), or in a `tuple`.
- The right side of `r = ...` must be a place: a variable, a field or an element. A computed value has no address.
- `r[]` exists for the inline types (numbers, `struct`, `enum`, `union`, `piece`, `tuple`). `r += 1` on such a `ref` is an error: write `r[] += 1`.
- A `ref` cannot be aimed at a local of a scope inside its own, and a borrow of a local cannot be returned.
- The check on list items sees only the function it is in. A `ref` from `first()`, `last()` or a loop variable, and growth inside a called function, are yours to watch.

## Specification

- [Bindings: `ref`](../../Specification/Bindings.md#ref)
- [Bindings: Assignment](../../Specification/Bindings.md#assignment)
- [Bindings: Function parameters and return bindings](../../Specification/Bindings.md#function-parameters-and-return-bindings)
- [Ownership operations: Borrows inside a free scope](../../Specification/Ownership.md#borrows-inside-a-free-scope)

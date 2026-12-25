---
title: Struct
description: Small plain data that is copied when it is assigned or passed.
nav_order: 2020
---

# Struct

A `struct` is plain data. Assigning it or passing it to a function copies it, and nothing ever has to destroy it.

## Intent

A struct is for small values such as a vector, a color or a pair of numbers: data on the order of a cache line or less. It owns nothing, and that is what makes a copy free of consequences. There is no second owner to worry about and no cleanup to run, so a struct can be copied anywhere without a word.

## Example

```ez
struct Counter
{
	var me.x Int

	init(x Int) { me.x = x }

	func me.bump() { me.x = me.x + 1 }
	func me.get() Int { return me.x }
}

func bumped(counter Counter) Counter
{
	counter.bump()          # Changes the function's own copy.
	return counter
}

init main()
{
	var a = Counter(1)
	a.bump()                # `me` is a reference in a method: a.x is now 2.

	var b = a               # An independent copy.
	b.bump()                # a.x is still 2.

	var c = bumped(a)       # a.x is still 2, c.x is 3.
	IO.print("`a.get()` `b.get()` `c.get()`")
}
```

## Limits at a glance

- A field is an `enum`, a `union` or another `struct`. A struct cannot hold an `object`, a `piece` or anything else that is owned, so it cannot hold a `Text`.
- A struct has no `fini`.
- A parameter of a struct type is a copy. Write `ref` to change the caller's value.
- An `init` of a struct must not `fail` or `fault`. See [Totality](../Errors/Totality.md).
- A struct cannot contain itself.
- Fields are `@public` unless marked otherwise. See [Access](../Modules/Access.md).

## Specification

- [Type categories: `struct`](../../Specification/Types.md#struct)
- [Functions: Receivers (`me`)](../../Specification/Functions.md#receivers-me)
- [Type categories: Type recursion](../../Specification/Types.md#type-recursion)

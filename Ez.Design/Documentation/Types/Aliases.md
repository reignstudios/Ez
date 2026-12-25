---
title: Aliases
description: Giving a type a second name, with or without filling in its generic arguments.
nav_order: 2170
---

# Aliases

`struct Name = Other` declares an alias: a second name for an existing type.

## Intent

An alias gives a type the name that fits where it is used. `Score` says more than `Int`, and `IntPair` is shorter than `Pair<Int, Int>`. An alias can also fill in some generic arguments and leave the rest open. The library's number names are aliases: `Int` is one for a C type.

## Example

```ez
struct Pair<First, Second>
{
	var me.first First
	var me.second Second

	init(first First, second Second)
	{
		me.first = first
		me.second = second
	}
}

struct Score = Int                      # A plain alias.
struct IntPair = Pair<Int, Int>         # All arguments filled in.
struct WithInt<T> = Pair<T, Int>        # One argument left open.
struct Chained = WithInt<Int>           # An alias of an alias.

init main()
{
	var best Score = 42
	var a = IntPair(3, 4)
	var b = WithInt<Num>(5.5, 6)
	var c = Chained(7, 8)

	IO.print("`best` `a.second` `b.first` `c.second`")
}
```

## Limits at a glance

- An alias is the same type as its target, with the same layout. It is not a new, distinct type: a `Score` is accepted wherever an `Int` is.
- An alias names a type. It adds no fields and no functions. Use [`impl`](Extensions.md) to add to a type.
- A function can have an alias as well. See [Functions](../Basics/Functions.md).

## Specification

- [Type categories: Type aliases and generic parameters](../../Specification/Types.md#type-aliases-and-generic-parameters)
- [Type categories: Common rules](../../Specification/Types.md#common-rules)
- [Numeric types: Fixed aliases](../../Specification/Numerics.md#fixed-aliases)

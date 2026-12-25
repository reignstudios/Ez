---
title: Generics
description: Types with type parameters and compile-time value parameters.
nav_order: 2160
---

# Generics

A type can take parameters between `<` and `>`. A parameter is either a type, or a compile-time value marked `def`.

## Intent

A generic type is written once and compiled for each set of arguments it is used with, so `List<Int>` and `List<Enemy>` are both as direct as hand-written code. A value parameter does the same for a number that is part of the type, such as the capacity in `Cache<Item, 8>`: it takes no storage and is known when the program is compiled.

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

struct Padded<def width Count>              # A value parameter.
{
	var me.value Int

	func me.columns() Count { return width }
}

object Engine
{
	var me.power Int
	init(power Int) { me.power = power }
}

object Slot<Item>
{
	var me.item Item

	init(in item Item) { me.item = take item }  # Moves an owner in; passes a plain value.
}

init main()
{
	var pair = Pair<Int, Num>(1, 2.5)
	var padded Padded<8>
	padded.value = 3

	var engine = Slot<Engine>(Engine(90))   # `Item` is an owner: the engine moves in.
	var number = Slot<Int>(5)               # `Item` is a value: it is copied in.

	IO.print("`pair.first` `pair.second` `padded.columns()` `engine.item.power` `number.item`")
}
```

## Limits at a glance

- A value argument is a literal, such as `8`, `-2.5` or `"ABC"`. It is read-only inside the type.
- `in` and `out` on a parameter of generic type mean "move" for an owning type argument and "pass by value" for any other. Inside the generic body the value is always treated as an owner: take it or free it.
- A `tuple` cannot be a type argument.
- An assignment that depends on a type parameter is checked when the type is used with real arguments, not where it is written.
- A type parameter can be constrained to a [trait](Trait.md), `<Item Shape>`, and then a value of it has the trait's functions. Without a constraint it has no members. A trait can also be the type argument itself: a `List<Shape>` holds owners of any shapes.
- Two constraints are answered by the compiler: `<T Numeric>` takes a number type, and `<Item Zeroable>` takes a type that is valid as zeroed storage.
- A function can take type and `def` parameters too. See [Functions](../Basics/Functions.md).

## Specification

- [Type categories: Type aliases and generic parameters](../../Specification/Types.md#type-aliases-and-generic-parameters)
- [Bindings: Function parameters and return bindings](../../Specification/Bindings.md#function-parameters-and-return-bindings), for generic `in` and `out`
- [Type marks and casts: Weak](../../Specification/TypeMarks.md#weak-t), for a weak type argument such as `List<Node!>`

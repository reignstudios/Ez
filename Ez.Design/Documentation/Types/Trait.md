---
title: Trait
description: A set of functions that several types provide, and impl Type as Trait to implement it.
nav_order: 2110
---

# Trait

A `trait` names a set of functions. A type implements it with `impl Type as Trait { ... }`.

## Intent

A trait says what a type can do without saying what the type is. A `Square` and a `Disc` have nothing in common but that both have an area and can be scaled, and `Shape` gives that a name. The type keeps its own functions: where it already has what the trait asks for, the `impl` is empty, and where it does not, the `impl` writes the rest.

## Example

```ez
trait Shape
{
	func me.area() Num
	func me.scale(by Num)
}

struct Square
{
	var me.side Num
	init(side Num) { me.side = side }
	func me.area() Num { return me.side * me.side }
	func me.scale(by Num) { me.side = me.side * by }
}

object Disc
{
	var me.radius Num
	init(radius Num) { me.radius = radius }
	func me.area() Num { return 3.14159 * me.radius * me.radius }
}

# `Square` has both functions already.
impl Square as Shape { }

# `Disc` has `area`. The `impl` writes `scale`.
impl Disc as Shape
{
	func me.scale(by Num) { me.radius = me.radius * by }
}

# A type parameter constrained to the trait: `me.item` has the functions of `Shape`.
object Frame<Item Shape>
{
	var me.item Item
	init(in item Item) { me.item = take item }

	func me.doubled() Num
	{
		me.item.scale(2)
		return me.item.area()
	}
}

init()
{
	var square = Frame<Square>(Square(2))
	var disc = Frame<Disc>(Disc(1))
	IO.print("square `square.doubled()`, disc `disc.doubled()`")
}
```

## At a glance

- A trait holds function declarations only, without a body.
- `impl Type as Trait` is written in the module of the type or of the trait, once for each pair.
- Every function of the trait must be there, with the same parameters and result.
- A trait may be limited to one category: `trait Killable Entity`.
- A derived type implements what its base implements.
- `<Item Shape>` constrains a type parameter. Each use (`Frame<Square>`) calls its type's own functions directly. A function takes one the same way: `func show(T Shape, item T)`.
- A function that implements a trait function cannot `fail` or `fault` yet.

## Status

Declaring a trait, implementing it and using it as a constraint work. A **binding** of trait type, which refers to any implementing instance and decides at run time which function to call, is planned and is an error until then. There is no downcast.

## Specification

- [Type categories: `trait`](../../Specification/Types.md#trait)
- [Type categories: Type extensions](../../Specification/Types.md#type-extensions)
- [Type categories: Type aliases and generic parameters](../../Specification/Types.md#type-aliases-and-generic-parameters), for constraints

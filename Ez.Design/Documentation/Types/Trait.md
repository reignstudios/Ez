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

init()
{
	var square = Square(2)
	var disc = Disc(1)
	square.scale(2)
	disc.scale(2)
	IO.print("square `square.area()`, disc `disc.area()`")
}
```

## At a glance

- A trait holds function declarations only, without a body.
- `impl Type as Trait` is written in the module of the type or of the trait, once for each pair.
- Every function of the trait must be there, with the same parameters and result.
- A trait may be limited to one category: `trait Killable Entity`.
- A derived type implements what its base implements.

## Status

Declaring and implementing a trait work. **Using** one is planned and not available yet: as a constraint on a type parameter of [generic](Generics.md) code, and as the type of a binding that refers to any implementing instance. Until then a binding of trait type is an error, and there is no downcast.

## Specification

- [Type categories: `trait`](../../Specification/Types.md#trait)
- [Type categories: Type extensions](../../Specification/Types.md#type-extensions)

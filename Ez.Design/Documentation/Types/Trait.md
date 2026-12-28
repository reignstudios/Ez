---
title: Trait
description: A set of functions that several types provide, impl Type as Trait to implement it, and bindings that refer to any implementing instance.
nav_order: 2110
---

# Trait

A `trait` names a set of functions. A type implements it with `impl Type as Trait { ... }`.

## Intent

A trait says what a type can do without saying what the type is. A `Square` and a `Disc` have nothing in common but that both have an area and can be scaled, and `Shape` gives that a name. The type keeps its own functions: where it already has what the trait asks for, the `impl` is empty, and where it does not, the `impl` writes the rest.

A trait is used in two ways. As the type of a binding, `shape Shape`, one piece of code works with instances of different types and each call finds the right function as the program runs. As the constraint of a type parameter, `<Item Shape>`, the code is written once and compiled for each type, with direct calls.

## Example

```ez
trait Shape
{
	func me.area() Num
	func me.scale(by Num)
}

object Square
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

# A borrow of any shape.
func doubled(shape Shape) Num
{
	shape.scale(2)
	return shape.area()
}

init main()
{
	var square = Square(2)
	IO.print("square `doubled(square)`")

	# Owners of any shapes. Each is destroyed as its own type.
	var shapes = List<Shape>()
	shapes.add(Square(1))
	shapes.add(Disc(1))

	var total Num = 0
	for shape = shapes.each() { total = total + shape.area() }
	IO.print("total `total`")
}
```

## At a glance

- A function with a body in braces is a default: a type that does not write the function gets a copy as its own, with `me` as that type.
- A trait may declare fields, `var me.count Int`. A type that takes the trait inside its own declaration gets them as its own.
- A trait may declare [nodes](Nodes.md), `var me.bar { ... }`. Each type that takes it gets the node, and inside the node `me` is that type.
- `impl Type as Trait` is written in the module of the type or of the trait, once for each pair. Inside the type itself it is `impl as Trait { }`.
- Every function of the trait must be there, with the same parameters and result.
- A derived type implements what its base implements.
- A binding of trait type refers to an `object` or an `entity`. `ref` borrows; `var`, `in` and `out` own; `ref x Shape!` is weak.
- Through the binding only the functions of the trait are reached. Nothing converts back to the type, and a binding is not copied.
- A `struct` or another value type uses a trait as a constraint: `<Item Shape>` on a type, `func show(T Shape, item T)` or `func show(item <T Shape>)` on a function. See [Generics](Generics.md).
- A trait may be limited to one category: `trait Killable Entity`. A binding of such a trait may be freed.
- `Me` in a trait names the implementing type. The library's `Equal` is `func me == (other Me) Bool`, and a trait that names `Me` is a constraint only.
- `Entity` and `Object` are traits themselves: every entity implements `Entity` and every object implements `Object`. `ref target Entity!` refers to any entity.
- A function that implements a trait function cannot `fail` or `fault` yet.

## Status

Not there yet: a generic type behind a binding of a trait, and effects (`fail`, `fault`) on trait functions.

## Specification

- [Type categories: `trait`](../../Specification/Types.md#trait)
- [Type categories: Type extensions](../../Specification/Types.md#type-extensions)
- [Type categories: Type aliases and generic parameters](../../Specification/Types.md#type-aliases-and-generic-parameters), for constraints

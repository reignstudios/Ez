---
title: Construction
description: Constructors written with init, their overloads, named initializers, and the call to a base type.
nav_order: 2130
---

# Construction

`init` declares a constructor. `Type(args)` gets storage for an instance, runs the matching `init` on it, and gives the result.

## Intent

An `init` is where a type sets its fields, so that an instance is complete before anyone sees it. Three additions keep construction readable:

- **Overloads** take different arguments.
- **Named initializers** say what they build: `Point.origin()` reads better than `Point(0, 0)`.
- **A base call**, `me.base(args)`, lets a derived type hand part of the work to its base.
- **A call to another `init` of the same type**, `me(args)`, lets one constructor build on another.

## Example

```ez
object Animal
{
	var me.name Text
	var me.legs Int

	init(name Text, legs Int)                   # Two overloads.
	{
		me.name = name
		me.legs = legs
	}

	init(name Text) { me(name, 4) }             # Runs the other `init` on this instance.

	init bird(name Text) = Animal(name, 2)      # A named initializer that forwards.
}

object Dog Animal
{
	var me.trick Text

	init(name Text, trick Text)
	{
		me.base(name)                           # Runs the base `init`.
		me.trick = trick
	}
}

struct Point
{
	var me.x Int
	var me.y Int

	init(x Int, y Int) { me.x = x  me.y = y }
	init origin = Point(0, 0)                   # No parameters: read as `Point.origin`.
	init onAxis(x Int) { me.x = x  me.y = 0 }   # A named initializer with a body.
}

init main()
{
	var cat = Animal("Tom")
	var hen = Animal.bird("Hen")
	var rex = Dog("Rex", "sit")

	var start = Point.origin
	var along = Point.onAxis(5)

	IO.print("`cat.legs` `hen.legs` `rex.legs` `rex.trick` `start.x` `along.x`")
}
```

## Limits at a glance

- Every field is set up when an `init` ends: assigned on every path, or left to its default on every path. See [Default construction](Defaults.md).
- `me.base(args)` runs once on every path, or on none when the base type has an `init()`.
- `me(args)` comes before anything else touches `me`.
- No member can be named `base`, and `me.base` has no use other than the call `me.base(args)`.
- An `init` cannot call itself with `me(args)`, and a `memory` type cannot use `me(args)` yet.
- Two overloads cannot differ only in which numeric type a value parameter has.
- `Type.name` without parentheses builds a new value on every use.
- An `init` may `fail`, except in a `struct` or `union`. See [Fallible init](../Errors/FallibleInit.md).
- A new value of an owning type must go straight into an owner. See [Fresh owners](../Ownership/FreshOwners.md).

## Specification

- [Construction and finalization: Constructors and base initialization](../../Specification/Construction.md#constructors-and-base-initialization)
- [Construction and finalization: Full setup](../../Specification/Construction.md#full-setup)
- [Construction and finalization: Named initializers](../../Specification/Construction.md#named-initializers)
- [Functions: Overloads](../../Specification/Functions.md#overloads)

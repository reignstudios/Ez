---
title: Extensions
description: Adding functions, constants and conversions to an existing type with impl.
nav_order: 2180
---

# Extensions

`impl Type { ... }` adds declarations to a type that already exists, including a type from another module.

## Intent

An extension lets a module give a type the functions it needs without editing the type, and without making everyone else see them. An extension written in the type's own module is simply part of the type. One written in another module is seen only where that module is in view, so two packages can extend the same type without getting in each other's way.

## Example

```ez
module Geo
{
	struct Circle
	{
		var me.radius Num
	}
}

module Shapes
{
	impl Geo.Circle
	{
		def sides = 0

		func me.area() Num { return 3.14159 * me.radius * me.radius }
	}

	# Inside `Shapes` the extension is in view.
	func describe(circle Geo.Circle)
	{
		IO.print("area `circle.area()`, sides `Geo.Circle.sides`")
	}
}

init main()
{
	var circle Geo.Circle
	circle.radius = 2

	Shapes.describe(circle)
	# circle.area()    Error here: `Shapes` is not in view. `using` the module makes it so.
}
```

## Limits at a glance

- An extension in another module adds functions, constants and globals. It cannot add fields, a `fini`, or an `init` other than a [conversion](Conversions.md).
- It is found inside its module, where a scope is `using` that module, or through a path that names the module.
- Merely naming the module somewhere else does not bring its extensions into view.
- It has the field access of the module it is written in, not of the type. See [Access](../Modules/Access.md).
- A generic type is extended in its own module, with its type parameters written: `impl List<Item> { }`. A trait after a parameter, `impl List<Item Equal> { }`, makes the functions exist only where the item fits.

## Specification

- [Type categories: Type extensions](../../Specification/Types.md#type-extensions)
- [Modules and naming: Field and variable access](../../Specification/Modules.md#field-and-variable-access)
- [Modules and naming: `using`](../../Specification/Modules.md#using)

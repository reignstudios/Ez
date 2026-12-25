---
title: Members
description: Fields, member functions, type-level functions and constants declared inside a type.
nav_order: 2120
---

# Members

A type declares what it holds and what it can do between its braces. Inside it, `me` is the instance.

| Written | Is |
|---|---|
| `var me.name Type` | a field of each instance |
| `func me.name()` | a member function, called on an instance |
| `func name()` | a function of the type itself, called as `Type.name()` |
| `def name = value` | a constant of the type, read as `Type.name` |
| `iter me.name() Type` | a member [iterator](../Basics/Iterators.md) |

## Intent

Everything about a type is written in one block, and the `me.` in front of a name says at a glance whether it belongs to an instance or to the type.

`me` is always a reference to the instance, also in a `struct`, so a member function that assigns a field changes the value it was called on. The compiler works out from the body which functions do this, so nothing has to be marked.

## Example

```ez
struct Temperature
{
	def freezing = 0

	var me.degrees Int

	init(degrees Int) { me.degrees = degrees }

	func me.isFrozen() Bool { return me.degrees <= Temperature.freezing }

	func me.warm(by Int) { me.degrees += by }       # Assigns a field: a mutating function.

	func warmer(a Temperature, b Temperature) Temperature
	{
		if a.degrees > b.degrees { return a }
		return b
	}
}

init main()
{
	var morning = Temperature(-2)
	var noon = Temperature(9)

	morning.warm(3)                                 # Changes `morning` itself.
	if !morning.isFrozen() { IO.print("thawed") }

	var best = Temperature.warmer(morning, noon)
	IO.print("`best.degrees` degrees, freezing at `Temperature.freezing`")
}
```

## Limits at a glance

- A function that assigns `me`, or calls a function on `me` that does, needs a receiver that can be written.
- Calling such a function on a `const` value or on a temporary is an error.
- Which members a category may declare differs. An `enum` has values only.
- A field can be read from anywhere and written only by the type's module family, unless an attribute says otherwise. See [Access](../Modules/Access.md).
- There is no way yet to declare that a function leaves `me` unchanged. It is inferred.

## Specification

- [Functions: Declarations](../../Specification/Functions.md#declarations)
- [Functions: Receivers (`me`)](../../Specification/Functions.md#receivers-me)
- [Type categories: Common rules](../../Specification/Types.md#common-rules), and "Allowed members" under each category
- [Bindings: `def`](../../Specification/Bindings.md#def)

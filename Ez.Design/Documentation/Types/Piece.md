---
title: Piece
description: An inline value that owns its fields, is borrowed by default, and is destroyed with its owner.
nav_order: 2050
---

# Piece

A `piece` is stored inline, like a struct, and may own things, like an object. It is passed by reference and is destroyed with whatever holds it.

## Intent

A piece is an owned section of a larger structure. It lets a type be split into parts that each manage their own fields, without paying for an allocation per part. The library's `Text` and its collections are pieces: a `List` field sits inside its owner and frees its items when the owner goes.

## Example

```ez
object Engine
{
	var me.power Int
	init(power Int) { me.power = power }
}

piece Drive
{
	var me.engine Engine
	var me.gear Int

	init(power Int)
	{
		me.engine = Engine(power)
		me.gear = 1
	}

	fini() { IO.print("drive released") }

	func me.shift() { me.gear += 1 }
}

object Car
{
	var me.drive Drive                  # Inline in the car, destroyed with it.
	init() { me.drive = Drive(90) }
}

func report(drive Drive)                # Borrows: nothing is copied.
{
	IO.print("gear `drive.gear`, power `drive.engine.power`")
}

func tuned(in drive Drive) out Drive    # `in` and `out` move a piece.
{
	drive.shift()
	return take drive
}

init main()
{
	var car = Car()
	car.drive.shift()
	report(car.drive)

	out spare = Drive(40)
	var kept = tuned(take spare)
	report(kept)
}
```

## Limits at a glance

- A plain parameter or result of a piece type is a borrow, never a copy. Moving takes `in`, `out` and `take`.
- A piece may be a local, a global or a field. Its own fields cannot be plain borrows (`ref`), `in` or `out`.
- A new piece must go straight into an owner. See [Fresh owners](../Ownership/FreshOwners.md).
- `in` and `out` cannot be combined with `?` on a piece.
- Its `fini` runs at the point it is dropped, even inside a `free { ... }` scope.
- A piece cannot contain itself.
- A piece can inherit only from another piece. See [Inheritance](Inheritance.md).

## Specification

- [Type categories: `piece`](../../Specification/Types.md#piece) and [Inheritance](../../Specification/Types.md#inheritance)
- [Bindings: Function parameters and return bindings](../../Specification/Bindings.md#function-parameters-and-return-bindings)
- [Ownership operations: `copy`, `take` and `free`](../../Specification/Ownership.md#copy-take-and-free), for copying a piece and a user-written `copy`
- [Type categories: `Text`](../../Specification/Types.md#text), the library's best-known piece

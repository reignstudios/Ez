---
title: References
description: Linking one entity to another with a weak reference, and grouping aspects in a piece.
nav_order: 6030
---

# References

An entity can be freed at any moment by any code that holds it, so a field that points at another entity is a weak reference: it knows when its target is gone.

## Intent

Game objects refer to each other all the time: a missile to its ship, a unit to its target. A weak reference makes "is it still there?" a question the language answers, so a freed target reads as `nil` and is never a dangling pointer.

## Example

```ez
aspect Place
{
	var me.x Num
	init(x Num) { me.x = x }
}

entity Ship
{
	var me.name Text
	var me.place Place
	init(name Text) { me.name = name  me.place = Place(0) }
}

entity Missile
{
	ref me.ship Ship!               # A weak link to another entity.
	var me.place Place

	init(ship Ship)
	{
		me.ship = ship
		me.place = Place(ship.place.x)
	}

	func me.report()
	{
		if me.ship { IO.print("Missile of `me.ship.name`") }
		else { IO.print("Missile without a ship") }
	}
}

init()
{
	ref ship = Ship("XWing")
	ref missile = Missile(ship)

	missile.report()                # Missile of XWing
	free ship
	missile.report()                # Missile without a ship

	free missile
}
```

## Limits at a glance

- A field that holds an entity is always `ref me.name Type!`. A `var` field of an entity type is an error.
- A weak reference is checked before use: `if me.ship { ... }`.
- On the stack an entity is held by a plain `ref`, which is not checked. Do not use it after the entity is freed.
- A `piece` used as a field of an entity may hold aspects, which groups them under one name. Such a piece stays tied to the entity and can only be borrowed on the stack.

## Specification

- [Type categories: `entity`](../../Specification/Types.md#entity) and [`piece`](../../Specification/Types.md#piece)
- [Type marks and casts: Weak](../../Specification/TypeMarks.md#weak-t)
- [Heap management and allocation: Heap roots and headers](../../Specification/Memory.md#heap-roots-and-headers), for the generation check

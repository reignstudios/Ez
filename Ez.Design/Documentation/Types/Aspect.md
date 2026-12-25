---
title: Aspect
description: A component of an entity, stored with the other aspects of its kind.
nav_order: 2100
---

# Aspect

An `aspect` is a component: a block of data, such as a position or a health value, that lives inside an [entity](Entity.md).

## Intent

An aspect is the unit that [`all` loops](../ECS/AllLoops.md) work on. Declaring data as an aspect says "many entities have one of these, and I want to visit them together". Each entity type keeps its aspects of one kind side by side, so such a loop walks through memory in order.

## Example

```ez
aspect Life
{
	var me.health Int
	var me.max Int

	init(health Int)                    # An aspect may have an `init`.
	{
		me.health = health
		me.max = health
	}
}

aspect Place
{
	var me.x Num
	var me.y Num
}

entity Ship
{
	var me.life Life
	var me.place Place

	init(health Int)
	{
		me.life = Life(health)          # Built in place, inside the entity's `init`.
		                                # `place` has no `init`, so `x` and `y` start at 0.
	}
}

func damage(life Life, amount Int) { life.health -= amount }    # Borrowed.

init main()
{
	ref ship = Ship(100)
	damage(ship.life, 30)

	all life Life { IO.print("`life.health` of `life.max`") }

	free ship
}
```

## Limits at a glance

- An aspect exists only as a field: of an entity, or of an [object](Object.md), a [piece](Piece.md) or a [node](Nodes.md). It is never a local or a global.
- It is passed and held by `ref` on the stack only. `in` and `out` do not apply.
- Its `init` runs only as `me.field = Aspect(args)` directly inside the `init` of the type that holds it. An aspect field that `init` leaves out takes its default. See [Default construction](Defaults.md).
- It is destroyed with its entity. Its `fini` runs after the entity's.
- Fields are `@public` unless marked otherwise.

## Specification

- [Type categories: `aspect`](../../Specification/Types.md#aspect)
- [Entity component system: ECS iteration](../../Specification/ECS.md#ecs-iteration)
- [Error handling: Fallible `init`](../../Specification/Errors.md#fallible-init), for an aspect `init` that fails

---
title: Overview
description: The entity component system built into Ez, with aspects, entities and all loops.
nav_order: 6000
---

# ECS

Ez has an entity component system (ECS) built into the language.

- An **aspect** is a component: a small block of data such as a position or a health value.
- An **entity** is a type made of aspects, plus any ordinary fields it needs.
- An **`all` loop** visits every aspect of a kind, across every entity type that has one.

## Intent

In data-oriented code the same kind of data is stored together and processed in tight loops. The ECS gives that layout to types that are still written and used like ordinary objects: the fields of an entity read as fields, and the compiler keeps the aspects of each entity type in packed arrays.

## Example

```ez
using Ez.Math

aspect Life
{
	var me.health Num
	init(health Num) { me.health = health }
}

aspect Place2D
{
	var me.position Vec2
	init(position Vec2) { me.position = position }
}

aspect Motion2D
{
	var me.velocity Vec2
	init(velocity Vec2) { me.velocity = velocity }
}

entity Spaceship
{
	var me.name Text

	var me.life Life
	var me.place Place2D
	var me.motion Motion2D

	init(name Text)
	{
		me.name = name
		me.life = Life(100)
		me.place = Place2D(Vec2(1, 2))
		me.motion = Motion2D(Vec2(3, 3))
	}
}

entity Turret
{
	var me.life Life
	var me.place Place2D

	init()
	{
		me.life = Life(1000)
		me.place = Place2D(Vec2(999, 666))
	}
}

init main()
{
	ref ship = Spaceship("XWing")       # The ECS owns it. A `ref` holds it.
	ref turret = Turret()

	all place Place2D, motion Motion2D {    # Only spaceships have both.
		place.position.x += motion.velocity.x
		place.position.y += motion.velocity.y
	}

	all life Life {                         # Spaceships and turrets alike.
		IO.print("Life: `life.health`")
	}

	free turret                             # An entity lives until it is freed.
	IO.print("`ship.name` is at `ship.place.position.x`")
}
```

## Limits at a glance

- An entity is never owned by a variable. It is created into the ECS, held by `ref`, and removed with `free`.
- An aspect exists only as a field: of an entity, or of an object or piece, which then has rows too. See [Prefabs](Prefabs.md).
- A field that refers to another entity is a weak reference and is checked before use.
- Entities still alive when the program ends are finalized then.

## Pages

| Page | What it covers |
|---|---|
| [All loops](AllLoops.md) | Visiting aspects or entities with `all` |
| [Storage](Storage.md) | How aspects are stored, and what `free` does to the order |
| [Modes](Modes.md) | Sorting hosts by a mode (`@mode`), so a loop visits only the modes it names |
| [Prefabs](Prefabs.md) | One instance made of nodes that each have aspects |
| [References](References.md) | Links between entities, and a `piece` that holds aspects |

The two type categories have their own pages: [Entity](../Types/Entity.md) and [Aspect](../Types/Aspect.md).

## Specification

- [Entity component system](../../Specification/ECS.md)
- [Type categories: `entity`](../../Specification/Types.md#entity) and [`aspect`](../../Specification/Types.md#aspect)

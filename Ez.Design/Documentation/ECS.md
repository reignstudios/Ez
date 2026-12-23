---
title: Entities and aspects
description: The entity component system built into Ez.
nav_order: 6
---

# Entities and aspects

Ez has an entity component system (ECS) built into the language. It lets you write data-oriented code, where the same kind of data is stored together and processed in tight loops, while still writing types that feel like ordinary objects.

- An **aspect** is a component: a small block of data such as a position or a health value.
- An **entity** is a type made of aspects, plus any ordinary fields it needs.
- An **`all` loop** visits every aspect of a kind, across every entity type that has one.

## Declaring aspects and entities

```ez
using Ez.Math

aspect Life { var me.health Num }
aspect Place2D { var me.position Vec2D }
aspect Motion2D { var me.velocity Vec2D }

entity Spaceship
{
	var me.name Text

	var me.life Life
	var me.place Place2D
	var me.motion Motion2D

	init(name Text)
	{
		me.name = name
		me.life.health = 100
		me.place.position = Vec2D(1, 2)
		me.motion.velocity = Vec2D(3, 3)
	}
}

entity Turret
{
	var me.life Life
	var me.place Place2D

	init()
	{
		me.life.health = 1000
		me.place.position = Vec2D(999, 666)
	}
}
```

Aspect fields are used like any other field, but behind the scenes each entity type keeps its aspects in packed arrays.

## Creating and removing entities

Entities are owned by the ECS, not by a variable, so you hold them with `ref`. They live until you free them.

```ez
ref ship = Spaceship("XWing")
ref turret = Turret()

free turret   # remove it
```

## Systems with `all`

An `all` loop runs its body for every matching set of aspects. Listing several aspects selects only the entities that have all of them.

```ez
# Every Life, on spaceships and turrets alike.
all l Life {
	IO.printf("Life: %.1f\n", l.health)
}

# Only entities with both a place and a motion: spaceships.
all p Place2D, m Motion2D {
	IO.printf("Position: %.1f, %.1f\n", p.position.x, p.position.y)
	IO.printf("Velocity: %.1f, %.1f\n", m.velocity.x, m.velocity.y)
}
```

You can also loop over one entity type directly:

```ez
all ship Spaceship {
	IO.printf("Spaceship %s\n", ship.name)
}
```

## Referring to other entities

Because an entity can be freed at any time, a field that points at another entity is a weak reference. Check it before use.

```ez
entity Missile
{
	ref me.ship Spaceship!
	var me.place Place2D

	init(ship Spaceship)
	{
		me.ship = ship
		me.place.position = Vec2D(4, 5)
	}

	func me.report()
	{
		if me.ship != nil {
			IO.printf("Missile of %s\n", me.ship.name)
		}
	}
}
```

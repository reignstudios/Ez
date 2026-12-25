---
title: All loops
description: Visiting every aspect of a kind, or every entity of a type, with an all loop.
nav_order: 6010
---

# All loops

An `all` loop runs its body once for every matching set of aspects, or once for every entity of one type.

## Intent

An `all` loop is how a system is written: "for everything that has a place and a motion, move it". The loop names the data it needs and not the entity types that have it, so a new entity type with the same aspects is picked up without a change to the loop.

## Example

```ez
aspect Health
{
	var me.points Int
	init(points Int) { me.points = points }
}

aspect Armor
{
	var me.rating Int
	init(rating Int) { me.rating = rating }
}

entity Soldier
{
	var me.health Health
	var me.armor Armor
	init() { me.health = Health(100)  me.armor = Armor(2) }
}

entity Crate
{
	var me.health Health
	init() { me.health = Health(10) }
}

init()
{
	ref soldier = Soldier()
	ref crate = Crate()

	all health Health {                     # Soldiers and crates.
		health.points -= 5
	}

	all health Health, armor Armor {        # Only entities with both: soldiers.
		health.points += armor.rating
	}

	var count = 0
	all each Soldier {                      # One entity type, as a whole.
		count += 1
		if each.health.points > 0 { break }
	}

	IO.print("`soldier.health.points` `crate.health.points` `count`")
	free soldier
	free crate
}
```

## Limits at a glance

- A loop takes either one entity parameter or one or more aspect parameters, not both.
- Each parameter is bound by `ref`, so the body changes the stored values.
- `break` leaves the loop, as in a `for`.
- An `all` loop inside the `init` of an entity could see the entity half-built. This is not supported.
- What a loop sees of an entity that is created or freed while the loop runs is not specified yet.

## Specification

- [Entity component system: ECS iteration](../../Specification/ECS.md#ecs-iteration)
- [Control flow: `for`](../../Specification/ControlFlow.md#for), for `break`
- [Error handling: Fallible `init`](../../Specification/Errors.md#fallible-init), for loops inside an entity `init`

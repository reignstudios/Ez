---
title: All loops
description: Visiting every aspect of a kind, or every entity of a type, with an all loop.
nav_order: 6010
---

# All loops

An `all` loop runs its body once for every matching set of aspects, or once for every entity of one type. It can also bind the entity that owns the aspects, whatever its type.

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

init main()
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

	var unarmored = 0
	all health Health, !Armor {             # Has `Health` and no `Armor`: crates.
		unarmored += 1
	}

	IO.print("`soldier.health.points` `crate.health.points` `count` `unarmored`")

	crate.health.points = 0
	all owner Entity, health Health {       # The entity that owns the aspect, of any type.
		if health.points <= 0 { free owner }
	}

	var left = 0
	all thing Entity { left += 1 }
	IO.print("`left` left")
	free soldier
}
```

## Limits at a glance

- A loop takes either one entity parameter or one or more aspect parameters, not both. With aspects it may also bind the owner, as `Entity` or as a trait of `Entity`, and leave out with `!Aspect`.
- `up parent Place` binds an aspect of the nearest node above the one the pass visits. See [Prefabs](Prefabs.md).
- The aspects of one pass come from one node. A type with several [nodes](Prefabs.md) is visited once for each node that matches.
- Each parameter is bound by `ref`, so the body changes the stored values.
- `break` leaves the loop, as in a `for`.
- The body may `free` the entity the loop binds. After that, nothing the loop binds is used on that path.
- A free of any other entity the loop may visit needs a `free { }` scope around the loop.
- An entity created during the loop is not visited by it, and an aspect variable is not used after the creation.
- A loop that matches nothing in the program is an error, unless the [configuration](../Tooling/Configuration.md) of its module allows it.
- An `all` loop inside the `init` of an entity could see the entity half-built. This is not supported.

## Specification

- [Entity component system: ECS iteration](../../Specification/ECS.md#ecs-iteration)
- [Control flow: `for`](../../Specification/ControlFlow.md#for), for `break`
- [Error handling: Fallible `init`](../../Specification/Errors.md#fallible-init), for loops inside an entity `init`

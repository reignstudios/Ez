---
title: Modes
description: Sorting the rows of a host type by a mode, so a loop visits only the hosts in the modes it names, with @mode.
nav_order: 6022
---

# Modes

An `enum` written with `@mode` sorts hosts. A field of it in an entity is the mode of the entity, and an `all` loop that names a mode visits only the entities in it.

## Intent

A game keeps entities that should not all be processed: ships that are still loading, enemies kept in a pool, a level that is cached. A flag tested in every loop still walks every row. A mode keeps the rows of each value together, so a loop over one mode touches only those rows, and a loop that names none works as it always did.

## Example

```ez
enum Stage @mode { running  loading  cached }

aspect Place
{
	var me.x Int
	init(x Int) { me.x = x }
}

entity Ship
{
	var me.stage Stage                  # The mode. A new ship starts in the first value, `running`.
	var me.place Place

	init(x Int) { me.place = Place(x) }
}

init main()
{
	ref first = Ship(1)
	ref second = Ship(2)
	ref third = Ship(3)

	second.stage = Stage.cached         # Outside a `free { }` the rows of the ship move here.

	all place Place, Stage.running { IO.print("running `place.x`") }
	all place Place, !Stage.cached { place.x += 10 }
	all ship Ship, Stage.cached|loading { IO.print("waiting `ship.place.x`") }

	free {
		all ship Ship, Stage.running {
			if ship.place.x > 12 { ship.stage = Stage.loading }
		}
		IO.print("`third.stage == Stage.loading`")     # True: the mode reads back at once.
	}                                   # The rows move here, when the scope ends.

	all place Place, Stage.loading { IO.print("loading `place.x`") }

	free first
	free second
	free third
}
```

## Limits at a glance

- `@mode` is for an `enum` with 2 to 64 values. Anywhere but in the root of a host it is an ordinary enum.
- A host is an `entity`, or an `object` with aspects, and has one mode field.
- A loop names values of one enum with `|`, or leaves values out with `!`. A host type without the mode is visited only by a loop that leaves values out.
- A change of mode inside an `all` loop that may visit the host needs a `free { }` around the loop.
- Inside a `free { }` the rows move when the outermost scope ends. Until then loops find the host in its old mode.
- A change of mode moves rows, so a `ref` to an aspect of that type is taken again after it. See [Storage](Storage.md).
- Write the value most hosts live in first: creating and freeing a host in it costs what it does without a mode.
- Not built yet: two modes in one host, a mode in a type that is derived from, a mode in a `piece`, and a mode in a loop with `by`.

## Specification

- [Entity component system: Modes](../../Specification/ECS.md#modes-mode)
- [Entity component system: What a loop sees while its body changes the storage](../../Specification/ECS.md#what-a-loop-sees-while-its-body-changes-the-storage)
- [Type categories: `enum`](../../Specification/Types.md#enum)

---
title: Storage
description: How the ECS stores the aspects of each entity type, and what freeing an entity does to the order.
nav_order: 6020
---

# Storage

Each entity type keeps one array for each of its aspect fields. The health values of every `Soldier` sit side by side, and so do their positions.

## Intent

A loop over one aspect touches one array from start to end, which is the access pattern memory is fastest at. To keep the arrays packed, a freed entity leaves no hole: the last live entity moves into its place.

## Example

```ez
aspect Tag
{
	var me.id Int
	init(id Int) { me.id = id }
}

entity Marker
{
	var me.tag Tag
	init(id Int) { me.tag = Tag(id) }
}

init main()
{
	ref first = Marker(1)
	ref second = Marker(2)
	ref third = Marker(3)

	free first                          # `third` moves into the slot of `first`.

	all tag Tag { IO.print(tag.id) }    # The order is no longer the order of creation.

	ref fourth = Marker(4)              # Reuses the capacity that is already there.

	free second
	free third
	free fourth
}
```

## Limits at a glance

- The order an `all` loop visits can change after a `free`. Do not rely on it.
- A `ref` to an aspect is not used after its row may have moved: after an entity of a type that holds the aspect is created or freed. Take it again (`place = ship.place`), or keep a reference to the entity, which does not move.
- The arrays keep their capacity when entities are freed, for reuse.
- Aspect fields inherited from a base entity type are stored with the derived type.
- An aspect inside a [node](Prefabs.md) has its own array too, and shares the index of its entity.
- The entity itself is a heap instance today. Storing the entity's own fields in arrays as well is planned.
- An aspect's `fini` runs when its entity is freed, before the slot is removed.

## Specification

- [Entity component system: ECS iteration](../../Specification/ECS.md#ecs-iteration)
- [Entity component system: A reference to an aspect after its row may have moved](../../Specification/ECS.md#a-reference-to-an-aspect-after-its-row-may-have-moved)
- [Type categories: `entity`](../../Specification/Types.md#entity) and [`aspect`](../../Specification/Types.md#aspect)
- [Heap management and allocation: Heap roots and headers](../../Specification/Memory.md#heap-roots-and-headers), for the entity's slot index

---
title: Entity
description: A type owned by the ECS, held by reference and freed explicitly.
nav_order: 2090
---

# Entity

An `entity` is owned by the entity component system, not by a variable. Code holds it by reference, and it lives until it is freed.

An entity is the one category that can have [aspect](Aspect.md) fields. The guide to using entities and aspects together is under [ECS](../ECS/index.md).

## Example

```ez
aspect Life
{
	var me.health Num
	init(health Num) { me.health = health }
}

entity Ship
{
	var me.name Text
	var me.life Life
	ref me.target Ship!                 # A link to another entity is weak.

	init(name Text)
	{
		me.name = name
		me.life = Life(100)
		me.target = nil
	}

	fini() { IO.print("`me.name` removed") }
}

func describe(ship Ship)
{
	if ship.target { IO.print("`ship.name` targets `ship.target.name`") }
	else { IO.print("`ship.name` has no target") }
}

init()
{
	ref hunter = Ship("Hunter")         # `ref`, never `var`: the ECS is the owner.
	ref prey = Ship("Prey")
	hunter.target = prey
	describe(hunter)

	free prey                           # Any reference can free an entity.
	describe(hunter)                    # The weak link now reads as `nil`.

	free hunter
}
```

## Limits at a glance

- An entity is never held by `var` or `out`, and `in` and `out` parameters do not apply to it.
- It is held by a `ref` on the stack, or by a weak `ref name Type!` anywhere.
- It is never destroyed automatically while the program runs. Only `free` destroys it.
- Its `fini` runs just before its aspects are destroyed.
- Constructing one gives a borrow, so `ref ship = Ship("A")` is the normal form.

## Specification

- [Type categories: `entity`](../../Specification/Types.md#entity)
- [Entity component system](../../Specification/ECS.md)
- [Bindings: Fresh owners](../../Specification/Bindings.md#fresh-owners), for why a new entity is a borrow
- [Construction and finalization: Finalizers](../../Specification/Construction.md#finalizers)

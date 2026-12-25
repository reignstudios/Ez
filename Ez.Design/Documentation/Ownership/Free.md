---
title: Free
description: Destroying a value explicitly with free, and what may be freed.
nav_order: 3080
---

# Free

`free target` destroys a value now: it runs the finalizer and releases the memory.

## Intent

Most values never need it, because a `var` cleans up at the end of its scope. `free` is for the two cases where no scope decides: an `out` local or `in` parameter, which must be ended by hand, and an `entity`, which lives until someone says otherwise.

## Example

```ez
object Item
{
	var me.id Int
	init(id Int) { me.id = id }
	fini() { IO.print("item `me.id` freed") }
}

entity Ship
{
	var me.id Int
	init(id Int) { me.id = id }
}

func discard(in item Item) { free item }

init main()
{
	out first = Item(1)
	free first                  # Destroyed here. `first` cannot be used again.

	out second = Item(2)
	discard(take second)

	ref ship = Ship(1)          # An entity is owned by the ECS...
	free ship                   # ...and lives until it is freed, through any reference.
}
```

## Limits at a glance

- On the stack, `free` takes an `out` local, an `in` parameter, or any reference to an `entity`. A `var` local is not freed by hand.
- An optional owning field can be freed too. It reads `nil` afterwards, and the `free` counts as a write of the field.
- A name that was freed cannot be read again until it is assigned.
- Inside a [`free { }` scope](FreeScopes.md) the instance is kept until the scope ends. Outside one it is destroyed on the spot.
- `free items[i]` on a raw array destroys what the slot holds, unchecked.

## Specification

- [Ownership operations: `copy`, `take` and `free`](../../Specification/Ownership.md#copy-take-and-free), under `free`
- [Type categories: `entity`](../../Specification/Types.md#entity)
- [Construction and finalization: Finalizers](../../Specification/Construction.md#finalizers)

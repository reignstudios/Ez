---
title: Var
description: The owning binding - a var destroys what it owns at every exit of its scope and when it is assigned again.
nav_order: 3010
---

# Var

`var` declares a name that owns its value. When the name goes out of scope, the value is destroyed. This holds for locals, for fields (`var me.field`) and for globals.

## Intent

`var` is the default, and it is what makes cleanup automatic: nothing has to be written for a value that lives and dies in one place. Because a `var` local keeps its value to the end, the compiler knows at every exit exactly what to destroy.

## Example

```ez
object Item
{
	var me.id Int
	init(id Int) { me.id = id }
	fini() { IO.print("dropped `me.id`") }
}

func run(early Bool)
{
	var item = Item(1)
	if early { return }         # Item 1 is dropped here.

	item = Item(2)              # Item 2 is built first, then item 1 is dropped.
}                               # Item 2 is dropped here.

init main()
{
	run(true)
	run(false)
}
```

## Limits at a glance

- A `var` local is cleaned up at every way out of its scope: the end of the block, `return`, `break`, `fail` and `fault`.
- Assigning to an owning `var` destroys what it held, after the new value is complete.
- The value given to an owning `var` must be new: a constructor or `out` result, a `copy`, or a `take`. `var b = a` with two owning names is an error.
- A `var` local does not hand its value on. The two exceptions move a *field* out of it: an optional owning field, and the consuming `take`. See [Take](Take.md).
- A weak type (`T!`) is never written on a `var`. An `entity` and an `aspect` cannot be a `var` local.

## Specification

- [Bindings: `var`](../../Specification/Bindings.md#var)
- [Bindings: Definite assignment](../../Specification/Bindings.md#definite-assignment-unsafe-and-global-facts)
- [Construction and finalization: Finalizers](../../Specification/Construction.md#finalizers), for when each category is destroyed

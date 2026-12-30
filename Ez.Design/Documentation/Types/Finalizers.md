---
title: Finalizers
description: Running code when a value is destroyed, with fini.
nav_order: 2140
---

# Finalizers

`fini` declares a finalizer: a body that runs when an instance is destroyed, just before its fields are released.

## Intent

Most types need no finalizer, because the fields they own are cleaned up for them. `fini` is for what the compiler cannot know about: memory from a C library, a file handle, a count kept somewhere else. Wrapping such a resource in a type with a `fini` puts its release on every path out of a scope, error paths included.

## Example

```ez
object Resource
{
	var me.id Int
	init(id Int) { me.id = id }
	fini() { IO.print("resource `me.id` closed") }
}

object Connection Resource
{
	init() { me.base(1) }
	fini() { IO.print("connection closed") }
}

piece Session
{
	var me.link Connection
	init() { me.link = Connection() }
	fini() { IO.print("session ended") }
}

init main()
{
	var session = Session()
	IO.print("working")
}
# Prints: working, session ended, connection closed, resource 1 closed.
```

## Limits at a glance

- `object`, `memory`, `error`, `entity`, `aspect`, `piece` and `tuple` may declare one `fini`. `enum`, `struct`, `union` and `trait` are never destroyed and may not.
- A `fini` takes no parameters and must not `fail` or `fault`.
- The order is fixed: a derived type before its base, and an owner before the fields it owns. Fields go from the last declared to the first.
- Inside a `free { ... }` scope the finalizer of a heap instance runs when the scope ends. A `piece` or `tuple` is finalized on the spot.
- A value whose `init` failed is not finalized.
- `fatal` stops the program without running finalizers.

## Specification

- [Construction and finalization: Finalizers](../../Specification/Construction.md#finalizers)
- [Ownership operations: `free { ... }` scopes](../../Specification/Ownership.md#free----scopes)
- [Error handling: Raw C resources](../../Specification/Errors.md#raw-c-resources)

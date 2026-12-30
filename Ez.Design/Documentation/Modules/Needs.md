---
title: Needs
description: Marking a type whose values are made from another value, so a global of it cannot outlive that value.
nav_order: 5052
---

# Needs

`@needs(Type)` on a type says a value of it is made from a `Type` and must be destroyed before it. The compiler then checks every global that holds one.

## Intent

Some values are only good while another is alive: a buffer and the device it was made on, a statement and its database. Inside a function the order takes care of itself. Globals are different: they live until the program ends, and a library's globals are finalized after the program's. A library that keeps such a value in a global releases it on something that is already gone, and the program crashes as it closes. `@needs` turns that into an error where the global is declared. The type is marked once, and every type that holds it is covered.

## Example

```ez
object Device
{
	var me.id Int
	init() { me.id = 1 }
	fini() { IO.print("device closed") }
}

object Buffer @needs(Device)
{
	var me.id Int
	init(device Device) { me.id = device.id }
	fini() { IO.print("buffer closed") }
}

object Mesh                         # Needs `Device` too, since it holds a `Buffer`.
{
	var me.vertices Buffer
	init(device Device) { me.vertices = Buffer(device) }
}

var device Device
var mesh Mesh                       # After `device`, so it is finalized first.

init main()
{
	device = Device()
	mesh = Mesh(device)
	IO.print("mesh `mesh.vertices.id`")
}   # Prints "buffer closed", then "device closed".
```

Declared the other way round, `var mesh Mesh` is an error: no `Device` is declared before it.

## Limits at a glance

- The needed global is declared earlier in the same module, or is in a module that this one uses.
- A module that has no such global cannot keep the value. It offers a type that holds it, and the program declares the global.
- A type that holds both, the needed value in a field declared before the other, needs nothing from outside: fields are destroyed last to first.
- A `ref`, a weak reference and a raw pointer own nothing and are not counted.
- Locals, fields and arguments are not checked, and neither is an entity alive at program end.
- The check is by type: with two devices, it does not know which one a buffer came from.

## Specification

- [Construction and finalization: `@needs`](../../Specification/Construction.md#needs-a-value-made-from-another)
- [Construction and finalization: Order at program end](../../Specification/Construction.md#order-at-program-end)

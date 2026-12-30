---
title: Needs
description: Marking a type whose values are made from another value, so a global of it is destroyed before that value.
nav_order: 5052
---

# Needs

`@needs(Type)` on a type says a value of it is made from a `Type` and must be destroyed before it. At the end of the program every global that holds one is then destroyed first.

## Intent

Some values are only good while another is alive: a buffer and the device it was made on, a statement and its database. Inside a function the order takes care of itself. Globals are different: they live until the program ends, and a library's globals are finalized after the program's. A library that keeps such a value in a global would release it on something that is already gone, and the program would crash as it closes. `@needs` gives the order instead: the type is marked once, every type that holds it is covered, and a global of it goes before the value it was made from, in whichever module each is.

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

var mesh Mesh                       # Needs a `Device`, so it is finalized before `device`.
var device Device

init main()
{
	device = Device()
	mesh = Mesh(device)
	IO.print("mesh `mesh.vertices.id`")
}   # Prints "buffer closed", then "device closed".
```

Without `@needs` the device would go first here, since globals are finalized from the last declared to the first.

## Limits at a glance

- It orders globals and live entities at the end of the program, across modules. The order of two globals is never an error.
- A type that holds both, the needed value in a field declared before the other, needs nothing from outside: fields are destroyed last to first.
- A `ref`, a weak reference and a raw pointer own nothing and are not counted.
- Locals, fields and arguments are not ordered. Two mistakes there are errors: a type that declares the field holding the `Type` after a field that needs it, and a global that needs a `Type` in a program where no global holds one.
- A `fini` cannot use a global that needs its own type: that one is already gone.
- The order is by type: with two devices, a buffer goes before both.

## Specification

- [Construction and finalization: `@needs`](../../Specification/Construction.md#needs-a-value-made-from-another)
- [Construction and finalization: Order at program end](../../Specification/Construction.md#order-at-program-end)

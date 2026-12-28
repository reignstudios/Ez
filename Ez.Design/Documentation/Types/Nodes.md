---
title: Nodes
description: A part of a type declared in place, with its own fields and functions, and path names for reaching into it.
nav_order: 2055
---

# Nodes

A node is a part of a type that is declared where it is used and has no type name: `var me.engine { ... }`. It has its own fields, functions and further nodes, and it is stored inside the type it is part of, which is called its host.

## Intent

Some structure belongs to one type only. The engine of this `Car` is not a reusable `Engine`; it is a section of the car, and its functions need the rest of the car. A node models that directly: the structure is written in place, a function of the node can reach the whole host, and the path to anything inside is known when the program is compiled. Deep paths get a short name with `def`, and `impl me.node` lets a second file add to a node, which is how a tool can extend a type a person wrote.

## Example

```ez
object Car
{
	var me.speed Int

	var me.engine                       # A node: a part of every `Car`, with no type name.
	{
		var it.heat Int                 # `it` is the node.
		var it.fan
		{
			var it.spinning Bool
			func it.start() { it.spinning = true }
		}

		func it.run()
		{
			it.heat += me.speed         # `me` is still the `Car`.
			if it.heat > 5 { it.fan.start() }
		}
	}

	def me.fan = me.engine.fan          # Another name for a path inside the type.

	init(speed Int) { me.speed = speed }
}

impl Car
{
	impl me.engine                      # More for a node, from outside its declaration.
	{
		var it.serviced Bool
		func it.service() { it.heat = 0  it.serviced = true }
	}
}

init main()
{
	var car = Car(3)
	car.engine.run()
	car.engine.run()
	IO.print("heat `car.engine.heat`, fan `car.fan.spinning`")

	ref engine = car.engine             # A node is borrowed, never copied or moved.
	engine.service()
	IO.print("heat `car.engine.heat`")
}
```

## Limits at a glance

- A node is declared in an `entity`, an `object` or a `piece`, or inside another node. Not in a generic type.
- Inside a node, `it` is the node and `me` is the host. Fields and functions of the node are declared with `it`.
- A node is reached through its host and can be borrowed. It is never a local, a copy, an argument that is taken, or an item of a collection.
- A node is not constructed with arguments. In the host's `init` its fields start at their defaults and are then assigned. A field that has no default must be assigned there, or by an `init()` the node declares itself.
- A node may implement a trait with `impl as SomeTrait { }`, or be declared with it: `var me.wing as SomeTrait { }`. The node then gets the trait's fields and default functions, so several nodes share one shape. The trait is used from an `all` loop, with `up`; see [Prefabs](../ECS/Prefabs.md).
- A `def` path name stores nothing, names fields only, and cannot reuse the name of a field or function.
- `impl me.node` extends a node of the type, in the module of the type: one the type declares, or one a trait gives it. The node may be named by a `def` path name.

## Specification

- [Type categories: Nodes](../../Specification/Types.md#nodes)
- [Type categories: Type extensions](../../Specification/Types.md#type-extensions), for `impl`
- [Entity component system: Hosts and nodes](../../Specification/ECS.md#hosts-and-nodes), for aspects inside a node

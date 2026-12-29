---
title: Prefabs
description: One instance made of several nodes that each have aspects, with reusable pieces and objects that hold aspects too.
nav_order: 6025
---

# Prefabs

A prefab is a game object made of parts: a body, an arm on the body, a claw on the arm. In Ez it is one type whose parts are [nodes](../Types/Nodes.md), each with its own aspects. There is no keyword for it; it is what nodes, aspects and `all` loops add up to.

## Intent

A scene tree builds such an object from many small heap nodes that find each other at run time. When the shape is known as the program is written, none of that is needed: the whole prefab is one instance with one row index, every part is reached by a fixed path, and each part's aspects sit in packed arrays with those of every other instance. An `all` loop works per node, so "everything with a place and a motion" finds the arm of a rover as readily as the rover itself.

## Example

```ez
aspect Place
{
	var me.x Int
	init() { me.x = 0 }
	init(x Int) { me.x = x }
}

aspect Motion
{
	var me.dx Int
	init() { me.dx = 1 }
}

piece Wheel                             # A reusable part with an aspect: it has rows of its own.
{
	var me.place Place
	init() { }
	init(x Int) { me.place = Place(x) }
}

entity Rover
{
	var me.place Place                  # The root node.
	var me.motion Motion

	var me.arm                          # A node with its own aspects.
	{
		var it.place Place
		var it.motion Motion
		var it.claw { var it.place Place }
	}

	var me.front Wheel
	var me.back Wheel

	init(x Int)
	{
		me.place = Place(x)
		me.arm.place = Place(x + 10)
		me.arm.claw.place = Place(x + 20)
		me.front = Wheel(x + 1)
		me.back = Wheel(x - 1)
	}
}

object Crate                            # An object may hold aspects too. It still has one owner.
{
	var me.place Place
	init(x Int) { me.place = Place(x) }
}

init main()
{
	ref rover = Rover(100)
	var crate = Crate(7)

	var places = 0
	all place Place { places += 1 }             # 3 nodes of the rover, 2 wheels, 1 crate.
	IO.print("`places` places")

	all place Place, motion Motion {            # The root and the arm; the claw has no `Motion`.
		place.x += motion.dx
	}
	IO.print("`rover.place.x` `rover.arm.place.x` `rover.arm.claw.place.x`")

	var owned = 0
	all owner Entity, place Place { owned += 1 }    # Once for each node of an entity.
	IO.print("`owned` owned")

	var reach = 0
	all place Place, up parent Place {          # The arm under the root, and the claw under the arm.
		reach += place.x - parent.x
	}
	IO.print("reach `reach`")

	free rover                                  # Its nodes and its wheels go with it.
	places = 0
	all place Place { places += 1 }
	IO.print("`places` left")
}
```

## Limits at a glance

- An `all` loop visits nodes: a host is visited once for each of its nodes that has the aspects the loop names, and `!Aspect` leaves out nodes, not whole hosts. `!up Aspect` leaves out the nodes that have one above with the aspect.
- A node holds one aspect of each type. A second one goes in a node of its own.
- A named `piece` with an aspect has its own rows. It is built in a field of its host and stays there: no local, no copy, no collection of them.
- An `object` with an aspect is visited like an entity, and its rows go when its owner drops it.
- A loop that binds the owner (`all owner Entity, ...`) visits entities only. It skips the rows of pieces and objects.
- Dropping an object that holds aspects counts as a `free` of it: a loop over those aspects that may drop one runs inside a `free { }` scope.
- `craft Craft`, a trait without `up`, binds the visited node itself as that trait, and the loop visits only nodes that implement it.
- `up parent Jointed`, with a trait, binds the nearest node above that implements it. A node implements a trait with `impl as Jointed { }` inside its braces.
- `up parent Place` in a loop binds the same or another aspect of the nearest node above, as a direct reference. A node with nothing above it is skipped, or gets `nil` with `up parent Place?`.
- `up` stays inside one instance. It does not reach out of a named `piece` into the type that holds it.

## Specification

- [Entity component system: Hosts and nodes](../../Specification/ECS.md#hosts-and-nodes)
- [Entity component system: ECS iteration](../../Specification/ECS.md#ecs-iteration)
- [Type categories: Nodes](../../Specification/Types.md#nodes)

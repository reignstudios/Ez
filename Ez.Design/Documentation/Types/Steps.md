---
title: Steps
description: Leaving a named part of a function for another file of the module to write, with step.
nav_order: 2185
---

# Steps

`step name` in a function marks a place where another part of the module adds statements, written as `step me.name { ... }` for an `init` and `step function.name { ... }` for a function.

## Intent

A type is often written by two hands: a tool writes one file and a person another, or a library part and a program part share a type through `impl`. A function call from one to the other is not enough for an `init`, since a called function cannot assign a field that has no default. A step is part of the function it is in, so its body can. It also says who may add what, and where: nothing else can run a step, and one that is left out costs nothing.

## Example

```ez
object Mesh
{
	var me.id Int
	init(id Int) { me.id = id }
}

object Thing
{
	var me.mesh Mesh                    # No default: an `init` must assign it.
	var me.count Int

	init(start Int)
	{
		me.count = start
		step setup @required            # The program does not build without its body.
		step ready @optional            # Not written below, so nothing happens here.
	}

	func me.grow(by Int) Int
	{
		me.count += by
		step grown @optional
		return me.count
	}
}

# In a real program this is another file of the module, such as `Thing-user.z`.
impl Thing
{
	var me.largest Int

	step me.setup { me.mesh = Mesh(start + 30) }        # Sees the parameter `start`.

	step me.grow.grown
	{
		if me.count > me.largest { me.largest = me.count }
	}
}

init main()
{
	var thing = Thing(4)
	IO.print("`thing.mesh.id` `thing.grow(5)` `thing.largest`")     # 34 9 9
}
```

## Limits at a glance

- A step is written at the top of a function's body, not inside a branch or a loop.
- Its body is written once, in the same module: in the type or an `impl` of it, or in the module for a function of the module.
- Every function of one name has the same steps.
- The body uses `me`, what the type or module has, and the function's parameters. It does not use the function's locals, and does not `return`.
- A step is marked `@optional` or `@required`. A required step without a body is an error.
- Nothing calls a step. To run the same statements from two places, write a function.
- `step` is a keyword only before a name. A variable may still be called `step`.

## Specification

- [Functions: Steps](../../Specification/Functions.md#steps-step)
- [Type categories: Type extensions](../../Specification/Types.md#type-extensions)

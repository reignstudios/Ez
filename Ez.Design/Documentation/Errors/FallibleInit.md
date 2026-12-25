---
title: Fallible init
description: A constructor that fails or faults, and how the fields it had already built are cleaned up.
nav_order: 4050
---

# Fallible init

An `init` may `fail` or `fault` like any function. The caller never sees a half-built value: whatever the `init` had already assigned is cleaned up, and the constructor call takes the failure path.

## Intent

A type that loads a file or opens a device cannot always be built. Letting `init` fail removes the two usual workarounds: a constructor that returns a broken instance to be tested later, and a separate `setup()` that every user must remember to call.

## Example

```ez
object Texture
{
	var me.size Int
	init(size Int) { me.size = size }
	fini() { IO.print("texture released") }
}

object Material
{
	var me.color Texture
	var me.gloss Texture

	init(colorSize Int, glossSize Int)
	{
		if colorSize == 0 { fail }          # Nothing built yet: nothing to clean up.
		me.color = Texture(colorSize)
		if glossSize == 0 { fail }          # `me.color` is released here.
		me.gloss = Texture(glossSize)
	}

	fini() { IO.print("material released") }    # Does not run for a failed `init`.
}

init main()
{
	var material = Material(64, 0) !? {
		IO.print("Could not build the material.")
		return
	}
	IO.print("built: `material.color.size`")
}
```

## Limits at a glance

- The type's own `fini` does not run when its `init` fails. The fields that were built are complete values, and theirs do.
- An owning field that is assigned on only some of the paths to a failure is a compile error.
- If a base `init` fails, the derived fields assigned so far are cleaned up. If the derived `init` fails afterwards, the base is fully destroyed.
- The `init` of a `struct` or a `union` must not fail. Use a function that returns the struct. See [Totality](Totality.md).
- An `all` loop inside an entity's `init` could see the half-built entity. This is not supported.

## Specification

- [Error handling: Fallible `init`](../../Specification/Errors.md#fallible-init), with what each type category releases
- [Construction and finalization: Finalizers](../../Specification/Construction.md#finalizers)
- [Type categories: `aspect`](../../Specification/Types.md#aspect), for an aspect `init` that fails

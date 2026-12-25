---
title: Default construction
description: What a field gets when an init leaves it out, and the init() the compiler writes for a type that declares none.
nav_order: 2135
---

# Default construction

An instance is complete when its `init` ends. A field the `init` does not assign is given its default by the compiler, and a type that declares no `init` gets one that does only that.

## Intent

Storage is not cleared when an instance is made, so a field nobody wrote would hold whatever was there before. Ez closes that gap without asking you to write every field out:

- **A field you leave out gets its default**: zero, `false`, the first `enum` value, `nil`, or the `init()` of its type.
- **A type without an `init` can still be constructed.** The compiler writes `init() { }` for it, so `Size()` is a `Size` with every field at its default.
- **Half-assigned is an error.** A field is assigned on every path through an `init`, or on none. That keeps "which value does it have here?" answerable by reading the code.

## Example

```ez
enum Mode
{
	idle
	busy
}

struct Size                         # No `init`: the compiler writes `init() { }`.
{
	var me.width Int
	var me.height Int
}

object Label
{
	var me.text Text
	init() { me.text = "untitled" }
}

object Window
{
	var me.title Text
	var me.size Size                # Left out below: `Size()`, so 0 by 0.
	var me.mode Mode                # The first value, `Mode.idle`.
	var me.visible Bool             # `false`.
	var me.label Label              # `Label()`.
	var me.parent Window?           # `nil`.

	init(title Text)
	{
		me.title = title
		if title == "" { return }   # The defaults are written at every exit.
		me.visible = true
	}
}

init main()
{
	var size = Size()
	var window = Window("Main")
	IO.print("`size.width` `window.size.height` `window.visible` `window.label.text`")
}
```

## Limits at a glance

- A type whose every `init` takes arguments has no default. A field of such a type must be assigned.
- An `init()` that can fail is not a default.
- A type that declares any `init` gets none from the compiler.
- A field is assigned as a whole before it is read or changed in part: `me.size = Size()` comes before `me.size.width = 3`.
- A function called on `me` needs a complete instance, so the defaults are written before the call. A field without a default must be assigned before it.
- An external (`@extern`) type has a default only when an `init()` is written for it.
- A local variable never takes a default. It is assigned before it is used.

## Specification

- [Construction and finalization: Full setup](../../Specification/Construction.md#full-setup)
- [Errors: Fallible `init`](../../Specification/Errors.md#fallible-init)

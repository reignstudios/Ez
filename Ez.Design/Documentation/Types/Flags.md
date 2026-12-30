---
title: Flags
description: An enum whose values are bits, held as a set, declared with @flags.
nav_order: 2015
---

# Flags

An `enum` written with `@flags` is a set: a variable of it holds any number of its values at once.

## Intent

Several yes-or-no facts about one thing usually travel together: whether a part is on, whether it is visible, whether it is selected. As separate `Bool` fields each takes a byte and each is passed alone. As flags they are one small integer with a name for every bit, which is passed, compared and stored as one value. Each question and each change is an operation on that integer, written where it is used.

## Example

```ez
enum Shown @flags
{
	on
	visible
	selected
}

func describe(state Shown)
{
	if state.isEmpty() { IO.print("nothing") }
	if state.has(Shown.on | Shown.visible) { IO.print("on and visible") }
	if state.any(Shown.selected | Shown.visible) { IO.print("selected or visible") }
}

init main()
{
	var state = Shown()                     # The empty set.
	describe(state)

	state.on(Shown.on | Shown.visible)
	describe(state)

	state.off(Shown.on)
	state.toggle(Shown.selected)
	state.set(Shown.on, false)              # `on` or `off`, by a `Bool`.
	if state == Shown.visible | Shown.selected { IO.print("as expected") }

	state.clear()
}
```

## Limits at a glance

- At most 64 values. A set takes one byte for up to 8 values, then 2, 4 and 8 bytes.
- The empty set is written `Shown()`. No value is added to the enum for it.
- `on`, `off`, `toggle`, `set` and `clear` are called on a variable, a field or an element.
- Sets are joined with `|` and compared with `==` and `!=`. There is no arithmetic, no `&` and no `match` on a set.
- Both sides of an operator, and the argument of a function, are of the same `@flags` type.

## Specification

- [Type categories: Flags](../../Specification/Types.md#flags-flags)
- [Type categories: `enum`](../../Specification/Types.md#enum)

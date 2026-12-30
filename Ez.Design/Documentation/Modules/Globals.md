---
title: Globals
description: Module-level variables, their initial values, and when they are cleaned up.
nav_order: 5050
---

# Globals

A `var` written at module level is a global: one value for the whole program, reached from other modules through the module name.

## Intent

Some state belongs to the program and not to any one value: a counter, a setting, the one instance of a service. A global holds it, under the same access rule as a field, so other modules can read it and only its own module family can change it.

## Example

```ez
object Session
{
	var me.id Int
	init(id Int) { me.id = id }
	fini() { IO.print("session closed") }
}

module Stats
{
	var total Int = 0               # Readable everywhere, written by `Stats`.
	var limit Int @public = 100     # Anyone may write.

	func record(points Int) { total += points }
}

var current Session?                # No value yet: starts as nil.

init main()
{
	current = Session(1)
	Stats.record(5)
	Stats.limit = 50

	if current { IO.print("session `current.id`: `Stats.total` of `Stats.limit`") }
}   # `current` is finalized when the program ends.
```

## Limits at a glance

- The starting value must be a compile-time value. A constructor call is not accepted yet, so an owning global is declared without a value and assigned in code.
- A global `Text` given no value is the empty text.
- A text literal with values between backticks cannot be a starting value.
- Owning globals are finalized when the program ends normally, live entities first, then the globals: those that need another (`@needs`) before it, the last one of a module first, and a module before the modules it uses. A `fatal` skips that.
- `@public`, `@private` and `@hidden` work on a global as they do on a field. See [Access](Access.md).

## Specification

- [Modules and naming: Module-level declarations](../../Specification/Modules.md#module-level-declarations)
- [Modules and naming: Field and variable access](../../Specification/Modules.md#field-and-variable-access)
- [Construction and finalization: Order at program end](../../Specification/Construction.md#order-at-program-end), for cleanup at program end

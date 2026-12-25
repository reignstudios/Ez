---
title: Fatal
description: The fatal keyword, which prints a message and stops the program without cleanup.
nav_order: 4030
---

# Fatal

`fatal "message"` prints the message and stops the program at once.

## Intent

Some states are bugs: an index past the end of a list, a value the code was promised it would never see. There is nothing sensible to return and nothing a caller could do. `fatal` says so and ends the run, which keeps the damage where it was found. The library uses it for its bounds checks.

It also ends an error chain that the program cannot survive: `!? fatal ...` and `!! fatal ...`.

## Example

```ez
func pick(value Int) Int
{
	if value > 0 { return value }
	fatal "pick: value must be positive"        # Ends the path: no `return` is needed after it.
}

func half(value Int) Int
{
	if value % 2 != 0 { fail }
	return value / 2
}

init main()
{
	var chosen = pick(3)
	var halved = half(8) !? fatal "half: an even number was promised"
	IO.print("`chosen` `halved`")
}
```

## Limits at a glance

- `fatal` cannot be handled. No `!?` or `!!` catches it.
- Nothing is cleaned up: no owner is destroyed and no finalizer runs. The process is aborted.
- The message is written to the error output.
- The message is a plain text literal. A literal with values between backticks is refused.
- A function that can only succeed or call `fatal` still counts as never failing. See [Totality](Totality.md).

## Specification

- [Error handling: Outcomes](../../Specification/Errors.md#outcomes)
- [Construction and finalization: Finalizers](../../Specification/Construction.md#finalizers), for what a fatal exit skips
- [Type categories: `Text`](../../Specification/Types.md#text), for the message

---
title: Error
description: The error category, the owned value that a fault carries to its handler.
nav_order: 2080
---

# Error

An `error` type is what a `fault` raises. It carries the details of what went wrong to the handler that catches it.

## Intent

An error is a small heap value made for one trip: from the place that found a problem to the place that deals with it. Having a category of its own lets a handler be chosen by error type, and lets the compiler manage the lifetime, so an error is never leaked and never used after its handler has finished.

How to raise and handle one is covered under [Fault](../Errors/Fault.md).

## Example

```ez
error ParseError
{
	var me.line Int
	var me.message Text

	init(line Int, message Text)
	{
		me.line = line
		me.message = message
	}
}

func parse(line Int) Int
{
	if line < 0 { fault ParseError(line, "negative line number") }
	return line * 2
}

init main()
{
	var value = parse(-1)
		!! e ParseError { IO.print("line `e.line`: `e.message`")  return }
		!! fatal "unexpected error"

	IO.print("parsed `value`")
}
```

## Limits at a glance

- An error has one owner and cannot be weakly referenced.
- The handler borrows the error. It cannot keep it, and the error is destroyed when the handler exits.
- A handler that names a type catches exactly that type. An error may have another error as its base, and a handler for the base does not catch it.
- An error cannot be copied with `copy`.
- An error may declare `fini`, which runs when it is destroyed.

## Specification

- [Type categories: `error`](../../Specification/Types.md#error)
- [Error handling: Error types](../../Specification/Errors.md#error-types)
- [Error handling: Operators](../../Specification/Errors.md#operators)

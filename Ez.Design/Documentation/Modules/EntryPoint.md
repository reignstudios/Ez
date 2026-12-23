---
title: Entry point
description: The init() function where an Ez program starts, and how the compiler picks it.
nav_order: 5060
---

# Entry point

A program starts in `init()`, written at module level. It takes no parameters and returns nothing.

## Intent

`init` is already the word for "set this up" on a type, and a program is set up the same way. A module with an `init()` is a program, and a folder can hold several of them side by side.

## Example

```ez
func main() Int             # An ordinary function. The name means nothing special.
{
	return 42
}

init()
{
	IO.print("Starting.")
	IO.print("The answer is `main()`.")
}
```

Build and run it by naming the module:

```
ez run Main
```

## Limits at a glance

- A module declares at most one entry point.
- Without a module name on the command line, the entry point is used only when exactly one top-level module of the working folder declares one.
- A `fail` must not escape `init()`. That is a compile error.
- A `fault` that reaches the entry point prints the error's type name, cleans up and exits with a nonzero code.
- When `init()` returns, live entities and owning globals are finalized.

## Specification

- [Modules and naming: Program entry point](../../Specification/Modules.md#program-entry-point)
- [Error handling: Entry point](../../Specification/Errors.md#entry-point)
- [Construction and finalization: Finalizers](../../Specification/Construction.md#finalizers)

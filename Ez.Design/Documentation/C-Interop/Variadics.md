---
title: Variadics
description: Declaring and calling C functions that take a variable number of arguments.
nav_order: 8030
---

# Variadics

An `@extern` function can end its parameter list with `...`, like C's `printf`. A call passes any number of further values after the named parameters.

## Intent

The `...` exists so that C's variadic functions can be called at all. It is a C feature seen through a window, not an Ez one: an Ez function cannot declare it, and the extra arguments are passed as written, with no checks.

## Example

```ez
using @extern("stdio.h")

func format(buffer C.Char*, size C.Size, format const C.Char*, ...) C.Int @extern("snprintf") @noFormat

init main()
{
	var buffer C.Char[] = C.Lib.malloc(64)
	var name = "Bob"
	var count = 12
	var half Num = 0.5

	var written = format(buffer, 64, "%s has %d items, %.1f full", name, count, half)

	IO.printf("%s (%d characters)\n", buffer, written)
	C.Lib.free(buffer)
}
```

A `Text` in a variadic position passes its characters, which is why `name` works with `%s`.

## Limits at a glance

- `...` must be the last parameter, after at least one named one, and only on an `@extern` function.
- The extra arguments are not type-checked. A value that does not match the format is a bug the compiler cannot see.
- C's promotions apply: a `Num` arrives as a `double`, a small integer as an `int`.
- A variadic argument cannot take ownership.
- `@noFormat` makes a function refuse a text literal with values between backticks. Put it on every function that reads a C format.

## Specification

- [C interop and toolchain: C variadic functions](../../Specification/CInterop.md#c-variadic-functions)
- [Type categories: `Text`](../../Specification/Types.md#text), "`@toParam`" and "Formatted literals"

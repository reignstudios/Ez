---
title: Bool
description: The truth type of Ez, which is made by comparing and never treated as a number.
nav_order: 1060
---

# Bool

A `Bool` is `true` or `false`. It is what a comparison gives and what a condition takes.

## Intent

A `Bool` is not a number. Keeping the two apart catches the mistakes that come from C, where any number is a condition and any condition is a number: `if count` does not compile, and neither does `ready + 1`.

## Example

```ez
init main()
{
	var count = 3
	var hasItems = count != 0       # A number becomes a Bool by a comparison.
	var same = hasItems == true

	if hasItems and same { IO.print("some") }

	var asNumber = Int::hasItems    # A Bool becomes a number by a cast: 1.

	IO.print("`hasItems` `asNumber`")
}
```

## Limits at a glance

- No number is given to a `Bool` and no `Bool` to a number, not even the literals `0` and `1`.
- A `Bool` takes no arithmetic and has no order: `+`, `-`, `<` and the like are errors.
- `==` and `!=` compare two `Bool` values, never a `Bool` and a number.
- Nothing converts to a `Bool` on its own. A `Bool` is passed to C as a `C.Char`.
- The result of a C function that returns an integer is a number. Compare it before using it as a condition.

## Specification

- [Numeric types: `Bool`](../../Specification/Numerics.md#bool)
- [Control flow: Conditions](../../Specification/ControlFlow.md#conditions)

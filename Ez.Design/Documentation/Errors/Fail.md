---
title: Fail
description: The fail keyword for an expected failure without details, and the !? operator that must answer it.
nav_order: 4010
---

# Fail

`fail` ends a function with "this did not work" and nothing more. Every call to a function that can fail says what happens then, with `!?`.

## Intent

Many failures need no explanation: a key that is not in the map, a text that is not a number. Returning a special value for them is easy to forget to test. A `fail` cannot be forgotten, because the call does not compile without its `!?`, and it costs no more than a status code.

## Example

```ez
func half(value Int) Int
{
	if value % 2 != 0 { fail }
	return value / 2
}

func quarter(value Int) Int
{
	var first = half(value) !? fail         # Pass the failure on.
	return half(first) !? fail
}

init main()
{
	var a = half(8) !? 0                    # Use a value instead.
	var b = quarter(6) !? -1                # -1: half of 3 fails.

	var c = half(7) !? {                    # Or run a block that leaves.
		IO.print("7 is odd")
		return
	}

	if (half(a) !? 0) == 2 { IO.print("`a` `b` `c`") }
}
```

## Limits at a glance

- A call that can fail without a `!?` is a compile error. So is a `!?` on a call that cannot fail.
- The right side of `!?` is a value, a statement that leaves (`return`, `break`, `fail`, `fault`, `fatal`), or a block that ends by leaving.
- `!?` applies to everything on its left: `load(p) + 1 !? 0` handles the whole sum.
- Inside the condition of an `if` or a `for`, a handler with a block needs parentheses around it.
- A `fail` cannot leave the program's entry point.

## Specification

- [Error handling: Outcomes](../../Specification/Errors.md#outcomes)
- [Error handling: Operators](../../Specification/Errors.md#operators) and [Precedence](../../Specification/Errors.md#precedence)
- [Error handling: Entry point](../../Specification/Errors.md#entry-point)

---
title: Variables
description: Declaring local variables with var, with a written or an inferred type.
nav_order: 1030
---

# Variables

`var` declares a variable. Its type is written after the name, or left out and taken from the value.

## Intent

A variable holds a value for the rest of its scope, and for a type that needs cleanup it is also the owner that cleans up. That second role is covered under [Ownership](../Ownership/Var.md). This page is about the everyday use.

## Example

```ez
init main()
{
	var max Int = 10        # A written type.
	var count = 0           # Inferred: Int.
	var ratio = 2.5         # Inferred: Num.
	var name = "Bob"        # Inferred: Text.

	var total Int           # Declared now, assigned below.
	if count < max { total = max - count }
	else { total = 0 }

	count = count + 1
	IO.print("`name`: `count` of `total`, ratio `ratio`")
}
```

## Limits at a glance

- A variable must be assigned before it is read. One that is assigned on only some paths has to be given a value on the others.
- A whole-number literal without a written type makes an `Int`, or a 64-bit integer when the value does not fit.
- A decimal literal makes a `Num` when that holds the value exactly as written, and a `Number` otherwise.
- The type of a variable never changes. Assigning a value of another type needs a conversion or a [cast](Casts.md).
- A value that is fixed when the program is compiled is better written as a [constant](Constants.md).

## Specification

- [Bindings: `var`](../../Specification/Bindings.md#var)
- [Bindings: Definite assignment](../../Specification/Bindings.md#definite-assignment-unsafe-and-global-facts)
- [Numeric types: Literals](../../Specification/Numerics.md#literals)

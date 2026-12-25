---
title: Numbers
description: The integer and decimal types of Ez, how literals are typed, and when a conversion needs a cast.
nav_order: 1050
---

# Numbers

Ez has sized integer and decimal types, and a few short names for the common ones.

| Name | Is |
|---|---|
| `Int`, `UInt` | 32-bit signed and unsigned integers |
| `Integer` | 64-bit signed integer |
| `Int8` to `Int64`, `UInt8` to `UInt64` | integers of an exact size |
| `Num` | 32-bit decimal |
| `Number` | 64-bit decimal |
| `Count` | unsigned integer the size of a pointer, used for counts, sizes and indexes |
| `Byte` | 8-bit unsigned integer |

## Intent

The size of a number is always visible in its type, and a conversion that could lose part of a value is always visible as a cast. Widening happens on its own, because nothing is lost.

`Count` is the type the library uses for how many items there are and which one is meant, which is why an index is a `Count`.

## Example

```ez
init main()
{
	var count = 10                    # Int
	var big Integer = 5000000000
	var ratio = 2.5                   # Num
	var precise Number = 0.1

	var wide Integer = count          # Widening is implicit.
	var narrow = Int::big             # Narrowing needs a cast.
	var whole = Int::ratio            # So does decimal to integer.
	var mixed = count * ratio         # An integer joins a decimal calculation.

	var size Count = 3
	var lowest = Int.min(count, 4)
	var root = Num.sqrt(9.0)

	for i = Int.countTo(3) { IO.print(i) }
	IO.print("`wide` `narrow` `whole` `mixed` `size` `lowest` `root` `precise`")
}
```

## Limits at a glance

- An integer converts on its own only to a type that can hold every value of its type. Anything else is written `Type::value`.
- A decimal converts on its own only to a wider decimal. Decimal to integer always needs a cast.
- An integer literal must fit the type it is given to.
- Integers narrower than 32 bits are calculated as `Int`.
- A number is not a condition. Write `count != 0`. See [Bool](Bool.md).

## Specification

- [Numeric types](../../Specification/Numerics.md), in particular [Fixed aliases](../../Specification/Numerics.md#fixed-aliases), [Literals](../../Specification/Numerics.md#literals), [Conversions](../../Specification/Numerics.md#conversions) and [Arithmetic](../../Specification/Numerics.md#arithmetic)
- [Numeric types: Built-in functions](../../Specification/Numerics.md#built-in-functions) and [Integer iterators](../../Specification/Numerics.md#integer-iterators)

---
title: Casts
description: Converting a value explicitly with Type::value, and declaring an automatic conversion with @autoCast.
nav_order: 1130
---

# Casts

`Type::value` converts a value to `Type`. The type comes first.

## Intent

A conversion that can lose something is always written out, so it can be found by searching for `::`. A cast only ever converts: it never constructs and never produces an owner. `Type(args)` is the form that constructs.

For two types that are the same data under different names, `@autoCast` on the source type lets the conversion happen without a cast.

## Example

```ez
struct Celsius @autoCast(Degrees)
{
	var me.value Num
}

struct Degrees
{
	var me.value Num
}

func show(degrees Degrees) { IO.print(degrees.value) }

init main()
{
	var total Integer = 5000
	var small = Int::total              # Narrowing.
	var half = Num::small * 0.5         # `::` groups before `*`.
	var rounded = Int::(half + 0.5)     # Other operands need parentheses.
	var negated = Int::-total

	var reading Celsius
	reading.value = 21.5
	show(reading)                       # Converted by `@autoCast`.

	IO.print("`small` `half` `rounded` `negated`")
}
```

## Limits at a glance

- `::` groups more tightly than every binary operator: `Num::i * 2.5` is `(Num::i) * 2.5`.
- An operand that is more than a name, a member path, a call or a unary minus needs parentheses.
- A cast between a pointer and a decimal is refused.
- A cast between `struct` or `union` values needs a matching `@autoCast`.
- `@autoCast` reinterprets the data. The two types must have the same size and alignment, and that their fields line up is the declaration's promise.

## Specification

- [Type marks and casts: Casts](../../Specification/TypeMarks.md#casts)
- [Numeric types: Conversions](../../Specification/Numerics.md#conversions)
- [Type marks and casts: Pointer kinds](../../Specification/TypeMarks.md#pointer-kinds), for casts on pointers

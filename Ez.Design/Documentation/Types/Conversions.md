---
title: Conversions
description: Constructors marked @autoInit, which convert a value wherever their type is expected.
nav_order: 2190
---

# Conversions

A constructor marked `@autoInit` is a conversion. It takes one value, and it is called for you wherever its own type is expected and that value is given.

## Intent

A conversion removes the noise of writing `Text(point)` every time a point is printed. It is opt-in per constructor, and only one is ever applied to a value, so nothing converts through a chain of steps you did not ask for. This is how numbers join a text: the library declares the conversions from the number types to `Text`.

## Example

```ez
struct Point
{
	var me.x Int
	var me.y Int

	init(x Int, y Int) { me.x = x  me.y = y }
}

impl Text
{
	init(point Point) @autoInit
	{
		me = "(" + point.x + ", " + point.y + ")"
	}
}

func show(label Text) { IO.print(label) }

init main()
{
	var point = Point(3, 4)

	var label Text = point          # The same as Text(point).
	show(point)                     # Converted for the call.
	IO.print("At " + point)         # An operand of a text chain.
	IO.print("At `point`")          # And inside a formatted literal.
	show(label)
}
```

## Limits at a glance

- A conversion takes exactly one parameter.
- At most one conversion is applied to a value. Conversions do not chain.
- A constructor without `@autoInit` is never called for you.
- A conversion written with `impl` in another module is used only where that module is in view. See [Extensions](Extensions.md).
- The left end of a text chain must already be a text: `"" + count` works, `count + "!"` does not.

For two types with the same layout, see `@autoCast` under [Casts](../Basics/Casts.md).

## Specification

- [Type categories: Conversions](../../Specification/Types.md#conversions)
- [Type categories: Type extensions](../../Specification/Types.md#type-extensions)
- [Type categories: `Text`](../../Specification/Types.md#text), for the conversions the library declares

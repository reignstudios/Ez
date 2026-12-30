---
title: Text formatting
description: Writing values into a text literal with backticks, and the raw and plain literal prefixes.
nav_order: 7020
---

# Text formatting

A value between backticks inside a text literal is written into the text: ``"Hello `name`!"``.

## Intent

Building a message from values is the most common thing done with text, and it should read like the message. A formatted literal is a shorter way to write a `+` chain, with the same conversions and the same cost, so there is no separate formatting language to learn.

Two prefixes switch it off. `p"..."` is plain: a backtick is just a character. `r"..."` is raw: a backslash is just a character too.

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

init main()
{
	var name = "Bob"
	var age = 45
	var home = Point(3, 4)

	IO.print("Hello `name`!")                       # Hello Bob!
	IO.print("`name` is `age + 1` next year")       # Bob is 46 next year
	IO.print("Adult: `age >= 18`")                  # Adult: true
	IO.print("Lives at `home`")                     # Lives at (3, 4)

	IO.print("Use \`name\` here")                   # Use `name` here
	IO.print(p"Use `name` here")                    # The same, written plain.
	IO.print(r"C:\new\`name`")                      # Every character as written.
}
```

## Limits at a glance

- A long literal is written as several in a row, over as many lines as it needs: `"one, " "two"` is `"one, two"`.
- Only a literal is formatted. A text read from a file or built at run time is never searched for backticks.
- Anything that fits on the line can go between the backticks, except another text literal. Give that a name first.
- A value needs a conversion to `Text`. Numbers, characters and `Bool` have one; your own types get one with `@autoInit`.
- A formatted literal is built at run time, so it cannot be a `def`, a `match` case or a global's starting value. `r"..."` and `p"..."` can.
- `IO.printf` and the other C format functions refuse a formatted literal.
- There is no way yet to choose a number format, such as digits after the point.

## Specification

- [Expressions and operators: Literals](../../Specification/Expressions.md#literals), for backticks, escapes and prefixes
- [Type categories: `Text`](../../Specification/Types.md#text), "Formatted literals" and "Conversions to `Text`"
- [Type categories: Conversions](../../Specification/Types.md#conversions), for `@autoInit`

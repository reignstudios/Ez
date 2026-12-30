---
title: Text
description: Immutable text in Ez, how it is shared and passed, and how to join and search it.
nav_order: 7010
---

# Text

`Text` holds characters and their count. A text literal is a `Text`, and the characters of a text never change once it exists.

## Intent

Text is passed around more than any other data, so it has to be cheap to hand over and safe to keep. Ez gets both from one decision: a text is immutable. A copy shares the characters instead of duplicating them, a literal costs nothing at all, and nobody can change a text that someone else is reading.

Because that copy is a single increment, `Text` is the one owning type that is copied for you where another owner takes it. For every other type you write `copy`, so that the cost is in view.

To change characters in place, use a [TextBuilder](TextBuilder.md).

## Example

```ez
object Person
{
	var me.name Text
	init(name Text) { me.name = name }      # Keeps a copy, which shares the characters.
}

func greet(name Text)                        # Borrows. Nothing is copied or counted.
{
	IO.print("Hello, " + name)
}

init main()
{
	var bob = Person("Bob")
	greet(bob.name)

	var label = bob.name                    # Another holder of the same characters.
	label += " Smith"                       # `label` has a new value. `bob.name` is still "Bob".

	var line = "Name: " + label + " (" + label.count + ")"
	IO.print(line)

	var entry = Text("key=value")
	var at = entry.find("=")                # 3, or -1 when it is not there.
	var value = entry.slice(4, 5)           # A new text: "value".
	var loud = value.toUpper()              # "VALUE"
	if entry.startsWith("key") and entry.contains("=") { IO.print(loud) }

	var input = Text("42")
	var number = input.toInt() !? 0         # Fails when the text is not a whole number.
	if value == "value" { IO.print("`at` `number`") }
}
```

## Members

| Member | Gives |
|---|---|
| `count` | The number of characters |
| `isEmpty()` | `true` when there are none |
| `equals(other)`, `==`, `!=` | Whether two texts hold the same characters |
| `find(part)`, `findFrom(part, start)` | The index of the first `part`, or -1 |
| `contains(part)`, `startsWith(part)`, `endsWith(part)` | A `Bool` |
| `slice(start, count)` | A new text |
| `toUpper()`, `toLower()` | A new text |
| `trim()` | A new text without the blanks at its start and its end |
| `split(separator)` | A `List<Text>` of the parts between each `separator` |
| `toInt()`, `toNum()` | The whole text as a number. They `fail` otherwise. |
| `view(start, count)` | A [TextView](TextView.md) |

## Limits at a glance

- No character of a text can be written. Assign a new value, or use a `TextBuilder`.
- A `+` chain must start with a text: `"Count: " + count` works and `count + "!"` does not.
- `toUpper` and `toLower` change the letters `a` to `z` only.
- A `Text` parameter is a borrow, so `=` on it re-aims it. A function that changes its caller's text writes `text[] += "more"`.
- A `ref` to a text field follows the field, not the value: it reads the new text after the field is assigned. `copy` the text to keep a snapshot.
- A `struct` cannot hold a `Text`.

## Specification

- [Type categories: `Text`](../../Specification/Types.md#text)
- [Ownership operations: `copy`, `take` and `free`](../../Specification/Ownership.md#copy-take-and-free), for `@autoCopy`
- [Bindings: Fresh owners](../../Specification/Bindings.md#fresh-owners), for where a new text may be used without a `var`
- [Type categories: Conversions](../../Specification/Types.md#conversions), for what converts to `Text`

---
title: TextBuilder
description: The mutable text builder, for editing characters in place and building a text in steps.
nav_order: 7030
---

# TextBuilder

`TextBuilder` is text that can be edited. It holds its buffer alone, so every change happens in place.

## Intent

A `Text` never changes, which makes it cheap to share and wasteful to edit: each change makes a new text. A builder is the opposite trade. Reach for it to edit in the middle of a text, to build one in many steps, or to reuse one buffer for many texts.

When the text is finished, `take()` hands the buffer to a new `Text` without copying.

## Example

```ez
init main()
{
	var builder = TextBuilder()
	builder.append("Hello world")
	builder.insert(5, ",")              # Hello, world
	builder.set(0, 'J')                 # Jello, world
	builder.remove(7, 5)                # Jello,
	builder.add('!')                    # Jello, !

	var copied = builder.toText()       # A copy. The builder keeps its characters.
	var moved = builder.take()          # Hands the buffer over. The builder is empty again.
	IO.print(copied)
	IO.print(moved)

	for i = Int.countTo(3) {
		builder.clear()                 # Empties the builder and keeps its buffer.
		builder.append("line ")
		builder.add(Char::('0' + i))
		IO.print(builder.toText())
	}
}
```

## Members

| Member | Does |
|---|---|
| `TextBuilder()` | An empty builder. Nothing is allocated yet. |
| `TextBuilder(capacity)` | An empty builder with room for `capacity` characters |
| `count`, `capacity` | The characters held, and the room for them |
| `isEmpty()` | `true` when there are no characters |
| `append(text)` | Adds a text at the end |
| `appendView(view)` | Adds a [TextView](TextView.md) at the end. The view may be of this builder. |
| `add(char)` | Adds one character at the end |
| `insert(index, text)` | Puts `text` in front of the character at `index` |
| `remove(index, count)` | Takes out `count` characters from `index` |
| `at(index)` | The character at `index` |
| `set(index, char)` | Replaces the character at `index` |
| `clear()` | Removes every character and keeps the buffer |
| `reserve(capacity)` | Makes room for at least `capacity` characters |
| `view(start, count)` | A `TextView`, valid until the builder is changed |
| `toText()` | A new `Text` with a copy of the characters |
| `take()` | A new `Text` that takes the buffer. The builder is left empty. |

## Limits at a glance

- An index or a range past the end is a `fatal` error.
- A `copy` of a builder duplicates the characters, since each builder holds its own.
- A builder is not a `Text`: it has no `+` and is not passed where a `Text` is expected. Use `toText()` or `take()`.
- A view of a builder is valid only until the builder changes. This is not checked.
- The buffer grows by doubling when it is full.

## Specification

- [Type categories: `Text`](../../Specification/Types.md#text), "`TextBuilder`"
- [Ownership operations: `copy`, `take` and `free`](../../Specification/Ownership.md#copy-take-and-free), for a user-written `copy`

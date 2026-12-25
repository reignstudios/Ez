---
title: TextView
description: A borrowed run of characters inside a Text or a TextBuilder.
nav_order: 7040
---

# TextView

A `TextView` is a pointer and a count into the characters of a `Text` or a `TextBuilder`. It owns nothing.

## Intent

Looking at part of a text should not need a new text. A view names a run of characters without copying them, which makes splitting a line into its parts free. `slice` is the alternative that copies and can be kept.

The price is that a view is only as good as what it points into. It is a plain value with no count behind it, so nothing keeps the characters alive and nothing notices when they change.

## Example

```ez
init main()
{
	var line = Text("name: Bob")

	var key = line.view(0, 4)           # "name"
	var value = line.view(6, 3)         # "Bob"

	if key.equals("name") and !value.isEmpty() {
		var owned = value.toText()      # A text of its own, safe to keep.
		IO.print(owned)
	}

	var builder = TextBuilder()
	builder.append("abc")
	builder.appendView(builder.view(0, 2))      # abcab
	IO.print(builder.toText())
}
```

## Members

| Member | Gives |
|---|---|
| `string`, `count` | The characters and how many there are |
| `isEmpty()` | `true` when the count is zero |
| `equals(text)` | Whether the view holds the same characters as a `Text` |
| `toText()` | A new `Text` with a copy of the characters |

A view is made by `view(start, count)` on a `Text` or a `TextBuilder`.

## Limits at a glance

- A view is valid only while its source is unchanged and alive. **The compiler does not check this.**
- The characters of a view do not end with a NUL, so a view cannot be passed to C as a string.
- `equals` compares a view with a `Text`. There is no function that compares two views.
- A range past the end of the source is a `fatal` error when the view is made.
- To keep the characters, call `toText()`.

## Specification

- [Type categories: `Text`](../../Specification/Types.md#text), "`TextView`"

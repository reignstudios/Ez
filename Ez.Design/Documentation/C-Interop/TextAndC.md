---
title: Text and C
description: Passing a Text to a C function and making a Text from a C string.
nav_order: 8040
---

# Text and C

A `Text` passes to a C function that reads a string, and `Text(cstring)` copies a C string into a new text. The two directions are deliberately different.

## Intent

Going to C is free and automatic: the characters of a text always end with a NUL, so a `Text` is already a valid C string, and a literal passes as a plain C literal.

Coming back is explicit. A C string has no count and no header, and Ez cannot know who owns it or how long it lives, so the only safe thing is a copy, and a copy should be visible.

## Example

```ez
func shout(message const C.Char*)       # A function that takes a C string.
{
	C.IO.puts(message)
}

init main()
{
	var name = Text("Bob")

	shout(name)                         # A text passes its characters.
	shout("A literal")                  # A literal passes as a C literal.
	shout("Hello, " + name)             # A new text is lent for the call.

	var size = C.String.strlen(name)    # 3

	var environment const C.Char* = C.Lib.getenv("PATH")
	if environment != nil {
		var path = Text(environment)    # Copies the C string into a text.
		IO.print("`size` `path.count != 0`")
	}
}
```

## Limits at a glance

- A `Text` converts only to a `const` C string. Its characters may be shared, so nothing may write them.
- A C string never becomes a `Text` on its own. Write `Text(cstring)`.
- The pointer a C function receives is valid for the call. A C function that keeps it is not caught.
- A [TextView](../Library/TextView.md) has no NUL at its end and cannot be passed as a C string.
- To fill a buffer from C, use a `C.Char[]` and make a text from it afterwards.

## Specification

- [Type categories: `Text`](../../Specification/Types.md#text), "Literals", "Conversions are one-way" and "New text held by the compiler"
- [Type marks and casts: Pointer kinds](../../Specification/TypeMarks.md#pointer-kinds), "C strings"
- [Type marks and casts: `const` in conversions](../../Specification/TypeMarks.md#const-in-conversions)

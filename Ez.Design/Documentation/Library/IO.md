---
title: IO
description: Writing to standard output with print, write and printf.
nav_order: 7110
---

# IO

The module `Ez.IO` writes to standard output. It has three functions: `print`, `write` and `printf`.

## Intent

`print` and `write` take a text and write it exactly. A `%` in it is just a character, so a text that came from a user or a file is always safe to print. Values are put into the text with [text formatting](TextFormatting.md), not with a format string.

`printf` is C's `printf`, kept for its number formats.

## Example

```ez
init main()
{
	var name = "Bob"
	var count = 3
	var ratio = 2.5

	IO.print("One line")                    # Writes the text and ends the line.
	IO.write("No line end, ")               # Writes exactly the text.
	IO.print("100% of `count`")             # A `%` is a character.

	IO.print(count)                         # Anything that converts to a text.
	IO.print("`name` has `count` items")

	IO.printf("%5.2f|%03i\n", ratio, count)     # C's printf, for its formats.
	IO.printf("%s\n", name)                     # A text passes its characters.
}
```

## Functions

| Function | Does |
|---|---|
| `IO.print(message Text)` | Writes the text and ends the line |
| `IO.print(message const C.Char*)` | Writes a C string and ends the line, without making a `Text` of it |
| `IO.write(message Text)` | Writes the text exactly as it is |
| `IO.write(message const C.Char*)` | Writes a C string exactly as it is |
| `IO.printf(format const C.Char*, ...)` | C's `printf`. The format is a C string, taken as written. |

`IO` is found without a `using`, like everything in the module `Ez`.

## Limits at a glance

- `IO.printf` refuses a literal with values between backticks as any of its arguments: a `%` in a value would be read as a format. Write the format with plain text, or use `p"..."`.
- The arguments after the format of `printf` are not type-checked. They must match the format, as in C.
- There is no input function yet, and no output to a file. The C functions are in `C.IO`.

## Specification

- [C interop and toolchain: Output](../../Specification/CInterop.md#output)
- [C interop and toolchain: C variadic functions](../../Specification/CInterop.md#c-variadic-functions), for `...` and `@noFormat`
- [Type categories: `Text`](../../Specification/Types.md#text), for what a `Text` passes to C

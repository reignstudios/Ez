---
title: Source text
description: Comments, statements, blocks and the built-in literals of an Ez source file.
nav_order: 1020
---

# Source text

An Ez source file is plain text in a `.z` file. Statements need no terminator, blocks are wrapped in `{` and `}`, and a comment starts with `#`.

## Intent

The surface is kept small so that code reads the same wherever it is written. There is one comment form and one block form, and a line break means nothing more than a space does.

## Example

```ez
# A comment runs to the end of the line.
init main()
{
	var ready = true    # A comment may follow a statement.
	var count = 1  count += 1    # Two statements on one line.

	if ready and count == 2 {
		IO.print("A text literal, with a \"quote\" and a tab:\t.")
	}
}
```

## Limits at a glance

- There is no block comment. Start each line with `#`.
- A text literal ends on the line it starts on.
- `nil` is the "no value" of an optional, weak or raw pointer binding. It is not a number and not a `Bool`.
- `true` and `false` are the two values of [`Bool`](Bool.md).
- A backtick inside a text literal starts a value written into the text. See [Text formatting](../Library/TextFormatting.md).

## Specification

- [Modules and naming: Source text](../../Specification/Modules.md#source-text)
- [Expressions and operators: Literals](../../Specification/Expressions.md#literals)

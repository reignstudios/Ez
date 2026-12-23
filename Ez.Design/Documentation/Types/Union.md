---
title: Union
description: Fields that overlap in one storage, as in a C union.
nav_order: 2030
---

# Union

A `union` is a type whose fields all share the same storage. Writing one field overwrites the others.

## Intent

A union exists to match data laid out by C, and for the cases where the same bytes must be read as more than one type, such as data handed to a GPU. Nothing records which field was written last, so a union is unsafe by nature: reach for it only when the layout is the point.

## Example

```ez
union Bits
{
	var me.whole UInt32
	var me.fraction Num32
}

init()
{
	var bits Bits
	bits.fraction = 1.0
	IO.print("`bits.whole`")    # The same four bytes, read as an integer.

	var other = bits            # Copied, like a struct.
	other.whole = 0
	IO.print("`bits.whole`")    # Unchanged.
}
```

## Limits at a glance

- Reading a field other than the one last written is not checked.
- A union is copied when assigned or passed, and is never destroyed.
- A union has no `fini`, and its `init` must not `fail` or `fault`.
- A union cannot contain itself.
- Fields are `@public` unless marked otherwise.

## Specification

- [Type categories: `union`](../../Specification/Types.md#union), including the open question about owned fields
- [Type categories: Type recursion](../../Specification/Types.md#type-recursion)

---
title: Union
description: Fields that overlap in one storage, as in a C union.
nav_order: 2030
---

# Union

A `union` is a type whose fields all share the same storage. Writing one field overwrites the others.

## Intent

A union exists for C interop: it matches a union declared by a C library. Nothing records which field was written last, so a union is unsafe wherever it is used. That may change: a `kind` field that records the field in use could make a union safe one day. Until then, reach for one only when a C layout demands it.

## Example

```ez
union Bits
{
	var me.whole UInt32
	var me.fraction Num32
}

init main()
{
	var bits Bits
	bits.fraction = 1.0
	IO.print(bits.whole)        # The same four bytes, read as an integer.

	var other = bits            # Copied, like a struct.
	other.whole = 0
	IO.print(bits.whole)        # Unchanged.
}
```

## Limits at a glance

- Reading a field other than the one last written is not checked.
- A union is copied when assigned or passed, and is never destroyed.
- Its fields are what a struct may hold: enums, structs, other unions and raw pointers. It cannot hold an `object` or a `piece`.
- A union has no `fini`, and its `init` must not `fail` or `fault`.
- A union cannot contain itself.
- Fields are `@public` unless marked otherwise.

## Specification

- [Type categories: `union`](../../Specification/Types.md#union)
- [Type categories: Type recursion](../../Specification/Types.md#type-recursion)

---
title: Layout
description: Asking for the size and alignment of a type, and giving the layout of a C type.
nav_order: 8060
---

# Layout

`T.memSize` and `T.memAlignment` give the size and alignment of a type in bytes, as compile-time values. `@extern("name", size, alignment)` goes the other way and tells Ez the layout of a C type.

## Intent

Code that allocates by hand needs to know how big things are, and it should know at compile time, so that a size can be a constant, a `def` argument or part of another layout. Ez works the layout out itself and does not wait for the C compiler.

For a C type that is only possible if the declaration states the layout, which is what the two extra arguments of `@extern` are for.

## Example

```ez
using Ez.RAM

struct Handle @extern("void*", RAM.addrSize, RAM.addrAlignment)

struct Pair<T>
{
	var me.tag Byte
	var me.value T
}

object Node
{
	var me.tag Byte
}

init main()
{
	var pairSize = Pair<Integer>.memSize            # 16: the tag, padding, the value.
	var pairAlign = Pair<Integer>.memAlignment      # 8
	var small = Pair<Byte>.memSize                  # 2
	var nodeSize = Node.memSize                     # The instance, header included.
	var handleSize = Handle.memSize                 # The size given in `@extern`.

	var sameAsC = pairSize == C.sizeof(Pair<Integer>)

	var block = RAM.allocFlex(Pair<Integer>)        # Uses `memSize`.
	RAM.freeFlex(block)

	IO.print("`pairSize` `pairAlign` `small` `nodeSize` `handleSize` `sameAsC`")
}
```

## Limits at a glance

- `memSize` and `memAlignment` are computed for Windows x64, the one target Ez is checked on.
- `T.memSize` of a heap type is the size of the instance. Ask for a pointer type to get the size of a pointer.
- `C.sizeof`, `C.alignof` and `C.offsetof` are passed to the C compiler as they are. They are not compile-time values in Ez.
- The size and alignment given to `@extern` are trusted. Nothing compares them with the C type.
- An `@extern` type without a layout has no `memSize`.

## Specification

- [C interop and toolchain: Layout queries and `@extern` layouts](../../Specification/CInterop.md#layout-queries-and-extern-layouts)
- [Numeric types: Declaring numeric types](../../Specification/Numerics.md#declaring-numeric-types), for the layout of a number type
- [Heap management and allocation: Allocators](../../Specification/Memory.md#allocators)

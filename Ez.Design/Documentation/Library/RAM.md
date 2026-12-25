---
title: RAM
description: The allocator functions and layout constants of the Ez.RAM module.
nav_order: 7130
---

# RAM

The module `Ez.RAM` is the door to raw memory: the two allocators that the language itself uses, and the sizes of the target's basic types.

## Intent

Most programs never call these. Objects, collections and text allocate for themselves. `RAM` is for writing such a type: a collection that manages its own buffer, or a wrapper around a C resource.

There are two allocators because there are two kinds of request. The **flexible** allocator serves blocks of any size that can be resized and freed one by one. The **fixed** allocator serves instances of one size that are never handed back to it: the types that use it recycle their own instances.

## Example

```ez
piece Scores
{
	var me.items Int[]
	var me.count Count

	init(count Count)
	{
		me.items = RAM.callocFlex(C.sizeof(Int) * count)    # Zero-filled.
		me.count = count
	}

	fini() { RAM.freeFlex(me.items) }

	func me.resize(count Count)
	{
		me.items = RAM.reallocFlex(me.items, C.sizeof(Int) * count)
		me.count = count
	}

	func me [](index Count) ref Int
	{
		if index >= me.count { fatal "Index out of bounds." }
		return me.items[index]
	}
}

init main()
{
	var scores = Scores(3)
	scores[0] = 10
	scores.resize(6)
	scores[5] = scores[0] + 5
	IO.print("`scores[5]` `RAM.addrSize`")
}
```

## Functions

| Function | Does |
|---|---|
| `RAM.allocFlex(size)` | A block of `size` bytes. The memory is not zeroed. |
| `RAM.callocFlex(size)` | A zero-filled block of `size` bytes |
| `RAM.reallocFlex(pointer, size)` | The block resized to `size` bytes. It may move. |
| `RAM.freeFlex(pointer)` | Releases a block |
| `RAM.moveFlex(items, itemSize, to, from, count)` | Moves `count` items of `itemSize` bytes from index `from` to index `to` of one array. The ranges may overlap. |
| `RAM.allocFixed(size, alignment)` | Storage of `size` bytes from the fixed allocator |
| `RAM.callocFixed(size, alignment)` | The same, zero-filled |
| `RAM.allocFlex(T)`, `RAM.callocFlex(T)` | A block for one `T`, using `T.memSize` |
| `RAM.allocFixed(T)`, `RAM.callocFixed(T)` | Storage for one `T`, using `T.memSize` and `T.memAlignment` |

Every function returns a `C.Void*`, which converts to any pointer type. The functions are found as `RAM.name` without a `using`.

## Layout constants

The compiler supplies the size and alignment, in bytes, of the target's basic C types. Each is a compile-time `Count`.

| Constants | Describe |
|---|---|
| `RAM.addrSize`, `RAM.addrAlignment` | a pointer |
| `RAM.byteSize`, `RAM.byteAlignment` | `char` |
| `RAM.shortSize`, `RAM.intSize`, `RAM.longSize`, `RAM.longLongSize` and their `...Alignment` | the C integer types |
| `RAM.floatSize`, `RAM.doubleSize`, `RAM.longDoubleSize` and their `...Alignment` | the C decimal types |
| `RAM.wideCharSize`, `RAM.wideCharAlignment` | `wchar_t` |

They are what an `@extern` declaration with a layout is written with. See [Layout](../C-Interop/Layout.md).

## Limits at a glance

- Everything here is unchecked. Reading past a block, using it after `freeFlex`, or freeing it twice is undefined, as in C.
- A block from the fixed allocator cannot be freed or resized.
- With the default fixed allocator a single request must fit in one 64 KiB region. A larger one ends the program.
- A `free { ... }` scope does not cover memory taken here. Wrap it in a type with a `fini`.
- A type that owns a block and has a `fini` cannot be copied unless it declares its own `copy`.
- For a pointer-sized block pass a pointer type: `RAM.callocFlex(C.Void*)`.

## Specification

- [Heap management and allocation: Allocators](../../Specification/Memory.md#allocators)
- [C interop and toolchain: Layout queries and `@extern` layouts](../../Specification/CInterop.md#layout-queries-and-extern-layouts)
- [Type marks and casts: Raw pointers](../../Specification/TypeMarks.md#raw-pointers-t-and-t)
- [Ownership operations: `copy`, `take` and `free`](../../Specification/Ownership.md#copy-take-and-free), for raw owners

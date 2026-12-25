---
title: Memory
description: A single heap allocation whose size is chosen at construction, with an optional trailing array.
nav_order: 2070
---

# Memory

A `memory` type is one heap allocation whose size is decided when it is constructed. Its fixed fields may be followed by one array of any length.

## Intent

A memory type is for a buffer: a header and its elements in one block, such as data waiting to be transferred to a device. It is mainly a building block for library code. Most programs want a [collection](../Library/Collections.md) and never declare one.

## Example

```ez
memory Samples
{
	var me.count Count
	var me.items[] Num          # The trailing array. It must be the last field.

	init(count Count)
	{
		var size C.Size = C.sizeof(Samples) - C.sizeof(MemoryBase) + count * C.sizeof(Num)
		me.base(size)           # Allocates. `size` is every byte after the `MemoryBase` header.
		me.count = count
		C.String.memset(me.items, 0, count * C.sizeof(Num))
	}

	func me.total() Num
	{
		var sum Num = 0
		var i Count = 0
		for i < me.count {
			sum += me.items[i]
			i += 1
		}
		return sum
	}
}

init main()
{
	var samples = Samples(4)
	samples.items[0] = 1.5
	samples.items[3] = 2.5
	IO.print("total: `samples.total()`")
}   # The allocation is released here.
```

## Limits at a glance

- The `init` calls `me.base(size)` exactly once on every path, before it touches `me`.
- Indexing the trailing array has no bounds check.
- A memory type has one owner and cannot be weakly referenced.
- It cannot declare a base or be used as one.
- It cannot be copied with `copy`.

## Specification

- [Type categories: `memory`](../../Specification/Types.md#memory)
- [Construction and finalization: Variable-Size Heap Storage (`memory`)](../../Specification/Construction.md#variable-size-heap-storage-memory)
- [Type marks and casts: Flexible array members](../../Specification/TypeMarks.md#flexible-array-members-var-meitems-t)

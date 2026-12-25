---
title: Cache
description: A collection for a changing number of items in memory that is set once.
nav_order: 7080
---

# Cache

`Cache<Item, capacity>` holds a changing number of items in room for `capacity` of them, and never more. It starts empty.

## Intent

A `Cache` is for code that must not allocate while it runs: the memory is taken once, when the cache is made. The hard limit is also a statement. Running past it is a bug, and the cache says so with a `fatal` error instead of growing quietly.

It does not keep its items in order, like a [`Some`](List.md).

## Example

```ez
init main()
{
	var recent = Cache<Int, 8>()

	for i = Int.countTo(20) {
		if recent.isFull() { recent.removeAt(0) }       # The last item moves into the gap.
		recent.add(i)
	}

	IO.print("`recent.count` `recent.first()` `recent.last()`")
}
```

## Members

A `Cache` has the members of a [`Some`](List.md), plus `isFull()`.

| Member | Does |
|---|---|
| `Cache<Item, capacity>()` | An empty cache with room for `capacity` items |
| `count` | The number of items |
| `cache[i]`, `cache[i] = item` | The item at `i`, and replacing it |
| `first()`, `last()` | The first and the last item |
| `isEmpty()`, `isFull()` | `true` when there are no items, or no room left |
| `add(item)` | Adds at the end |
| `insert(i, item)` | Adds at `i` and moves the later items up |
| `removeAt(i)` | Removes the item at `i` by moving the last item into its place |
| `removeInOrder(i)`, `removeBySwap(i)` | Removes the item at `i`, in the way the name says |
| `pop()` | Removes and returns the last item |
| `clear()` | Removes every item |
| `each()` | Iterates the items. The loop variable is the item itself. |

## Limits at a glance

- Adding to a full cache is a `fatal` error. Test `isFull()` first when that can happen.
- An index past the end, and `first()`, `last()` or `pop()` on an empty cache, are `fatal` errors.
- The capacity is a literal, written in the type: `Cache<Int, 8>`.
- `removeAt` changes the order of the items.

## Specification

- [Type categories: Type aliases and generic parameters](../../Specification/Types.md#type-aliases-and-generic-parameters), for the value parameter `capacity`
- [Expressions and operators: Index operator](../../Specification/Expressions.md#index-operator)

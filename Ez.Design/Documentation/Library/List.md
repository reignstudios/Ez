---
title: List, Some and Many
description: The three growable arrays of the Ez library, which share one interface and differ in removal and memory.
nav_order: 7060
---

# List, Some and Many

`List<Item>`, `Some<Item>` and `Many<Item>` are growable arrays with the same members. They differ in what removal does to the order and in how memory is held.

| | `List` | `Some` | `Many` |
|---|---|---|---|
| Meant for | items in order | a few items | a large number of items |
| `removeAt(i)` | moves the later items down: order kept | moves the last item into the gap | moves the last item into the gap |
| Spare memory | yes | never | yes |
| Growth | doubles, from 4 | by one item at a time | doubles, from 64 |
| `init(capacity)`, `reserve(capacity)` | yes | no | yes |

## Intent

The name states how the items are used. A `List` promises order. A `Some` promises that there are only a few, and in return holds exactly the memory its items need: every `add` and removal reallocates, which is fine for a handful and wrong for a loop that adds thousands. A `Many` expects a crowd and starts with room for 64.

Since the interface is the same, changing your mind is a one-word edit.

## Example

```ez
init main()
{
	var ints = List<Int>()

	ints.add(1)
	ints.add(2)
	ints.add(4)
	ints.insert(2, 3)       # 1, 2, 3, 4

	ints[0] = 10            # 10, 2, 3, 4
	ints.removeAt(1)        # 10, 3, 4

	for value = ints.each() { value[] = value * 2 }     # 20, 6, 8

	var last = ints.pop()   # 8
	if !ints.isEmpty() { IO.print("`ints.first()` `ints.last()` `last` `ints.count`") }

	var few = Some<Text>()
	few.add("a")
	few.add("b")
	few.add("c")
	few.removeAt(0)         # c, b: the last item moved into the gap.

	var crowd = Many<Int>(1000)     # Empty, with room for 1000 items.
	crowd.add(7)
}
```

## Members

| Member | Does |
|---|---|
| `List<Item>()` | An empty collection. Nothing is allocated until the first `add`. |
| `List<Item>(capacity)` | Empty, with room for `capacity` items. `List` and `Many` only. |
| `count` | The number of items |
| `capacity` | The room for items. `List` and `Many` only. |
| `list[i]` | The item at `i` |
| `list[i] = item` | Replaces the item at `i` and destroys the old one |
| `first()`, `last()` | The first and the last item |
| `isEmpty()` | `true` when there are no items |
| `add(item)` | Adds at the end |
| `insert(i, item)` | Adds at `i` and moves the later items up |
| `removeAt(i)` | Removes the item at `i`, in the way of the type |
| `removeInOrder(i)` | Removes the item at `i` and keeps the order, on all three |
| `removeBySwap(i)` | Removes the item at `i` by moving the last item into its place, on all three |
| `indexOf(item)` | The index of the first item equal to `item`, or `count` when there is none. Needs an item that compares with `==`. |
| `contains(item)` | `true` when an item equal to `item` is there. Same need. |
| `remove(item)` | Removes the first item equal to `item`, as `removeAt` does, and says whether there was one. Same need. |
| `pop()` | Removes and returns the last item |
| `clear()` | Removes every item. `List` and `Many` keep the memory; `Some` releases it. |
| `reserve(capacity)` | Makes room for at least `capacity` items. `List` and `Many` only. |
| `each()` | Iterates the items. The loop variable is the item itself. |

## Limits at a glance

- No constructor creates items. `List<Int>(100)` is empty.
- An index past the end, and `first()`, `last()` or `pop()` on an empty collection, are `fatal` errors.
- `insert(i, item)` accepts `i == count`, which adds at the end.
- The memory given by `init(capacity)` and `reserve` is not zeroed.
- A `Some` reallocates on every `add` and every removal.
- See [Collections](Collections.md) for what all collections share.

## Specification

- [Expressions and operators: Index operator](../../Specification/Expressions.md#index-operator), for `list[i]` and `list[i] = item`
- [Bindings: `ref`](../../Specification/Bindings.md#ref), for a `ref` to an item and collection growth

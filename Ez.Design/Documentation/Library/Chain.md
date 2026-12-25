---
title: Chain
description: A doubly linked collection that adds and removes items at both ends.
nav_order: 7100
---

# Chain

`Chain<Item>` is a doubly linked list. Items are added and removed at both ends, and it iterates in either direction.

## Intent

A chain is the queue of the library: add at one end, take from the other. Like a [`Stack`](Stack.md) it gives each item its own link, so nothing moves when the chain grows. Each link owns the link after it and refers weakly to the one before, which is how a two-way structure gets by with one owner per item.

## Example

```ez
init main()
{
	var queue = Chain<Int>()
	queue.addLast(1)
	queue.addLast(2)
	queue.addFirst(0)       # 0, 1, 2

	var first = queue.removeFirst()     # 0
	IO.print("`first` `queue.first()` `queue.last()` `queue.count`")    # 0 1 2 2

	for value = queue.each() { IO.print(value) }            # 1, 2
	for value = queue.eachReverse() { IO.print(value) }     # 2, 1

	var last = queue.removeLast()       # 2
	IO.print(last)
}
```

## Members

| Member | Does |
|---|---|
| `Chain<Item>()` | An empty chain |
| `count` | The number of items |
| `isEmpty()` | `true` when there are no items |
| `add(item)`, `addLast(item)` | Adds the item at the end |
| `addFirst(item)` | Adds the item at the start |
| `removeFirst()`, `removeLast()` | Removes and returns the item at that end |
| `first()`, `last()` | The item at that end, which stays in the chain |
| `clear()` | Removes every item |
| `each()`, `eachReverse()` | Iterates from first to last, or from last to first. The loop variable is the item itself. |

## Limits at a glance

- `removeFirst()`, `removeLast()`, `first()` and `last()` on an empty chain are `fatal` errors.
- A chain has no index operator and no way to add or remove in the middle.
- Every add allocates one link.

## Specification

- [Type marks and casts: Weak: `T!`](../../Specification/TypeMarks.md#weak-t), for the backward links
- [Ownership operations: `copy`, `take` and `free`](../../Specification/Ownership.md#copy-take-and-free), for the consuming `take`

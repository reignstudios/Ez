---
title: Stack
description: A singly linked collection that adds and removes items at the top.
nav_order: 7090
---

# Stack

`Stack<Item>` is a singly linked list. Items are added to and removed from the top.

## Intent

A stack is for last-in, first-out work: an undo history, a list of things still to visit. Each item has its own link, so pushing never moves the other items and never needs one large block of memory.

## Example

```ez
init main()
{
	var undo = Stack<Int>()
	undo.push(1)
	undo.push(2)
	undo.push(3)

	var top = undo.pop()            # 3
	IO.print("`top` `undo.peek()` `undo.count`")     # 3 2 2

	for step = undo.each() { IO.print(step) }       # 2, 1: from the top down.

	undo.clear()
	if undo.isEmpty() { IO.print("empty") }
}
```

## Members

| Member | Does |
|---|---|
| `Stack<Item>()` | An empty stack |
| `count` | The number of items |
| `isEmpty()` | `true` when there are no items |
| `push(item)` | Adds the item on top |
| `pop()` | Removes and returns the top item |
| `peek()` | The top item, which stays on the stack |
| `clear()` | Removes every item |
| `each()` | Iterates from the top down. The loop variable is the item itself. |

## Limits at a glance

- `pop()` and `peek()` on an empty stack are `fatal` errors.
- A stack has no index operator. Only the top is reached directly.
- Every `push` allocates one link.

## Specification

- [Ownership operations: `copy`, `take` and `free`](../../Specification/Ownership.md#copy-take-and-free), for the consuming `take` that `pop` is built on

---
title: Array
description: A collection with a set number of items, all present from the start.
nav_order: 7070
---

# Array

`Array<Item, count>` holds a set number of items. The count is part of the type, and every item exists from the start as zeroed storage.

## Intent

Use an `Array` when the number of items is a fact of the design: the cells of a board, the slots of a table. The count is a compile-time value, so nothing stores it and an index is checked against a constant.

## Example

```ez
init main()
{
	var grid = Array<Int, 64>()
	grid[10] = 5
	grid[11] = grid[10] + 1

	var total = 0
	for cell = grid.each() { total += cell }
	IO.print(total)         # 11
}
```

## Members

| Member | Does |
|---|---|
| `Array<Item, count>()` | `count` zeroed items |
| `array[i]` | The item at `i` |
| `array[i] = item` | Replaces the item at `i` and destroys the old one |
| `each()` | Iterates the items. The loop variable is the item itself. |

## Limits at a glance

- An item starts as zeroed storage and is never constructed, so the item type must be valid that way: a number, a `Bool`, an optional (`Thing?`), a weak reference or a pointer. Any other item type is a compile error. This is the constraint `Zeroable`.
- An index past the end is a `fatal` error.
- The count is a literal, written in the type: `Array<Int, 64>`.
- There is no `count` member. The count is the one you wrote.
- The items are allocated once, on the heap, when the array is made.

## Specification

- [Type categories: Type aliases and generic parameters](../../Specification/Types.md#type-aliases-and-generic-parameters), for the value parameter `count`
- [Expressions and operators: Index operator](../../Specification/Expressions.md#index-operator)

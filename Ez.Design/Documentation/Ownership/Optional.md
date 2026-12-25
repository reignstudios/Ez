---
title: Optional
description: The ? mark - a value that may be nil and must be checked before it is used.
nav_order: 3100
---

# Optional

A type followed by `?` may be `nil`. An optional value must be checked before it is used.

## Intent

"There may be nothing here" is part of the type, so the compiler can insist on the check. A type without the mark always has a value, and needs none.

The mark works with owning and with borrowing: `var me.next Node?` is a field that may own a node, and `ref found Node?` is a borrow that may refer to none.

## Example

```ez
object Node
{
	var me.value Int
	var me.next Node?

	init(value Int)
	{
		me.value = value
		me.next = nil
	}
}

func find(node Node, value Int) ref Node?
{
	if node.value == value { return node }
	return nil
}

init main()
{
	var head = Node(1)
	head.next = Node(2)

	if head.next != nil { IO.print("next: `head.next.value`") }

	ref found = find(head, 5)
	if !found { IO.print("not found") }

	var later Node? = nil
	later = Node(3)
	if later { IO.print("later: `later.value`") }
}
```

## Limits at a glance

- Using an optional value without a check is a compile error.
- The mark is for the heap types: `object`, `memory`, `error` and `entity`. These can be optional as a field, local, global, parameter or return.
- A type stored inline (`piece`, `tuple`, `aspect`, `struct`, `enum`, `union`) can be optional only as a `ref` local or `ref` parameter: `ref point Point?`. A `var` of such a type is never `nil`, and a field of one cannot be optional.
- `nil` given to a type without the mark is an error. A raw pointer may hold `nil` without it.

`??` supplies a value when an optional one is `nil`. See [Fallbacks](../Errors/Fallbacks.md).

## Specification

- [Type marks and casts: Optional: `T?`](../../Specification/TypeMarks.md#optional-t)
- [Control flow: Conditions](../../Specification/ControlFlow.md#conditions), for what a check is
- [Ownership operations: `copy`, `take` and `free`](../../Specification/Ownership.md#copy-take-and-free), for taking an optional field

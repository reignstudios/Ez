---
title: Conditions
description: Branching with if and else, combining conditions, and testing optional values.
nav_order: 1080
---

# Conditions

`if` runs a block when its condition holds. `else` followed by a condition tests the next one, and a bare `else` takes what is left.

## Intent

A condition asks one question: is this valid? For a `Bool` that means `true`. For an optional value it means "not `nil`", and for a weak reference it means "the target is still alive". The same test is used everywhere, so `if item` reads the same for all three.

## Example

```ez
object Item
{
	var me.id Int
	init(id Int) { me.id = id }
}

func describe(count Int, item Item?)
{
	if count > 3 { IO.print("many") }
	else count > 1 { IO.print("a few") }      # "else if" is written without `if`.
	else { IO.print("one or none") }

	if item and count != 0 { IO.print("item `item.id`") }
	if !item or count == 0 { IO.print("nothing to show") }
}

init main()
{
	var item = Item(7)
	describe(2, item)
	describe(0, nil)
}
```

## Limits at a glance

- A condition is not wrapped in parentheses.
- A plain number is not a condition: `if count` is an error, `if count != 0` is not.
- At most one branch of an `if` and its `else` parts runs.
- The right side of `and` and `or` is evaluated only when it is needed.
- A block handler such as `!? { ... }` inside a condition must be parenthesized. See [Fail](../Errors/Fail.md).

## Specification

- [Control flow: `if` and `else`](../../Specification/ControlFlow.md#if-and-else)
- [Control flow: Conditions](../../Specification/ControlFlow.md#conditions)
- [Expressions and operators: Operators](../../Specification/Expressions.md#operators), for `and`, `or` and `!`

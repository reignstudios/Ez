---
title: Iterators
description: Writing an iterator with iter and yield, and letting a loop change the items it visits.
nav_order: 1100
---

# Iterators

`iter` declares an iterator: a body that hands values to a `for` loop, one `yield` at a time.

## Intent

An iterator keeps the "how to walk this" in one place, beside the data, while each loop keeps its own body. The compiler expands the iterator where it is used, so a loop over an iterator costs the same as the loop written out by hand.

## Example

```ez
iter evens(max Int) Int
{
	var n = 0
	for n < max {
		yield n
		n += 2
	}
}

struct Range
{
	var me.first Int
	var me.last Int

	init(first Int, last Int) { me.first = first  me.last = last }

	iter me.each() Int                  # A member iterator.
	{
		for i = Int.countFrom(me.first, me.last + 1) { yield i }
	}
}

init main()
{
	for n = evens(6) { IO.print(n) }            # 0, 2, 4

	var range = Range(1, 3)
	for n = range.each() { IO.print(n) }        # 1, 2, 3

	var scores = List<Int>()
	scores.add(1)
	scores.add(2)
	for score = scores.each() { score[] = score * 10 }   # `each` yields `ref`: this writes the item.
}
```

## Limits at a glance

- An iterator is used only as `for name = iterator(...)`. It cannot be called like a function.
- `yield` is valid only inside an `iter` body.
- With a `ref` yield type the loop variable is the item itself. Otherwise it is a copy.
- An iterator cannot use itself, directly or through another iterator.
- An `iter` body must not `fail` or `fault`. See [Totality](../Errors/Totality.md).

## Specification

- [Control flow: Inline iterators](../../Specification/ControlFlow.md#inline-iterators)
- [Bindings: Assignment](../../Specification/Bindings.md#assignment), for `score[]`

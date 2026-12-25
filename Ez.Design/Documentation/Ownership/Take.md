---
title: Take
description: Moving ownership with take, where it is implied, and the take that consumes its source.
nav_order: 3060
---

# Take

`take` moves ownership out of a name or a field and into something else: another owner, an `in` argument or an `out` result.

## Intent

A move is the cheap way to pass a value on, and `take` is the word that shows it. After `take apple` the name `apple` is finished, and the compiler holds you to that at no run-time cost.

Where the source is already marked as travelling (an `out` local or an `in` parameter) the word may be left out, since the marking has said it. Where the source is an optional field, the field is left `nil`, so nothing has two owners.

## Example

```ez
object Item
{
	var me.id Int
	init(id Int) { me.id = id }
}

object Holder
{
	var me.item Item?
	init() { me.item = nil }
	func me.put(in item Item) { me.item = item }    # Implied take of an `in` parameter.
}

object Pair
{
	var me.first Item
	var me.second Item
	init() { me.first = Item(1)  me.second = Item(2) }
}

init main()
{
	out item = Item(7)
	var holder = Holder()
	holder.put(take item)           # `item` cannot be used from here on.

	var back = take holder.item     # An optional field: `holder.item` is `nil` now.
	var again = holder.item         # The same move, implied. `again` is `nil`.

	var pair = Pair()
	var first = take pair.first     # A consuming take: `pair` is destroyed, `first` survives.
	if back and !again { IO.print("`back.id` `first.id`") }
}
```

## Limits at a glance

- `take` works on an `out` local, an `in` parameter and an optional (`?`) owning field. A `var` local, a borrowed parameter and a weak field cannot be taken.
- A name that was taken cannot be read again until it is assigned. This includes a `take` on only one branch or inside a loop.
- A *consuming take* moves a non-optional field out of a `var` local of an `object` type and destroys the rest of the instance at once. The type must have no `fini`, and the local is finished.
- A consumed instance is destroyed immediately, even inside a [`free { }` scope](FreeScopes.md).
- `take items[i]` on a raw array moves the value out and leaves the slot as it was. Nothing tracks the slot.

## Specification

- [Ownership operations: `copy`, `take` and `free`](../../Specification/Ownership.md#copy-take-and-free), under `take`
- [Bindings: `var`](../../Specification/Bindings.md#var), for where a take is implied on assignment
- [Bindings: `ref`](../../Specification/Bindings.md#ref), for a `ref` to an owner that is moved

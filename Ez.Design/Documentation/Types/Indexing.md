---
title: Indexing
description: Declaring what value[index] means for a type, with the index operator and the index setter.
nav_order: 2210
---

# Indexing

A type says what `value[index]` means by declaring a function named `[]`. A second function, `[]=`, can take over `value[index] = item`.

## Intent

The index operator is the checked way to reach an element. Indexing a raw array is never checked, so a type that wraps one puts the bounds check in its `[]` and every user gets it. The library collections work this way: `list[i]` past the end stops the program instead of reading memory it should not.

The setter exists for types that own their items. Replacing an item has to destroy the old one, and a plain store through a reference cannot do that.

## Example

```ez
piece Scores
{
	var me.items Int[]
	var me.count Count

	init(count Count)
	{
		me.items = RAM.callocFlex(C.sizeof(Int) * count)
		me.count = count
	}

	fini() { RAM.freeFlex(me.items) }

	func me [](index Count) ref Int         # `ref`: hands out the element itself.
	{
		if index >= me.count { fatal "Index out of bounds." }
		return me.items[index]
	}
}

init main()
{
	var scores = Scores(3)

	scores[0] = 10                  # Stores through the `ref` result.
	scores[1] = scores[0] + 5
	scores[1] += 1

	var i Int = 2
	scores[Count::i] = 7            # An index is a `Count`.

	ref first = scores[0]
	IO.print("`first` `scores[1]` `scores[2]`")
}
```

## Limits at a glance

- `[]` takes exactly one `Count` and must declare a return type. A signed index needs `Count::value`.
- A type declares at most one `[]` and at most one `[]=`.
- With a `ref` result the expression is the element, so it can be assigned and borrowed. With a plain result it is a temporary.
- A new owner cannot be stored through `[]` (`objects[0] = Obj(1)`). A type that owns its items declares `[]=` for that.
- Reads and compound assignments (`value[i] += 1`) always use `[]`, never the setter.
- A `ref` to an element does not survive the collection growing. See [Ref](../Ownership/Ref.md).

## Specification

- [Expressions and operators: Index operator](../../Specification/Expressions.md#index-operator)
- [Type marks and casts: Pointer kinds](../../Specification/TypeMarks.md#pointer-kinds), for indexing a raw array
- [Bindings: `ref`](../../Specification/Bindings.md#ref), for borrows of an element

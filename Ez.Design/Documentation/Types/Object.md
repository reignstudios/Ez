---
title: Object
description: A heap instance with exactly one owner, which other code can refer to weakly.
nav_order: 2040
---

# Object

An `object` lives on the heap and has exactly one owner. It is destroyed when that owner goes away.

## Intent

An object is for something with identity: one particular account, node or window that other parts of the program need to point at. It is the category that supports [weak references](../Ownership/Weak.md), so it is the one to choose when a link must be able to outlive, and detect the loss of, what it points at.

If nothing needs to point at the value weakly, a [`piece`](Piece.md) holds the same fields without an allocation.

## Example

```ez
object Animal
{
	var me.name Text
	var me.age Num
	ref me.friend Animal!

	init(name Text, age Num)
	{
		me.name = name
		me.age = age
		me.friend = nil
	}

	func me.greet()
	{
		IO.print("Hello, I am `me.name`.")
		if me.friend { IO.print("My friend is `me.friend.name`.") }
	}
}

func introduce(animal Animal) { animal.greet() }    # Borrowed, not copied or moved.

init main()
{
	var cat = Animal("Mittens", 6)
	var dog = Animal("Rex", 3)
	cat.friend = dog

	introduce(cat)
}   # `cat` and `dog` are destroyed here.
```

## Limits at a glance

- A parameter of an object type borrows. Moving one into a function takes `in`, and returning a new one takes `out`. See [In and out](../Ownership/InAndOut.md).
- A new object must go straight into an owner. See [Fresh owners](../Ownership/FreshOwners.md).
- `var b = a` on two objects is an error: write `copy a`, or borrow with `ref`.
- An object cannot own itself through a plain field. Break the cycle with `?`, `!` or `*`.
- Destroyed instances are recycled by the next allocation of the same type.

## Specification

- [Type categories: `object`](../../Specification/Types.md#object)
- [Type categories: Type recursion](../../Specification/Types.md#type-recursion)
- [Heap management and allocation](../../Specification/Memory.md), for headers, pooling and weak-reference generations

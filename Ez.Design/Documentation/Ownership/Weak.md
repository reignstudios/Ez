---
title: Weak
description: The ! mark - a reference that does not own its target and can tell when the target is gone.
nav_order: 3110
---

# Weak

A weak reference, written `ref name Type!`, points at an object or an entity without owning it. When the target is destroyed, the reference reads as `nil`.

## Intent

A plain `ref` cannot be kept in a field, because nothing would stop it outliving its target. A weak reference can: it remembers which instance it was aimed at, and a check tells whether that instance is still alive. Use it for the links that would otherwise make two values own each other, such as a friend, a parent or a target.

## Example

```ez
object Person
{
	var me.name Text
	ref me.friend Person!

	init(name Text)
	{
		me.name = name
		me.friend = nil
	}

	func me.befriend(other Person) { me.friend = other }

	func me.describe()
	{
		if me.friend != nil { IO.print("`me.name` is friends with `me.friend.name`") }
		else { IO.print("`me.name` has no friend") }
	}
}

init main()
{
	var bob = Person("Bob")
	out ann = Person("Ann")

	bob.befriend(ann)
	bob.describe()          # Bob is friends with Ann

	free ann
	bob.describe()          # Bob has no friend
}
```

## Limits at a glance

- Only an `object` or an `entity` can be referred to weakly. A `memory`, an `error` and the inline types cannot.
- A weak name is declared with `ref`, never `var`. It never owns.
- It must be checked before use, like an optional value. The check also fails when the target has been destroyed.
- A check lasts until something the reference may point at is destroyed. Clearing a list of names does not end a checked camera.
- A weak reference is two words, the address and a generation number, and each check compares the number.
- In a generic type the mark may arrive through the type argument: `List<Node!>` is a list of weak references.

## Specification

- [Type marks and casts: Weak: `T!`](../../Specification/TypeMarks.md#weak-t)
- [Heap management and allocation: Heap roots and headers](../../Specification/Memory.md#heap-roots-and-headers), for the generation number
- [Bindings: `ref`](../../Specification/Bindings.md#ref)
- [Bindings: What a `free` ends](../../Specification/Bindings.md#what-a-free-ends), for how long a check lasts

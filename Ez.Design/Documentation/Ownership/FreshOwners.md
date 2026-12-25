---
title: Fresh owners
description: A newly made owner must go straight to something that owns it - Ez makes no hidden temporaries.
nav_order: 3050
---

# Fresh owners

A constructor of an owning type and a call with an `out` result each produce a *fresh owner*: a value that nothing owns yet. It must go directly to something that will own it.

## Intent

Every owner has a name, so every cost is in view. The compiler never invents a hidden variable to hold an owner for the length of an expression, because that variable would decide when something is destroyed without appearing in the source. If a new value is needed only briefly, give it a `var` and the scope shows its lifetime.

`Text` is the one exception: a new text may be used in place, because joining and passing texts would be unreadable otherwise.

## Example

```ez
object Part
{
	var me.id Int
	init(id Int) { me.id = id }
	func me.get() Int { return me.id }
}

func make(id Int) out Part { return Part(id) }
func peek(part Part) Int { return part.id }
func keep(in part Part) { free part }

init main()
{
	var part = make(1)          # To a `var`: fine.
	keep(Part(2))               # To an `in` parameter: fine.

	var temporary = Part(3)     # Borrowing a new value takes a name first.
	var id = peek(temporary) + part.get()

	# peek(Part(4))             Error: a borrowing parameter would not destroy it.
	# Part(5).get()             Error: a new owner cannot be a receiver.
	# make(6)                   Error: the result is discarded.

	IO.print("Parts: " + id)    # The exception: a new `Text` is lent to the call.
}
```

## Limits at a glance

- A fresh owner goes to a `var` or `out` name (local, field or global), an `in` argument, an `out` result, or `fault`.
- It cannot be discarded, bound to a `ref`, passed to a borrowing parameter, used as a receiver, or returned from a function without an `out` result.
- The owning types are `object`, `memory`, `error`, `piece` and `tuple`. A `struct` is a plain value and has no such rule.
- An `entity` constructor is exempt: the ECS owns the entity, and the result is a borrow.
- A new `Text` can be an operand, an argument to a function that only reads it, or the value of a `ref`. It still cannot be a receiver.

## Specification

- [Bindings: Fresh owners](../../Specification/Bindings.md#fresh-owners)
- [Type categories: `Text`](../../Specification/Types.md#text), "New text held by the compiler"

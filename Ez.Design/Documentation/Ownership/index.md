---
title: Overview
description: The ownership model of Ez on one page - one owner per value, borrows, moves and what keeps them safe.
nav_order: 3000
---

# Ownership

Ez has no garbage collector and no manual `malloc` and `free` pairs. Every value that needs cleanup has exactly one owner, and it is destroyed when that owner goes away. The keyword a name is declared with says what the name does with its value.

| Keyword | The name | Cleanup |
|---|---|---|
| `var` | owns the value | automatic, at every exit of the scope |
| `ref` | borrows the value | never |
| `out` | owns the value and must hand it on | explicit: `take` it or `free` it |
| `in` | is a parameter that receives ownership | explicit, like `out` |
| `def` | is a compile-time [constant](../Basics/Constants.md) | nothing to clean up |

## Intent

Ownership is written down where it happens. A `var` is the common case and cleans up after itself. A value that travels is declared `out`, received with `in` and moved with `take`, so every step of the journey can be read in the source. A value that is only looked at is borrowed, and a borrow costs nothing at run time.

Ez has no borrow checker with lifetime annotations. In its place are a few local rules and two run-time tools:

- The compiler refuses the borrows it can see going wrong: returning a borrow of a local, directly or through a call or a `tuple`, using a `ref` after its owner was moved or freed, using a `ref` to a list item after the list may have grown, in the function itself or in one it calls.
- A [`free { }` scope](FreeScopes.md) keeps every heap instance lost inside it alive until the scope ends, so a borrow taken inside it stays safe there.
- A [weak reference](Weak.md) can outlive its target, and tells when the target is gone.

## Example

```ez
object Fruit
{
	var me.kind Text
	init(kind Text) { me.kind = kind }
}

object Basket
{
	var me.fruit Fruit?

	init() { me.fruit = nil }

	func me.put(in fruit Fruit) { me.fruit = take fruit }   # Receives ownership.
}

func describe(fruit Fruit) { IO.print(fruit.kind) }         # Borrows.

init main()
{
	var basket = Basket()           # Owned here, destroyed at the end of `init`.
	out apple = Fruit("apple")      # Owned here, and must be handed on.

	describe(apple)                 # A borrow: nothing moves.
	ref same = apple                # Another borrow.
	describe(same)

	basket.put(take apple)          # The basket owns the apple now.
}
```

## The pages

| Page | What it covers |
|---|---|
| [Var](Var.md) | The owning binding and its automatic cleanup |
| [Ref](Ref.md) | Borrowing, re-aiming, and `r[]` |
| [In and out](InAndOut.md) | Ownership that moves between functions |
| [Assignment](Assignment.md) | What `=` does for each kind of left side |
| [Fresh owners](FreshOwners.md) | Why a new owner must land in an owner |
| [Take](Take.md) | Moving ownership |
| [Copy](Copy.md) | Duplicating a value |
| [Strict](Strict.md) | `Strict` and `Relax`: a module that writes every copy and move |
| [Free](Free.md) | Destroying a value explicitly |
| [Free scopes](FreeScopes.md) | `free { }`: releasing in batches |
| [Optional](Optional.md) | `T?`, a value that may be `nil` |
| [Weak](Weak.md) | `T!`, a reference that does not keep its target alive |
| [Const](Const.md) | `const`, content that cannot be changed through a name |

## Limits at a glance

- The checks on borrows are local to one function. A borrow that goes wrong through a call is not always seen.
- Which bindings a type may use depends on its category. A `struct` is copied and is never `in` or `out`; an `entity` is only ever borrowed. See [Types](../Types/index.md).
- A field is declared with `var`, or with `ref` when it is a weak reference. Only a `tuple` has `out` and plain `ref` fields.
- Raw pointers (`T*`, `T[]`) are outside the model. See [Pointers](../C-Interop/Pointers.md).

## Specification

- [Bindings, parameters and returns](../../Specification/Bindings.md)
- [Ownership operations](../../Specification/Ownership.md)
- [Type marks and casts](../../Specification/TypeMarks.md), for `T?`, `T!` and `const`
- [Heap management and allocation](../../Specification/Memory.md), for what happens at run time

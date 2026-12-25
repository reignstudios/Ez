---
title: Collections
description: The collection types of the Ez library and how to choose between them.
nav_order: 7050
---

# Collections

The library has seven collection types. Each one declares an intent, so the type you pick tells the reader how the items are used.

| Type | Use it for | Order kept on removal | Memory |
|---|---|---|---|
| [`List<Item>`](List.md) | Items whose order matters | yes | grows by doubling |
| [`Some<Item>`](List.md) | A few items | no | exactly what the items need |
| [`Many<Item>`](List.md) | A large number of items | no | grows by doubling, starting large |
| [`Array<Item, count>`](Array.md) | A set number of items | | set once |
| [`Cache<Item, capacity>`](Cache.md) | A changing number of items with a hard limit | no | set once |
| [`Stack<Item>`](Stack.md) | Adding and removing at one end | | one link per item |
| [`Chain<Item>`](Chain.md) | Adding and removing at both ends | | one link per item |

## Intent

A collection type is a statement about use, not only a data structure. `Some<Enemy>` says "there are never many of these", `Cache<Event, 64>` says "this can never grow past 64", and a reader learns that from the declaration.

`List`, `Some` and `Many` share one interface for the same reason: start with the type that states your intent, and swap the name later to compare behavior and speed without touching the rest of the code.

## How to choose

- The order of the items matters: `List`.
- The order does not matter: `Some` for a handful, `Many` for a lot.
- The number of items is fixed: `Array`.
- The number changes and has a hard upper limit: `Cache`. It never allocates after it is made.
- Items come and go at one end: `Stack`. At both ends: `Chain`.

## Example

```ez
object Enemy
{
	var me.health Int
	init(health Int) { me.health = health }
}

init main()
{
	var enemies = Many<Enemy>()
	enemies.add(Enemy(100))             # The collection owns the enemy.
	enemies.add(Enemy(50))

	enemies[0].health -= 10
	enemies[1] = Enemy(75)              # The enemy that was there is destroyed.

	var last = enemies.pop()            # `last` owns this enemy now.
	enemies.removeAt(0)                 # This one is destroyed.

	IO.print("`last.health` `enemies.count`")
}   # Whatever is still in `enemies` is destroyed with it.
```

## What all collections share

- **A collection owns its items.** When the collection goes away, so do the items in it. Pass a new object straight to `add`, and use `pop` or a `remove` function to take one back out.
- **Indexing is checked.** `items[i]` past the end stops the program with a `fatal` error.
- **An index is a `Count`.** Convert a signed integer first: `items[Count::i]`.
- **`each()` gives the item itself.** The loop variable is a reference, so `item[] = value` changes the collection.
- **`count` can be read and not assigned.** Only the collection's own functions change it. See [Access](../Modules/Access.md).

## Limits at a glance

- A collection cannot be copied with `copy`. It owns raw memory and has no `copy` of its own yet.
- There is no `remove(item)` or `contains(item)` yet.
- A `ref` to an item (`ref first = items[0]`) does not survive the collection growing. The compiler refuses a use after `add` in the same function; it does not see through a call. See [Ref](../Ownership/Ref.md).
- A `tuple` cannot be the item type.

## Specification

The collections are library code and have no section of their own. The language rules they rely on:

- [Expressions and operators: Index operator](../../Specification/Expressions.md#index-operator)
- [Bindings: `ref`](../../Specification/Bindings.md#ref), for borrows of items
- [Ownership operations: `copy`, `take` and `free`](../../Specification/Ownership.md#copy-take-and-free), for raw owners
- [Bindings: Function parameters and return bindings](../../Specification/Bindings.md#function-parameters-and-return-bindings), for `in item Item` and `out Item`

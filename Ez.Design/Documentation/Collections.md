---
title: Collections
description: The collection types of the Ez library and how to choose between them.
nav_order: 8
---

# Collections

The Ez library has seven collection types. Each one declares an intent, so the type you pick tells the reader how the items are used.

| Type | Use it for | Order kept on removal | Memory |
|---|---|---|---|
| `List<Item>` | Items whose order matters | yes | grows by doubling |
| `Some<Item>` | A few items | no | exactly what the items need |
| `Many<Item>` | A large number of items | no | grows by doubling, starting large |
| `Array<Item, count>` | A set number of items | | set once |
| `Cache<Item, capacity>` | A changing number of items with a hard limit | no | set once |
| `Stack<Item>` | Adding and removing at one end | | one link per item |
| `Chain<Item>` | Adding and removing at both ends | | one link per item |

A collection owns its items. When the collection goes away, so do the items in it.

## List, Some and Many

These three share one interface. You can swap the type name to compare behavior and performance without touching the rest of the code.

```ez
init()
{
	var ints = List<Int>()

	ints.add(1)
	ints.add(2)
	ints.add(4)
	ints.insert(2, 3) # 1, 2, 3, 4

	ints[0] = 10      # 10, 2, 3, 4
	ints.removeAt(1)  # 10, 3, 4

	for value = ints.each() { IO.printf("%i\n", value) }
}
```

`list[i]` is checked. An index past the end stops the program with a `fatal` error instead of reading memory it should not.

| Member | Does |
|---|---|
| `count` | The number of items |
| `list[i]` | The item at `i` |
| `list[i] = item` | Replaces the item at `i` and destroys the old one |
| `first()`, `last()` | The first and the last item |
| `isEmpty()` | `true` when there are no items |
| `add(item)` | Adds at the end |
| `insert(i, item)` | Adds at `i` and moves the later items up |
| `removeAt(i)` | Removes the item at `i` |
| `pop()` | Removes and returns the last item |
| `clear()` | Removes every item |
| `each()` | Iterates the items. The loop variable is the item itself, so changing it changes the collection |

The difference between the three is what `removeAt` does and how memory is held:

- A `List` moves the later items down by one, so the order stays the same.
- A `Some` and a `Many` move the last item into the gap. That is faster, and the order changes.
- A `Some` never holds spare memory. A `List` and a `Many` keep room to grow, and `reserve(capacity)` asks for it up front.
- All three start empty. `List<Int>(100)` and `Many<Int>(100)` start empty too, with room for 100 items already allocated. No constructor creates items for you.

When you need one behavior regardless of the type, say so: `removeInOrder(i)` and `removeBySwap(i)` exist on all three.

## Owned items

A collection of objects owns them. Pass a new object straight to `add`, and use `pop` to take one back out.

```ez
object Enemy
{
	var me.health Int
	init(health Int) { me.health = health }
}

init()
{
	var enemies = Many<Enemy>()
	enemies.add(Enemy(100))
	enemies.add(Enemy(50))

	enemies[0].health -= 10

	var last = enemies.pop() # `last` owns the enemy now.
	enemies.removeAt(0)      # This enemy is destroyed.
}
```

To replace an object in place, assign to its index. The object that was there is destroyed.

```ez
enemies[0] = Enemy(75)
```

## Array and Cache

An `Array` has a set number of items. They all exist from the start, zeroed.

`Array` is unsafe for now. An item starts as zeroed memory and is never constructed, so use it only with numeric items and optional (`T?`) items. The compiler does not check this yet.

```ez
var grid = Array<Int, 64>()
grid[10] = 5
```

A `Cache` has room for a set number of items and starts empty. Adding to a full cache is a `fatal` error, so test `isFull()` when that can happen.

```ez
var recent = Cache<Int, 8>()
if !recent.isFull() { recent.add(42) }
```

A `Cache` has the same members as a `Some`, plus `isFull()`.

## Stack and Chain

A `Stack` adds and removes at the top.

```ez
var undo = Stack<Int>()
undo.push(1)
undo.push(2)

var top = undo.pop() # 2
var next = undo.peek() # 1, still on the stack
```

A `Chain` adds and removes at both ends, and iterates in either direction.

```ez
var queue = Chain<Int>()
queue.addLast(1)
queue.addLast(2)
queue.addFirst(0)

var first = queue.removeFirst() # 0
for value = queue.eachReverse() { IO.printf("%i\n", value) } # 2, 1
```

| Type | Members |
|---|---|
| `Stack` | `count`, `isEmpty()`, `push(item)`, `pop()`, `peek()`, `clear()`, `each()` |
| `Chain` | `count`, `isEmpty()`, `add(item)`, `addFirst(item)`, `addLast(item)`, `removeFirst()`, `removeLast()`, `first()`, `last()`, `clear()`, `each()`, `eachReverse()` |

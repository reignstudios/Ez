---
title: Ownership
description: How Ez manages memory with owners, borrows and weak references.
nav_order: 5
---

# Ownership

Ez has no garbage collector and no manual `malloc`/`free` pairs. Instead, every heap value has exactly one owner, and it is destroyed when that owner goes away. The keyword you declare a name with says what that name does with the value.

| Keyword | Meaning |
|---|---|
| `var` | Owns the value. Destroys it automatically at the end of the scope. |
| `ref` | Borrows the value. Never owns it and never destroys it. |
| `out` | Owns the value and must hand it on (`take`) or destroy it (`free`) explicitly. |
| `in` | A parameter that receives ownership from the caller. |

## Owning with `var`

```ez
init()
{
	var bob = Person("Bob", 45)
	bob.greeting()
}   # bob is destroyed here
```

A `var` cannot give its value away. That is what keeps cleanup automatic.

## Borrowing

Parameters of reference types borrow by default, so passing an object to a function does not move or copy it.

```ez
func introduce(p Person)
{
	p.greeting()
}

init()
{
	var bob = Person("Bob", 45)
	introduce(bob)   # bob is still owned here
}
```

Use `ref` to borrow into a local name:

```ez
ref friend = bob
```

A `ref` holds an address, so assigning to it points it at something else. It never changes what it pointed at before, and this is the same for every kind of type:

```ez
var a = 1
var b = 2
ref number = a
number = b       # number now refers to b; a is still 1
```

To change the value a `ref` refers to, write `[]` after it. This works for numbers, structs and the other inline types:

```ez
number[] = 10    # b is now 10
number[] += 1    # b is now 11
```

The same goes for a `ref` parameter, and for a loop variable that refers to an element:

```ez
func reset(ref value Int) { value[] = 0 }

for score = scores.each() { score[] = score * 2 }
```

Reading needs nothing extra: `number + 1` and `point.x` read through the reference, and `point.x = 5` writes the field.

## Moving ownership

To pass ownership around, create the value with `out`, mark the receiving parameter `in`, and move it with `take`.

```ez
object Fruit
{
	var me.kind Text
	init(kind Text) { me.kind = kind }
}

object Person
{
	var me.fruit Fruit?

	init() { me.fruit = nil }

	func me.pickup(in f Fruit) { me.fruit = take f }
}

init()
{
	var bob = Person()
	out apple = Fruit("apple")
	bob.pickup(take apple)   # bob now owns the apple
}
```

After `take apple`, the name `apple` can no longer be used. The compiler checks this, so there is no cost at run time. An `out` value that is neither taken nor freed is a compile error.

A `Text` parameter such as `kind` is a borrow, so storing it in a field copies it. For a text the compiler writes that copy for you, because it is cheap: the copy shares the characters, which never change. Other owning types ask you to write `copy`, so that an expensive duplicate is always visible.

## Optional values

A type followed by `?` may be `nil`. Check it before use.

```ez
if me.fruit != nil {
	IO.printf("I have a tasty %s.\n", me.fruit.kind)
}
```

## Weak references

A weak reference, written `ref name Type!`, points at an object without owning it and can tell when that object has been destroyed. Use it for links that would otherwise form a cycle, such as a friend or a parent.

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

	func me.befriend(p Person) { me.friend = p }

	func me.describe()
	{
		if me.friend != nil {
			IO.printf("I'm friends with %s.\n", me.friend.name)
		}
	}
}
```

If the friend is destroyed, `me.friend != nil` becomes false. There is never a dangling pointer to follow.

## Copies

`copy` makes a fresh, separately owned duplicate of an object, including the objects it owns.

```ez
var twin = copy bob
```

A `piece` or `tuple` that manages memory by hand can say what a copy means by declaring `copy`. It runs on the new value, after the fields have been copied over, so it only has to fix up what should not be shared:

```ez
piece Buffer
{
	var me.data Int[]
	var me.count Count

	copy()
	{
		var source = me.data
		me.data = C.Lib.malloc(me.count * C.sizeof(Int))
		for i = Count.countTo(me.count) { me.data[i] = source[i] }
	}

	fini() { C.Lib.free(me.data) }
}
```

Without a `copy` of its own, a type like this cannot be copied at all, because two values would free the same memory.

## Free scopes

Inside a `free { ... }` block, any heap value that would be destroyed is kept alive until the block ends and is then released in one batch. Blocks can nest: a value is released by the innermost block it was dropped in, so an inner block cleans up after itself without waiting for the outer one. Wrapping the body of a loop in one keeps memory use flat and lets freed instances be reused on the next pass.

```ez
for i = Int.countTo(1000)
{
	free {
		var item = Item()
		# work with item
	}
}
```

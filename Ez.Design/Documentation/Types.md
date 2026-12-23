---
title: Types
description: The Ez type categories and when to use each one.
nav_order: 4
---

# Types

In Ez you choose a *category* when you declare a type. The category decides where instances live, how they are passed to functions, and when they are destroyed.

| Category | Use it for | Lives | Passed by |
|---|---|---|---|
| `enum` | A set of named constants | inline | copy |
| `struct` | Small plain data, such as a vector or a color | inline | copy |
| `object` | Things with identity and a single owner | heap | reference |
| `entity` | Game-style objects managed by the ECS | ECS storage | reference |
| `aspect` | A component of an entity | ECS storage | reference |
| `piece` | An owned section of a larger structure | inline | reference |
| `tuple` | A short-lived bundle for passing values around | stack only | reference |

There are a few more specialised categories (`union`, `memory`, `error`, `trait`) that these pages do not cover yet.

## Enums

```ez
enum Direction
{
	north
	south
	east
	west
}

var heading = Direction.east
```

## Structs

A struct is plain data that is copied when assigned or passed.

```ez
struct Counter
{
	var me.x Int

	init(x Int) { me.x = x }

	func me.bump() { me.x = me.x + 1 }
	func me.get() Int { return me.x }
}

init()
{
	var a = Counter(1)
	a.bump()        # a.x is now 2

	var b = a       # b is an independent copy
	b.bump()        # a.x is still 2
}
```

Inside a type, `me` is the instance. Fields are declared with `var me.name Type`, methods with `func me.name()`, and `init` is the constructor.

## Objects

An object lives on the heap and has exactly one owner. It is destroyed automatically when its owner goes out of scope.

```ez
object Animal
{
	var me.name Text
	var me.age Num

	init(name Text, age Num)
	{
		me.name = name
		me.age = age
	}

	func me.greet()
	{
		IO.printf("Hello, I am %s.\n", me.name)
	}
}

init()
{
	var cat = Animal("Mittens", 6)
	cat.greet()
}   # `cat` is destroyed here
```

## Field access

Anyone can read a field, but only the module that declares the type can change it. More exactly: the declaring module, the modules nested in it, and its sibling modules in the same package. Everyone else goes through the type's functions.

```ez
# In module `Bank`:
object Account
{
	var me.balance Int
	init() { me.balance = 0 }
	func me.deposit(amount Int) { me.balance += amount }
}

# In a program that uses `Bank`:
var account = Bank.Account()
account.deposit(5)                      # fine
IO.printf("%i\n", account.balance)       # fine: reading
account.balance = 100                   # error: read-only outside its module family
```

This also holds for the library types: `list.count` can be read, and only `add` and the other `List` functions change it.

Three attributes change the rule for one field. They go after the type.

| Attribute | Who can read | Who can write |
|---|---|---|
| (none) | everyone | the declaring module, its child modules, its sibling modules |
| `@public` | everyone | everyone |
| `@private` | the declaring module and its child modules | the same |
| `@hidden` | the declaring module | the same |

```ez
object Account
{
	var me.owner Text @public
	var me.balance Int
	var me.pin Int @hidden
}
```

The fields of a `struct` and a `union` are `@public` unless marked otherwise, because they are plain data. So are the fields of an `aspect`, which exists to be shared across the program. The same attributes work on a module-level `var`.

Changing a part of a field counts as changing the field. If `circle.center` is read-only for you, then `circle.center.x = 1` and a call that changes it, such as `circle.center.reset()`, are errors too.

## Inheritance

A type can extend another type of the same category by naming it after its own name. The derived type gets the base's fields and methods, and can be used wherever the base is expected.

```ez
object Person Animal
{
	var me.salary Num

	init(name Text, age Num, salary Num)
	{
		me(name, age)   # call the base constructor
		me.salary = salary
	}
}
```

## Generics

Types can take type parameters.

```ez
object Box<T>
{
	var me.value T
	init(value T) { me.value = value }
}

init()
{
	var intBox = Box<Int>(123)
	var textBox = Box<Text>("ABC")
}
```

## Indexing

A type can say what `value[index]` means by declaring a function named `[]`. It takes one `Count` and returns whatever the type wants to hand out.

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

	func me [](index Count) ref Int
	{
		if index >= me.count { fatal "Index out of bounds." }
		return me.items[index]
	}
}

init()
{
	var scores = Scores(3)
	scores[0] = 10
	scores[1] = scores[0] + 5
}
```

Returning `ref Int` hands out the element itself, so `scores[0] = 10` writes into the array. The function is the place for the bounds check: indexing a raw array (`me.items[index]`) is unchecked, indexing through `[]` is as safe as the type makes it.

An index is a `Count`. Convert a signed integer first: `scores[Count::i]`.

A type can also declare `[]=`, which receives `value[index] = item`. Use it when storing needs more than a write, such as destroying the item that was there.

```ez
func me []=(index Count, value Int)
{
	if index >= me.count { fatal "Index out of bounds." }
	me.items[index] = value
}
```

## Extending a type

`impl` adds functions to a type that already exists, even one from another module.

```ez
module Shapes
{
	impl Geo.Circle
	{
		func me.area() Num { return 3.14159 * me.radius * me.radius }
	}
}
```

An extension written in the type's own module is simply part of the type. One written in another module is seen only where that module is in view: inside it, in a scope that says `using Shapes`, or on a value reached through it (`Shapes.unit.area()`). So two packages can extend the same type without getting in each other's way.

## Conversions

A constructor marked `@autoInit` takes one value and converts it. It is called for you wherever its type is expected.

```ez
impl Text
{
	init(point Point) @autoInit
	{
		me = "(" + point.x + ", " + point.y + ")"
	}
}

var label Text = point            # Same as Text(point).
IO.print("At " + point)           # An operand of a text chain.
```

Numbers and characters already convert to `Text`, so `"Count: " + count` works. The chain must start with a text: write `"" + count`, or `Text(count)`.

Only one conversion is ever applied to a value, and a constructor without `@autoInit` is never called for you. A conversion written in another module follows the same rule as any extension: it is used only where that module is in view.

## Finalizers

A type that is destroyed (`object`, `entity`, `aspect`, `piece`, `tuple`) can declare a `fini` body that runs just before it goes away.

```ez
object Connection
{
	init() { }
	fini() { IO.print("closed") }
}
```

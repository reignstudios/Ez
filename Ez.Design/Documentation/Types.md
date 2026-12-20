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
		IO.write("Hello, I am %s.\n", me.name)
	}
}

init()
{
	var cat = Animal("Mittens", 6)
	cat.greet()
}   # `cat` is destroyed here
```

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

## Finalizers

A type that is destroyed (`object`, `entity`, `aspect`, `piece`, `tuple`) can declare a `fini` body that runs just before it goes away.

```ez
object Connection
{
	init() { }
	fini() { IO.print("closed") }
}
```

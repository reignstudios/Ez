---
title: Enum
description: A set of named constants declared with enum.
nav_order: 2010
---

# Enum

An `enum` is a type whose values are a fixed list of names.

## Intent

An enum gives each choice a name and makes the set of choices a type, so a `Direction` cannot be mistaken for a count or for another kind of choice. It costs what an integer costs.

## Example

```ez
enum Direction
{
	north
	south
	east
	west
}

func opposite(direction Direction) Direction
{
	match direction {
		Direction.north { return Direction.south }
		Direction.south { return Direction.north }
		Direction.east { return Direction.west }
	}
	return Direction.east
}

init main()
{
	var heading = Direction.east
	if opposite(heading) == Direction.west { IO.print("west") }

	var number = Int::heading       # 2: an enum becomes a number only by a cast.
	IO.print("east is number `number`")
}
```

## Limits at a glance

- Value names are `lowerCase`, and a value is written through its type: `Direction.east`.
- A value cannot be given a number of its own. Values are numbered from zero in the order written.
- An enum holds values only: no fields, no functions.
- A variable holds one value, so `|` and `&` are not defined for it. For a set of values see [Flags](Flags.md).
- With `@mode`, a field of the enum sorts the entities that have it. See [Modes](../ECS/Modes.md).
- An enum is copied when passed and is never destroyed. `in` and `out` do not apply to it.
- Converting to or from an integer takes a [cast](../Basics/Casts.md).

## Specification

- [Type categories: `enum`](../../Specification/Types.md#enum)
- [Control flow: `match`](../../Specification/ControlFlow.md#match)

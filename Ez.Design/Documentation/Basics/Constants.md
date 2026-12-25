---
title: Constants
description: Compile-time constants declared with def, in a module, a type or a function.
nav_order: 1040
---

# Constants

`def` names a value that is known when the program is compiled. It can be declared in a module, inside a type, or inside a function.

## Intent

A constant gives a fixed value a name without giving it storage. Nothing can assign it, so a reader knows it is the same everywhere, and the compiler can use it where a compile-time value is required, such as a `match` case.

## Example

```ez
def answer = 42
def bonus Int = 8
def offset = -2 + 3
def greeting = "Hello"

struct Counter
{
	def step = 5
	var me.total Int

	init(start Int) { me.total = start }
}

init main()
{
	def localExtra = 10
	var counter = Counter(answer + bonus + Counter.step + localExtra)
	IO.print("`greeting`: `counter.total + offset`")
}
```

## Limits at a glance

- The value is a literal, or operators applied to literals. A call or the name of a variable is not allowed.
- A constant is a number, a `Bool`, a character, an enum value or a plain text literal.
- A text literal with values between backticks is built at run time, so it cannot be a constant.
- A constant in a type is read through the type: `Counter.step`.
- A constant cannot be assigned again, and its name is `lowerCase`.

## Specification

- [Bindings: `def`](../../Specification/Bindings.md#def)
- [Type categories: `Text`](../../Specification/Types.md#text), for which text literals are compile-time values

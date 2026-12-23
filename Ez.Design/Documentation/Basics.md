---
title: Language basics
description: Naming, variables, functions and control flow in Ez.
nav_order: 3
---

# Language basics

## Naming

Capitalization is part of the language:

- `UpperCase` names are types and modules.
- `lowerCase` names are everything else: variables, fields, parameters, functions and enum values.

Comments start with `#`.

## Variables

`var` declares a variable. The type can be written out or inferred from the value.

```ez
var max Int = 10
var count = 0
var ratio = 2.5
```

Common numeric types are `Int` (32-bit), `Integer` (64-bit), `Num` (32-bit decimal) and `Number` (64-bit decimal). Sized names such as `Int8`, `UInt64` and `Num64` are also available. Converting to a narrower type needs an explicit cast, written `Type::value`:

```ez
var total Integer = 5000
var small = Int::total
```

## Functions

```ez
func add(a Int, b Int) Int {
	return a + b
}

func greet() {
	IO.print("Hello!")
}
```

The return type follows the parameter list. A function with no return type returns nothing.

## Printing

`IO.print` writes a line of text, and `IO.write` writes text without ending the line. A value between backticks is written into the text.

```ez
IO.print("Count begin.")
IO.print("Count `count`")
IO.print(count)
```

`IO.printf` takes a C `printf` format string, for when its formats are wanted: `IO.printf("%5.2f\n", ratio)`. See [Text](Text.md) for more.

## Conditions

```ez
if count > 3 { IO.print("big") }
else { IO.print("small") }
```

Combine conditions with `and` and `or`, and negate with `!`.

A condition is a `Bool`, which is `true` or `false`. A `Bool` is not a number: `if count { }` is an error, so compare instead, and cast when a number is wanted.

```ez
var hasItems = count != 0
if hasItems { IO.print("some") }
var asNumber = Int::hasItems   # 1
```

## Loops

`for` followed by a condition loops while the condition holds:

```ez
var count = 0
for count < 10 {
	count = count + 1
}
```

`for name = iterator` runs the body once for each value an iterator produces. Integer types come with counting iterators:

```ez
for i = Int.countTo(5) { IO.printf("%i\n", i) }        # 0, 1, 2, 3, 4
for i = Int.countFrom(1, 4) { IO.printf("%i\n", i) }   # 1, 2, 3
```

`break` leaves the loop.

## Iterators

You can write your own iterator with `iter`. Each `yield` hands one value to the loop body.

```ez
iter evens(max Int) Int {
	var n Int = 0
	for n < max {
		yield n
		n = n + 2
	}
}

init() {
	for n = evens(10) { IO.printf("%i\n", n) }
}
```

Iterators are expanded in place where they are used, so they cost nothing at run time.

## Match

`match` picks one branch by comparing a value against constants. It works on integers, enum values and text.

```ez
match i % 3 {
	0 { IO.print("zero") }
	1 { IO.print("one") }
	2 { IO.print("two") }
}
```

Only one branch runs, and there is no fall-through. Values listed one after another share the branch that follows them.

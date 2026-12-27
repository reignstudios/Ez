---
title: Functions
description: Declaring functions in Ez, their results, overloads, aliases, and type and def parameters.
nav_order: 1070
---

# Functions

`func` declares a function. Parameters are written `name Type`, and the result type follows the parameter list. A function without a result type returns nothing.

## Intent

A function is the unit of reuse. Ez keeps the declaration short and adds three tools on top of it:

- **Overloads** let one name serve several parameter types.
- **Aliases** give a call a new name, with some of its arguments already filled in.
- **Type and `def` parameters** let one function be compiled for each type or constant it is used with.

## Example

```ez
func add(a Int, b Int) Int
{
	return a + b
}

func addOne(value Int) Int = add(1, value)       # An alias.

func show(value Int) { IO.print("Int `value`") }
func show(value Text) { IO.print("Text `value`") }  # An overload.

func identity(T, value T) T { return value }     # A type parameter.
func scale(value Int, def factor Int) Int        # A def parameter.
{
	return value * factor
}

init main()
{
	show(addOne(2))
	show("two")

	var same = identity(Int, 42)
	var six = scale(2, 3)
	show(same + six)
}
```

## Limits at a glance

- A function can be called before the line that declares it.
- Two overloads cannot differ only in which numeric type a value parameter has.
- An alias passes on compile-time values and its own parameters, nothing else.
- A type parameter is given explicitly at the call: `identity(Int, 42)`.
- A parameter may declare the type parameter itself, `func show(item <T>)`. The call is then `show(value)`, and `T` is the type of the argument.
- A `def` parameter takes a literal, and the function is compiled once for each one.
- `@inline` after the result asks that every call is replaced by the body. It suits a small function that is called very often.

How a parameter borrows, receives or returns ownership is covered under [Ownership](../Ownership/index.md). Functions that belong to a type are under [Members](../Types/Members.md).

## Specification

- [Functions](../../Specification/Functions.md): [Declarations](../../Specification/Functions.md#declarations), [Function aliases](../../Specification/Functions.md#function-aliases), [Overloads](../../Specification/Functions.md#overloads)
- [Functions: `@inline`](../../Specification/Functions.md#inline)
- [Bindings: `def`](../../Specification/Bindings.md#def), for type and `def` parameters
- [Bindings: Function parameters and return bindings](../../Specification/Bindings.md#function-parameters-and-return-bindings)

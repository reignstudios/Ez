---
title: Fault
description: Raising an error value with fault, declaring error types, and handling them with !!.
nav_order: 4020
---

# Fault

`fault` ends a function with an error value. The value is an instance of an [`error` type](../Types/Error.md), and a caller handles it with `!!`.

## Intent

A `fault` is for a failure the caller may want to understand: what was wrong, with which input. It does not have to be handled where it happens. A function that ignores it simply passes it up, after cleaning up its own locals, so only the code that can do something about an error has to mention it.

## Example

```ez
error ParseError
{
	var me.code Int
	init(code Int) { me.code = code }
}

error RangeError
{
	var me.limit Int
	init(limit Int) { me.limit = limit }
}

func parse(value Int) Int
{
	if value < 0 { fault ParseError(value) }
	if value > 100 { fault RangeError(100) }
	return value * 2
}

func relay(value Int) Int
{
	return parse(value) + 1                 # No handler: a fault passes through.
}

func classify(value Int) Int
{
	var result = relay(value)
		!! e ParseError { return e.code }   # Only this type.
		!! e RangeError { return e.limit }
		!! { return 0 }                     # Everything that is left.
	return result
}

init main()
{
	IO.print("`classify(1)` `classify(-5)` `classify(500)`")
	var config = parse(7) !! fatal "The configuration is broken."
}
```

## Limits at a glance

- `fault` takes an error value. There is no `fault "text"`.
- Handlers are tried in order. A handler that names a type catches exactly that type, and not an error that has it as base; `!! { ... }`, `!! fatal ...` and `!! fault ...` catch everything and come last.
- The name in `!! e ParseError` is a borrow for the handler's block. The error is destroyed when the handler ends and cannot be kept.
- A handler that supplies the value of an expression must leave (`return`, `break`, `fail`, `fault`, `fatal`). A handler on a statement may simply end.
- A fault that reaches the entry point prints the error's type name and its `message`, when it has one, cleans up, and ends the program with a nonzero exit code.

## Specification

- [Error handling: Outcomes](../../Specification/Errors.md#outcomes)
- [Error handling: Operators](../../Specification/Errors.md#operators)
- [Error handling: Error types](../../Specification/Errors.md#error-types) and [Entry point](../../Specification/Errors.md#entry-point)
- [Type categories: `error`](../../Specification/Types.md#error)

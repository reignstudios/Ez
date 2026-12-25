---
title: Overview
description: The three ways an Ez function reports that something went wrong, and how to choose between them.
nav_order: 4000
---

# Errors

Ez has no exceptions. A call ends in one of four ways, and the compiler works out which of them each function can produce.

| Outcome | Use it for | How the caller responds |
|---|---|---|
| success | The call did its work | Uses the result |
| [`fail`](Fail.md) | An expected failure with nothing more to say, such as "not found" | Must handle it on the spot with `!?` |
| [`fault`](Fault.md) | A failure that carries details in an error value | May handle it with `!!`; otherwise it passes up to the caller |
| [`fatal`](Fatal.md) | A bug, or a state the program cannot continue from | Cannot be handled: the program stops |

## Intent

The three keywords separate three kinds of trouble that other languages fold into one.

A `fail` has no payload, so only the caller knows what it means: "not a number" from a parser is a default value in one place and a rejected file in another. That is why it must be answered where it happens and never travels on its own.

A `fault` carries an error value that explains itself, so it can pass through functions that have nothing to add, cleaning up their locals on the way, until some caller knows what to do.

A `fatal` is for what should never happen. It makes no attempt to recover.

## Example

```ez
error ParseError
{
	var me.code Int
	init(code Int) { me.code = code }
}

func half(value Int) Int
{
	if value < 0 { fatal "half: negative value" }       # A bug in the caller.
	if value > 1000 { fault ParseError(value) }         # Something to explain.
	if value % 2 != 0 { fail }                          # Simply "no".
	return value / 2
}

init main()
{
	var a = half(8) !? 0                    # 4
	var b = half(3) !? 0                    # 0: the failure is answered here.

	var c = half(5000) !? 0
		!! e ParseError { IO.print("too large: `e.code`") return }

	IO.print("`a` `b` `c`")
}
```

## The pages

| Page | What it covers |
|---|---|
| [Fail](Fail.md) | `fail` and the `!?` handler |
| [Fault](Fault.md) | `fault`, `error` types and `!!` handlers |
| [Fatal](Fatal.md) | `fatal`, which stops the program |
| [Fallbacks](Fallbacks.md) | `??` for `nil`, `false` and stale weak references |
| [Fallible init](FallibleInit.md) | A constructor that fails, and what is cleaned up |
| [Totality](Totality.md) | The places that must never fail |

## Limits at a glance

- Whether a function may fail or fault is inferred from its body. Nothing is declared.
- A function may do both. `!?` never catches a fault, and `!!` never catches a fail.
- Whatever a function owns when it fails or faults is cleaned up, as on a `return`.
- A function that may fail or fault cannot be used through an `@extern` declaration or a function value yet.
- The inferred effect is part of how a function is compiled, so after a change that adds or removes one, `-rebuild` settles a doubtful build cache.

## Specification

- [Error handling](../../Specification/Errors.md): [Outcomes](../../Specification/Errors.md#outcomes), [Operators](../../Specification/Errors.md#operators), [Effects](../../Specification/Errors.md#effects)
- [Calling conventions](../../Specification/CallingConventions.md), for how the outcomes are passed in the generated C

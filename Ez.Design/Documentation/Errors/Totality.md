---
title: Totality
description: The places in an Ez program that must never fail or fault, and how effects are inferred.
nav_order: 4060
---

# Totality

A function is *total* when no `fail` and no `fault` can leave it. Most code may be either. A few places must be total.

| Must be total | Why |
|---|---|
| `fini` | Cleanup runs while other things are already going wrong |
| Operator overloads | An expression such as `a + b` has no place for a handler |
| `iter` bodies | An iterator is expanded into the loop that uses it |
| Global initializers | They run before the program has started |
| `init` of a `struct` or `union` | A plain value is built in place, with no failure path |

## Intent

Total is about what escapes, not about what happens inside. A total function may call things that fail, as long as it answers every failure itself, and it may still call `fatal`.

You never declare which functions are total. The compiler works it out from each body, and reports the spot when a place that must be total is not.

## Example

```ez
struct Ratio
{
	var me.top Int
	var me.bottom Int

	init(top Int, bottom Int) { me.top = top  me.bottom = bottom }    # Must be total.
}

func ratio(top Int, bottom Int) Ratio       # A function that returns a struct may fail.
{
	if bottom == 0 { fail }
	return Ratio(top, bottom)
}

func flush(count Int) Int
{
	if count < 0 { fail }
	return count
}

object Log
{
	var me.pending Int
	init() { me.pending = 3 }

	fini()                                   # Must be total...
	{
		var written = flush(me.pending) !? 0     # ...so the failure is answered here.
		IO.print("flushed `written`")
	}
}

init main()
{
	var log = Log()
	var half = ratio(1, 2) !? Ratio(0, 1)
	IO.print("`half.top`/`half.bottom`")
}
```

## Limits at a glance

- Each function has two inferred effects, *may fail* and *may fault*, taken from the calls in its body.
- `!?` removes the fail of what is on its left; a catch-all `!!` removes the fault. A handler that names an error type leaves "may fault" in place.
- An alias and a forwarding initializer have the effect of what they forward to.
- A generic function has one effect for all the types it is used with.
- Code called during cleanup may raise and handle faults of its own, but none may escape.

## Specification

- [Error handling: Outcomes](../../Specification/Errors.md#outcomes), for the list of what must be total
- [Error handling: Effects](../../Specification/Errors.md#effects)

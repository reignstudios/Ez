---
title: Fallbacks
description: The ?? operator, which supplies another value when the first is nil, false or a stale weak reference.
nav_order: 4040
---

# Fallbacks

`a ?? b` gives `a` when it is valid and `b` when it is not. "Not valid" means `nil`, `false`, or a weak reference whose target is gone.

## Intent

`??` is the short way to say "or else". It is not error handling: the left side succeeded, it just had nothing to offer. It uses the same test as an `if`, so an optional value, a weak reference and a `Bool` all read the same way.

## Example

```ez
object Item
{
	var me.id Int
	init(id Int) { me.id = id }
}

func find(item Item, id Int) ref Item?
{
	if item.id == id { return item }
	return nil
}

func require(ready Bool) Int
{
	ready ?? fail                           # On a Bool: leave when it is false.
	return 1
}

init main()
{
	var first = Item(1)
	var second = Item(2)

	ref found = find(first, 2) ?? find(second, 2) ?? first    # Tried left to right.

	out doomed = Item(7)
	ref weak Item! = doomed
	free doomed
	ref live = weak ?? first                # The target is gone, so `first`.

	var ok = require(true) !? 0
	IO.print("`found.id` `live.id` `ok`")
}
```

## Limits at a glance

- The right side runs only when it is needed.
- The right side is a value or a statement that leaves. On a `Bool` a value must be a `Bool`.
- `??` shares one level with `!?` and `!!`, read left to right: `a !? b ?? c` is `(a !? b) ?? c`.
- To handle a failure of the right side only, parenthesize it: `a ?? (b !? c)`.
- For a `ref`, the choice is between the two places, so both sides must be something a `ref` can aim at.

## Specification

- [Error handling: Operators](../../Specification/Errors.md#operators) and [Precedence](../../Specification/Errors.md#precedence)
- [Control flow: Conditions](../../Specification/ControlFlow.md#conditions), for the validity test

---
title: Loops
description: The three forms of the for loop, break, and the counting iterators of the integer types.
nav_order: 1090
---

# Loops

`for` is the only loop keyword. It loops forever, while a condition holds, or once for each value an iterator gives.

## Intent

One keyword covers every loop, and the form after it says which kind it is. Counting is not a special syntax: the integer types come with iterators for it, and they are used like any other [iterator](Iterators.md).

## Example

```ez
init main()
{
	var count = 0
	for count < 3 {                     # While the condition holds.
		count += 1
	}

	for {                               # Until `break` or `return`.
		count -= 1
		if count == 0 { break }
	}

	for i = Int.countTo(3) { IO.print(i) }          # 0, 1, 2
	for i = Int.countTo(4) {                        # 0, 1, 3
		if i == 2 { continue }                      # Skips the rest of this pass.
		IO.print(i)
	}
	for i = Int.countFrom(1, 4) { IO.print(i) }     # 1, 2, 3
	for i = Int.countDown(3) { IO.print(i) }        # 3, 2, 1
	for i = Int.countBack(1, 3) { IO.print(i) }     # 3, 2, 1
}
```

## Limits at a glance

- `break` leaves the innermost loop. Inside a `match` branch it leaves the loop around the `match`.
- `continue` skips the rest of this pass of the innermost loop, which then goes on with its next pass.
- The loop variable of `for name = ...` exists only inside the body.
- Whatever a loop body owns is cleaned up at the end of every pass.
- `countTo` and `countFrom` stop before their limit. `countDown` stops before zero, and `countBack` includes both ends.

## Specification

- [Control flow: `for`](../../Specification/ControlFlow.md#for)
- [Numeric types: Integer iterators](../../Specification/Numerics.md#integer-iterators)

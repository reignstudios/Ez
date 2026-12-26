---
title: Match
description: Selecting one branch by comparing a value against compile-time cases.
nav_order: 1110
---

# Match

`match` compares a value against a list of cases and runs the branch of the one that fits. It works on integers, enum values and text.

## Intent

`match` replaces a chain of `if value == ...` tests with a table. Only one branch runs and nothing falls through to the next, so a forgotten `break` cannot happen.

## Example

```ez
enum Color { red green blue }

func name(color Color) Text
{
	match color {
		Color.red { return "red" }
		Color.green
		Color.blue { return "cool" }        # Two values share this branch.
	}
	return "unknown"
}

func size(count Int) Text
{
	match count {
		0 { return "none" }
		1 { return "one" }
		else { return "many" }              # Every other value.
	}
}

init main()
{
	var code = 4
	match code {
		0 { IO.print("zero") }
		1 { IO.print("one") }
		(2 + 2) { IO.print("four") }        # An operator needs parentheses.
	}

	var word = "XYZ"
	match word {
		"ABC" { IO.print("first") }
		"XYZ" { IO.print("last") }
	}

	IO.print(name(Color.blue))
	IO.print(size(12))
}
```

## Limits at a glance

- `match` is a statement. It does not produce a value.
- A case is a compile-time value: a literal, an enum value or a constant.
- `else { }` is the branch for every other value, and is written last. Without one, nothing runs when nothing fits.
- A `match` on an enum does not have to list every value.
- `break` inside a branch leaves the loop around the `match`.

## Specification

- [Control flow: `match`](../../Specification/ControlFlow.md#match)

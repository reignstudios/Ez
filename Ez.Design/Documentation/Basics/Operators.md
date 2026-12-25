---
title: Operators
description: Arithmetic, comparison, bitwise and logical operators, and how they group.
nav_order: 1120
---

# Operators

Ez has the usual arithmetic and comparison operators, two bitwise operators, and the words `and` and `or` for conditions.

| Operators | Meaning |
|---|---|
| `+` `-` `*` `/` `%` | arithmetic |
| `==` `!=` `<` `>` `<=` `>=` | comparison |
| `|` `&` | bitwise or, bitwise and |
| `and` `or` `!` | logical and, or, not |
| `=` `+=` `-=` `*=` `/=` `%=` | assignment and its compound forms |

## Intent

The set is small on purpose. The logical operators are words, so they cannot be mistaken for the bitwise ones, and `!` is left for "not" and for the [error operators](../Errors/index.md).

## Example

```ez
init main()
{
	var a = 10
	var b = 4

	var sum = a + b * 2             # `*` groups before `+`: 18.
	var rest = a % b                # 2
	var bits = (a | 1) & 3          # 3
	var negative = -a

	var between = a > 5 and a < 20
	var either = !between or b == 4

	sum += 1
	sum *= 2

	if between and either { IO.print("`sum` `rest` `bits` `negative`") }
}
```

## Limits at a glance

- `|` and `&` group more loosely than `+` and `-`: `6 & 3 + 1` is `6 & (3 + 1)`.
- Comparison groups more loosely than arithmetic and more tightly than `and`, which groups more tightly than `or`.
- Assignment is a statement. It cannot be used inside an expression.
- Operands are evaluated left to right, each once.
- A [`Bool`](Bool.md) takes no arithmetic, and a number is not a logical operand.

A type can give `+`, `-`, `*`, `/` and `==` a meaning of its own. See [Operator overloads](../Types/OperatorOverloads.md).

## Specification

- [Expressions and operators: Operators](../../Specification/Expressions.md#operators), with the full precedence table
- [Numeric types: Arithmetic](../../Specification/Numerics.md#arithmetic), for result types
- [Bindings: Assignment](../../Specification/Bindings.md#assignment)

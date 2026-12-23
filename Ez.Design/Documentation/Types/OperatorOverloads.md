---
title: Operator overloads
description: Giving the arithmetic operators a meaning for your own type.
nav_order: 2200
---

# Operator overloads

A type declares an operator as a member function whose name is the operator: `func me + (other Vec2) Vec2`. The operators are `+`, `-`, `*` and `/`, and unary minus.

## Intent

Math types read best in math notation: `position + velocity * time`. Operator overloads are meant for those types, small values such as vectors, and not as a general shorthand for functions.

A binary operator can be written in two ways. With a return type it computes and returns a result. Without one, its body changes `me`, and the compiler uses that one body for both `a + b` and `a += b`.

## Example

```ez
struct Vec2
{
	var me.x Num
	var me.y Num

	init(x Num, y Num) { me.x = x  me.y = y }

	func me - () Vec2 { return Vec2(-me.x, -me.y) }                 # Unary minus.

	func me + (other Vec2) Vec2                                     # Returns a result.
	{
		return Vec2(me.x + other.x, me.y + other.y)
	}

	func me * (factor Num) { me.x *= factor  me.y *= factor }       # Changes `me`.
	func me * (other Vec2) { me.x *= other.x  me.y *= other.y }     # Another right-hand type.
}

init()
{
	var position = Vec2(1, 2)
	var velocity = Vec2(3, 4)

	var next = position + velocity * 2      # `velocity` is unchanged: `*` worked on a copy.
	velocity *= 2                           # Changes `velocity` itself.

	var back = -next
	var scaled = next * velocity

	IO.print("`next.x` `velocity.x` `back.x` `scaled.x`")
}
```

## Limits at a glance

- Only `+`, `-`, `*`, `/` and unary minus can be declared. Comparison and the other operators cannot. For `[]` see [Indexing](Indexing.md).
- An overloaded operator keeps the precedence of the built-in one.
- An operator must not `fail` or `fault`. See [Totality](../Errors/Totality.md).
- Unary minus always declares its return type.
- Operators are planned for `struct` types only. The compiler does not enforce this yet.
- `+` and `+=` on `Text` are built in. See [Text](../Library/Text.md).

## Specification

- [Expressions and operators: Operator overloads](../../Specification/Expressions.md#operator-overloads), including the open questions on the form without a return type
- [Expressions and operators: Operators](../../Specification/Expressions.md#operators), for precedence

---
title: Operator overloads
description: Giving the arithmetic operators a meaning for your own type.
nav_order: 2200
---

# Operator overloads

A type declares an operator as a member function whose name is the operator: `func me + (other Vec2) Vec2`. The operators are `+`, `-`, `*` and `/`, unary minus, and `==`.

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

	func me == (other Vec2) Bool { return me.x == other.x and me.y == other.y }
}

init main()
{
	var position = Vec2(1, 2)
	var velocity = Vec2(3, 4)

	var next = position + velocity * 2      # `velocity` is unchanged: `*` worked on a copy.
	velocity *= 2                           # Changes `velocity` itself.

	var back = -next
	var scaled = next * velocity

	if next != position { IO.print("moved") }  # `!=` is the opposite of `==`.

	IO.print("`next.x` `velocity.x` `back.x` `scaled.x`")
}
```

## Limits at a glance

- Only `+`, `-`, `*`, `/`, unary minus and `==` can be declared. `<`, `>` and the other operators cannot. For `[]` see [Indexing](Indexing.md).
- `==` returns a `Bool`, and `!=` is always its opposite.
- A `struct` or `piece` whose fields all compare (numbers, `Bool`, enums, `Text`, object references, and such structs and pieces) compares field by field without declaring `==`, and needs no `impl ... as Equal`. Declare `==` to compare another way, or when a field is a pointer or a collection.
- To let generic code such as `list.contains(item)` use your `==`, add `impl Vec2 as Equal { }`. See [Trait](Trait.md).
- An overloaded operator keeps the precedence of the built-in one.
- An operator must not `fail` or `fault`. See [Totality](../Errors/Totality.md).
- Unary minus always declares its return type.
- Operators are planned for `struct` types only. The compiler does not enforce this yet.
- `+` and `+=` on `Text` are built in. See [Text](../Library/Text.md).

## Specification

- [Expressions and operators: Equality](../../Specification/Expressions.md#equality)
- [Expressions and operators: Operator overloads](../../Specification/Expressions.md#operator-overloads), including the open questions on the form without a return type
- [Expressions and operators: Operators](../../Specification/Expressions.md#operators), for precedence

# Expressions and operators

Part of the [Ez language specification](../Overview.md).

## Literals

- Integer and decimal literals: see [Numerics.md](Numerics.md).
- Text literals are written in double quotes (`"ABC"`); character literals in single quotes (`'A'`).
- `true` and `false` are the `Bool` values. `nil` is the empty value of an optional (`T?`), weak (`T!`) or raw pointer binding.

## Operators

Listed from lowest to highest precedence. Operators on one row share a level.

| Level | Operators | Associativity | Meaning |
|---|---|---|---|
| 1 | `=` `+=` `-=` `*=` `/=` `%=` | right | assignment and compound assignment |
| 2 | `!?` `!!` `??` | left | fail, fault and invalid-value handlers ([Errors.md](Errors.md)) |
| 3 | `or` | left | logical or; the right side is evaluated only when needed |
| 4 | `and` | left | logical and; the right side is evaluated only when needed |
| 5 | `==` `!=` `<` `>` `<=` `>=` | left | comparison |
| 6 | `|` `&` | left | bitwise or, bitwise and |
| 7 | `+` `-` | left | addition, subtraction |
| 8 | `*` `/` `%` | left | multiplication, division, remainder |
| 9 | `Type::operand` | | cast ([TypeMarks.md](TypeMarks.md)) |
| 10 | `.` `()` `[]` | left | member access, call, indexing |

- Unary `-` negates a number. Unary `!` negates a condition ([ControlFlow.md](ControlFlow.md), "Conditions").
- Parentheses override precedence.
- Assignment is a statement-level operation. What an assignment does to an owner it replaces is specified in [Bindings.md](Bindings.md).
- Result types of the built-in arithmetic and bitwise operators are specified in [Numerics.md](Numerics.md).
- Operands are evaluated left to right, each once ([CallingConventions.md](CallingConventions.md)).

## Operator overloads

A type declares an operator as a member function whose name is the operator symbol:

```Ez
struct Vec2
{
	var me.x Num
	var me.y Num

	init(x Num, y Num) { me.x = x  me.y = y }

	func me - () Vec2 { return Vec2(-me.x, -me.y) }                              # unary
	func me + (other Vec2) Vec2 { return Vec2(me.x + other.x, me.y + other.y) }  # binary
}
```

- `func me <op> (other T) Result { ... }` declares a binary operator; `func me - () Result { ... }` declares unary minus.
- Overloaded operators use the same precedence and associativity as the built-in ones, and their declared return type.
- Operators may be overloaded on the right-hand type (`me * (n Num)` and `me * (v Vec2)`).
- Derived types inherit base operators ([Types.md](Types.md), "Inheritance").
- `struct` is planned to be the only category that allows mathematical operators ([Types.md](Types.md)).
- Operator overloads must be total ([Errors.md](Errors.md)).

> **Review:** the library also declares binary operators without a return type, whose body mutates `me` (`func me + (n T) { me.x += n  me.y += n }` in `Ez.Library/Ez/Math-Vec2D.ez`). `a + n` then leaves `a` unchanged and `a += n` updates it, so the body appears to run on a copy for `+` and in place for `+=`. This "injected return" form needs its rule written down.

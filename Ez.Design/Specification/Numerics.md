# Numeric types

Part of the [Ez language specification](../Overview.md).

## Declaring numeric types

`@integer(signed)` marks an integer type and takes a Boolean signedness flag. Bare `@decimal` marks a floating-point type. Both require `@extern(name, size, alignment)`; its constant size and alignment expressions describe the target representation in bytes.

## Literals

Integer literals use the smallest fitting fixed-width Ez type, preferring a signed type at the same width. For example, `127` is `Int8`, `128` is `UInt8`, and `-129` is `Int16`. Integer variable declarations inferred directly from a literal use at least `Int32` when the value fits it, then `Int64` or `UInt64` as needed. Decimal literals use `Num32` when the shortest round-trip decimal spelling of the rounded 32-bit value parses to the same 64-bit value as the original spelling (for example, `-0.2`); otherwise they use `Num64`.

## Fixed aliases

`Int`, `UInt`, and `Num` are fixed aliases for `Int32`, `UInt32`, and `Num32`. `Integer` and `Number` are fixed aliases for `Int64` and `Num64`.

The library module `Ez` declares the numeric names as aliases of C types:

| Name | Is | Notes |
|---|---|---|
| `Int8`, `Int16`, `Int32`, `Int64` | signed integers of that many bits | |
| `UInt8`, `UInt16`, `UInt32`, `UInt64` | unsigned integers of that many bits | |
| `Int`, `UInt` | `Int32`, `UInt32` | |
| `Integer` | `Int64` | |
| `IntPtr`, `UIntPtr` | integers the size of a pointer | |
| `IntMax`, `UIntMax` | the widest integers of the target | |
| `Count` | `C.Size`, an unsigned integer the size of a pointer | The type of a count, a size and an index ([Expressions.md](Expressions.md), "Index operator") |
| `Byte` | `UInt8` | |
| `Index` | `UInt16` | |
| `Unit` | `C.Char` | |
| `Num32`, `Num64` | C `float` and `double` | |
| `Num`, `Number` | `Num32`, `Num64` | |
| `Char` | `C.Char` | A character literal (`'A'`) |

## Conversions

A decimal literal supplied directly to a `Num` initializer, assignment, value parameter, or return is rounded from its source spelling to `Num` precision. Parentheses and a leading minus preserve this behavior.
The compiler rejects an implicit conversion if that rounding would produce infinity.
An integer literal implicitly converted to an integer type must fit the destination's signed or unsigned range.
Other integer expressions may implicitly convert to an integer type only if the destination can represent every value of the source type. Use a cast (`Type::value`) for a potentially lossy conversion.
Typed decimal expressions may widen implicitly, but narrowing or converting them to an integer requires an explicit cast. Integer values may convert implicitly to decimal types even when the result rounds. An integer expression is evaluated using its integer operand types before its result is converted.

## `Bool`

`@boolean` marks a truth-value type. It also requires `@extern(name, size, alignment)` and is stored as an integer of that size, but it is not a number. The library declares one, `Bool`, with the size of a `C.Char`.

- **No conversion with numbers.** A number is not given to a `Bool` and a `Bool` is not given to a number, in a declaration, an assignment, an argument or a return. This holds for literals too: `var ready Bool = 1` is an error. A number becomes a `Bool` by a comparison (`count != 0`), and a `Bool` becomes a number by a cast (`Int::ready`).
- **One automatic conversion.** `Bool` is marked `@autoCast(C.Char)`, so it is handed to a `C.Char` as it is. Nothing converts to a `Bool` on its own, a `C.Char` included.
- **No arithmetic or order.** `+`, `-`, `*`, `/`, `%`, their compound forms, a leading `-` and `<`, `<=`, `>`, `>=` are errors on a `Bool`. `==` and `!=` compare two `Bool` values, and are errors between a `Bool` and a number.
- **A number is not a condition.** `if`, `else`, the condition form of `for`, `!`, `and` and `or` take a `Bool` (or an optional or weak value, see [ControlFlow.md](ControlFlow.md)). A plain number there is an error that suggests `value != 0`. This includes the result of a C function that returns an integer.
- **In overloads** a `Bool` matches only a `Bool` parameter, so `show(value Bool)` and `show(value Int)` are distinct.

> **Review:** the compiler does not accept that pair today. Declaring `show(value Bool)` beside `show(value Int)` is rejected with "Overloads cannot differ only by numeric value parameter types" ([Functions.md](Functions.md), "Overloads"), because a `Bool` is declared as a numeric `struct`. Decide which is meant, and fix the other.

- A boolean type gets none of the built-in numeric functions or integer iterators.

## Arithmetic

Built-in binary arithmetic and bitwise expressions infer their result type from both numeric operands. Integer operands narrower than 32 bits promote to `Int32`; the wider integer type then determines the result, with unsigned winning at equal widths. For arithmetic with decimal operands, the widest decimal operand determines the result type. Overloaded operators use their declared return type.

## Built-in functions

Integer types provide static `min(a, b)` and `max(a, b)` using integer comparisons. Decimal types backed by C `float`, `double`, or `long double` provide `min`, `max`, `sqrt`, `floor`, `ceil`, and `round`, mapped to the corresponding C math functions for their representation.

## Integer iterators

The compiler injects four concrete iterators into each `@integer` type before resolution. Call them through the type, for example `UInt32.countTo(n)`:

- `countTo(n)` yields from zero up to, excluding, `n`.
- `countFrom(a, b)` yields from `a` up to, excluding, `b`.
- `countDown(n)` yields from `n` down to, excluding, zero.
- `countBack(a, b)` yields from `b` down to and including `a`. It yields nothing if `b < a`.

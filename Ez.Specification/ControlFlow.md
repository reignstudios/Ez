# Control flow

Part of the [Ez language specification](../SPEC.md).

> **Review:** `SPEC.md` did not define the basic statements (`if`/`else`, `for`, `break`, `return`, `and`/`or`), comments, or `use`. They appear only in examples.

## Conditions

Carried over from `PLAN_DRAFT.md` (section 1) and `PLAN_FINAL_3_ERRORS.md` (section 2).

One shared test for "is valid" is used by `if x`, `!x`, `x == nil`, `x != nil` and `??`:

| Type | `x` means |
|---|---|
| `Bool` | is true |
| Optional (`T?`) | is not `nil` |
| Weak (`T!`) | pointer is not null and the generation matches |

`!x` is the negation in each case. `T?` and `T!` are read as type marks only directly after a type name, so they do not collide with the prefix `!` operator or with `!?` and `!!`.

## `match`

`match value { ... }` is a statement that selects one branch by comparing `value` against a list of cases. Each case is one or more compile-time values followed by a scope. `value` is evaluated once.

```Ez
match someInt {
	0 { ... }
	1 { ... }
}
match someText {
	"ABC" { ... }
	"XYZ" { ... }
}
match someEnum {
	SomeEnum.foo
	SomeEnum.bar { ... } # Both `foo` and `bar` go here.
	SomeEnum.baz { ... } # Only `baz` goes here.
}
```

- **Operand types**: integer types (`@integer` structs), `enum` types, and `Text`. Optional, weak, and pointer-marked operands are rejected.
- **Case values**: an integer literal, a `Text` literal, an enum value, a `def` constant, or another compile-time expression. A case must have the operand's kind: an enum case must belong to the operand's `enum`, an integer literal must fit the operand's type, and a `Text` case must be a literal. Repeating a literal or enum value is an error.
- **Shared branches**: values separated by whitespace (spaces or newlines) share the scope that follows them. Because whitespace separates values, a case that uses a binary operator must be parenthesized, as in `(2 + 2) { ... }`.
- **Selection**: at most one branch runs, and there is no fall-through from one scope into the next. If no case matches, the statement does nothing.
- **`break`**: a `match` is not a loop. `break` inside a branch leaves the enclosing loop.
- **Lowering**: integer and `enum` operands lower to a C `switch`. `Text` operands lower to a chain of `if` statements that compare contents with `strcmp`, tried in source order.
- **Future plans**: an expression form, and a static type-name switch over generic type arguments, resolved at compile time.
- **To be decided**: the default-case syntax, and whether an `enum` match must cover every value.

## Inline iterators

`iter name(parameters) Type { ... }` defines an iterator with a required yield type. Member iterators use `iter me.name(...) Type`. The only invocation form is `for name = iterator(...) { ... }`; the name is scoped to the loop body. The receiver and arguments are evaluated once. Each `yield expression` evaluates its expression, binds the result, and runs the loop body before resuming the iterator. Bare `return` ends the iterator; `break` in the consuming loop ends that loop. The C backend expands the iterator at the call site. Recursive expansion is unsupported.

Integer types provide built-in iterators; see [Numerics.md](Numerics.md).

## `all` loops

See [ECS.md](ECS.md).

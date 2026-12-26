# Control flow

Part of the [Ez language specification](../Overview.md).

## `if` and `else`

```Ez
if count > 3 { ... }
else count > 1 { ... }   # "else if": a condition directly after `else`
else { ... }
```

- `if condition { ... }` runs its scope when the condition is valid (see "Conditions").
- `else` may follow an `if` scope. `else condition { ... }` tests a further condition; a bare `else { ... }` runs when no earlier branch did. At most one branch runs.
- The condition is not parenthesized. A block handler (`!? { ... }`, `!! { ... }`) inside a condition must be parenthesized, because it would otherwise be read as the body.

## `for`

`for` is the only loop keyword. It has three forms:

```Ez
for { ... }                       # loop until `break` or `return`
for count < max { ... }           # loop while the condition is valid
for item = list.each() { ... }    # run the body for each value an iterator yields
```

- The condition form tests before every pass.
- The iterator form is specified under "Inline iterators".
- `break` leaves the innermost enclosing `for` or `all` loop. Inside a `match` branch it leaves the enclosing loop, since `match` is not a loop.
- `return` inside a loop leaves the function.
- Owners declared in the body are dropped at the end of every pass and on every way out of the loop.
- `continue` skips the rest of this pass of the innermost enclosing `for` or `all` loop. The loop then goes on as it does at the end of its body: the condition is tested again, the iterator resumes after its `yield`, or the `all` loop moves to its next row.
	- It leaves the scopes a `break` would leave, so the owners declared in them are dropped, and an open `free { ... }` scope inside the loop ends.
	- Inside a `match` branch it belongs to the enclosing loop, as `break` does.
	- What a pass gave away before its `continue` is gone in the next pass, as at the end of the body.
	- `break` or `continue` outside a loop is an error.

## `return`

- `return value` ends the current function and produces its result. The value must satisfy the function's return binding ([Bindings.md](Bindings.md)).
- Bare `return` ends a function that returns nothing. Inside an `iter` body it ends the iterator.
- In a function that returns nothing (an `init`, an `iter`, a `func` without a return type), a `return` ends at the end of its line. What is written on the next line is the next statement, so `var x = T(args) !? return` can be followed by any statement. In a function that returns a value, the value may start on the next line.
- Before control leaves, every owner still held by the scopes being exited is dropped, and any enclosing `free { ... }` scopes being exited drain.

## Conditions

One shared test for "is valid" is used by `if x`, `!x`, `x == nil`, `x != nil` and `??`:

| Type | `x` means |
|---|---|
| `Bool` | is true |
| Optional (`T?`) | is not `nil` |
| Weak (`T!`) | pointer is not null and the generation matches |

A plain number is not a condition: `if count` is an error, and `count != 0` is written instead (see `Bool` in [Numerics.md](Numerics.md)).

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
	else { ... }         # Every other value goes here.
}
```

- **Operand types**: integer types (`@integer` structs), `enum` types, and `Text`. Optional, weak, and pointer-marked operands are rejected.
- **Case values**: an integer literal, a `Text` literal, an enum value, a `def` constant, or another compile-time expression. A case must have the operand's kind: an enum case must belong to the operand's `enum`, an integer literal must fit the operand's type, and a `Text` case must be a literal. Repeating a literal or enum value is an error.
- **Shared branches**: values separated by whitespace (spaces or newlines) share the scope that follows them. Because whitespace separates values, a case that uses a binary operator must be parenthesized, as in `(2 + 2) { ... }`.
- **Selection**: at most one branch runs, and there is no fall-through from one scope into the next. If no case matches, the `else` branch runs; without one the statement does nothing.
- **`else { ... }`** is the branch for every value no case names. It is written last, and once. A `match` with an `else` always runs one branch: when every branch leaves (`return`, `break`, `continue`, `fail`, `fault`, `fatal`), nothing after the `match` runs, so a function whose branches all return needs no `return` after it, and an owner every branch gives away is gone after it.
- **`break`**: a `match` is not a loop. `break` inside a branch leaves the enclosing loop.
- **Lowering**: integer and `enum` operands lower to a C `switch`. `Text` operands lower to a chain of `if` statements that compare the counts and then the characters (`memcmp`), tried in source order.
- **Future plans**: an expression form, and a static type-name switch over generic type arguments, resolved at compile time.
- **To be decided**: whether an `enum` match must cover every value. Today it need not.

## Inline iterators

`iter name(parameters) Type { ... }` defines an iterator with a required yield type. Member iterators use `iter me.name(...) Type`. The only invocation form is `for name = iterator(...) { ... }`; the name is scoped to the loop body. The receiver and arguments are evaluated once. Each `yield expression` evaluates its expression, binds the result, and runs the loop body before resuming the iterator. With a `ref` yield type (`iter me.each() ref Item`) the loop variable is a `ref` to the yielded storage: nothing is copied, and assigning to the variable writes the item. Otherwise the variable holds a copy. Bare `return` ends the iterator; `break` in the consuming loop ends that loop. The C backend expands the iterator at the call site. Recursive expansion is unsupported.

Integer types provide built-in iterators; see [Numerics.md](Numerics.md).

```Ez
iter countTo(n Int) Int
{
	var i = 0
	for i < n
	{
		yield i
		i = i + 1
	}
}

object Counter
{
	var me.limit Int
	init(limit Int) { me.limit = limit }
	iter me.values() Int
	{
		for i = countTo(me.limit) { yield i }
	}
}
```

- `iter` declares an iterator; it is not a function and cannot be called outside a `for name = ...` loop.
- `yield value` is only valid inside an `iter` body. An iterator may contain any number of `yield` statements and may consume other iterators.
- When the consuming loop exits early (`break`, `return`, `fail`, `fault`), the iterator's own locals and any `free { ... }` scope it has open are cleaned up as on a `return`.
- An `iter` body must be total ([Errors.md](Errors.md)).

## `all` loops

See [ECS.md](ECS.md).

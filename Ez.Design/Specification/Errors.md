# Error handling

Part of the [Ez language specification](../Overview.md).

> **Review:** this chapter was written from the error-handling plans when they were removed, and has not been reviewed as specification text. The phases it describes are implemented and tested (`Ez.Tests/Pass/Lifetime`). Remove this note once the chapter has been read through.

The C lowering of these rules is in [CallingConventions.md](CallingConventions.md).

## Outcomes

| Outcome | Meaning | Handling |
|---|---|---|
| Success | The call completed and its result is available. | A successful optional result may still be `nil`. |
| `fail` | Expected failure, no payload. | Must be handled at the call site with `!?`. Use `!? fail` to pass it on. |
| `fault <error>` | Recoverable failure carrying one owned error. | Handle with `!!`; otherwise it propagates after scope cleanup. |
| `fatal <message>` | Unrecoverable. | Writes out what the program has printed so far, prints the message to stderr and calls `abort()`. No cleanup, no finalizers. |

- `fail` never carries a value. `fault` requires an error value and is the only way to raise one. There is no `fault "text"` shorthand and no built-in message error.
- *Total* means no `fail` or `fault` can escape. A total function may still call `fatal`.
- A function may both fail and fault. `!?` never catches a fault; `!!` never catches a fail.
- Must be total: `fini`, operator overloads, `iter` bodies, global initializers, and `struct`/`union` initializers. A function that *returns* a struct may fail; use one as a factory when building a struct can fail.
- Cleanup never lets a fault escape. Code called from cleanup may raise and handle faults internally.
- A `for` body consuming an iterator may exit with `fail` or `fault`; it runs the same yield cleanup as `return`.
- Owners alive at a `fail` or `fault` are dropped, as they are at a `return`.

## Operators

- `a ?? b`: evaluates `b` only when `a` succeeded with an invalid value (`false`, `nil`, or a stale weak reference). The right side is a value or a path-ending statement; on a `Bool` a value must be a `Bool`.
	- On an optional borrow of an inline value the choice is made between the two borrows, so `ref x = a ?? b` binds the original. Both sides must be addressable for a `ref` binding.
- `a !? b`: evaluates `b` only when `a` failed. The right side is a value, a path-ending statement (`return`, `break`, `fail`, `fault`, `fatal`), or a block that ends the path.
- `a !! e SetupError { ... }`: runs when `a` faulted with exactly that error type. Clauses are tried in source order; an unmatched fault propagates.
- `!! { ... }`, `!! fatal ...` and `!! fault ...` catch every fault and must come last. A replacement fault destroys the old error after the new one is built.
- A `!!` handler in a value position must end the path. In statement position it may fall through.
- The binding `e` is borrowed for the handler body and cannot escape. The error is destroyed when the handler exits.
- A variable declared from a handled expression is initialized only where every surviving path produced a value.

```Ez
var count = parse(text) !? 0
var mesh = Mesh(device, path) !? fail

var x = setup()
	!! e SetupError { IO.printf("Setup: %s\n", e.message) return }
	!! fatal "crash"
```

### Precedence

`!?`, `??` and `!!` share one left-associative level, above assignment and below `or`. Each handler applies to everything on its left.

| Source | Meaning |
|---|---|
| `a !? b ?? c` | `(a !? b) ?? c` |
| `a ?? b ?? c` | `(a ?? b) ?? c`; `c` still runs only when needed |
| `x = load(p) + 1 !? 0` | `x = ((load(p) + 1) !? 0)` |
| `a ?? b !? c` | `(a ?? b) !? c`; write `a ?? (b !? c)` to handle only `b` |
| trailing `!!` chain | covers the whole expression before it |

### Syntax notes

- Block handlers inside an `if` or `for` condition clash with the body brace. Parentheses are required there.
- Reserving `!?` and `!!` rules out a future suffix `x!` operator. Prefix `!x` stays.
- The validity test shared by `??` and conditions is in [ControlFlow.md](ControlFlow.md).

## Effects

- Each function has two inferred effects: *may fail* and *may fault*. They are computed over direct calls, including recursion.
- `!?` removes the incoming fail and keeps the effects of its right side. A typed `!!` keeps *may fault*. A catch-all removes it unless the handler itself faults.
- Aliases and forwarding initializers take the effect of their target.
- A generic function has one inferred effect, the union over its specializations.
- Effectful functions cannot be used through traits, function values or `@C` yet.
- The effect is part of a function's C signature. A body change in one module can therefore change a signature other modules call; use `-rebuild` when the state of the build cache is uncertain.

## Fallible `init`

An `init` may `fail`. Inside a fallible `init`, owning fields of `me` are tracked like locals:

- At each failure exit, exactly the owning fields assigned on every path to that point are cleaned up.
- An owning field assigned on only some paths to a failure exit is a compile error, as for locals.
- Non-owning fields (numbers, structs, raw pointers) are not tracked.
- A default the compiler wrote before the failure (when `me` was used as a whole, see "Full setup" in [Construction.md](Construction.md)) counts as assigned. A base part built by the base type's `init()` counts as built.

| Storage | On failure |
|---|---|
| `piece`, `tuple` | Initialized owning fields are cleaned up. The destination stays uninitialized for the caller. |
| `aspect` | Fields are cleaned up. The enclosing entity `init` fails and the row is never published. |
| `object` | Fields are cleaned up. The storage goes on the type's dead list and `genID` is incremented, in case `me` was stored weakly during `init`. |
| `entity` | Fields and aspect values are cleaned up. The reserved slot is removed with the usual swap-remove. |
| `memory` | Before `me.base(size)`: nothing to release. After: the allocation is released. |

- `fini` does not run for an instance whose `init` failed.
- Base call `me.base(args)`: if the base fails, the derived fields assigned so far are cleaned up. If the derived `init` fails after the base succeeded, the base is fully destroyed, including its `fini`.
- Delegating call `me(args)`: if the `init` it runs fails, that `init` has cleaned up what it built, and the delegating `init` fails with nothing more to release. After it succeeds, every field counts as assigned.
- An `all` loop inside an entity `init` can reach the entity being built; it counts as a use of `me` as a whole ("Full setup" in [Construction.md](Construction.md)).

```Ez
var pipe = Pipeline(context, shaders) !? {
	SDL.log("Could not create pipeline: %s", SDL.getError())
	return false
}
```

## Error types

- `error` is a dedicated type category: a fixed-size heap instance with a single owner, no weak references and no `genID`. See [Types.md](Types.md).
- A typed handler matches the exact error type. This holds for an error with a base too ([Types.md](Types.md), "`error`"): with `error Missing Problem`, a fault of `Missing` is caught by `!! e Missing` and by a catch-all, and not by `!! e Problem`. This is by design for now. Checking that every fault a program can raise is handled somewhere before the entry point is planned and not implemented, and base-type matching may be reconsidered with it.

```Ez
error SetupError
{
	var me.issue Int
	var me.message Text
	init(issue Int, message Text) { ... }
}
```

## Entry point

An unhandled fault that reaches the entry point prints the error's type name to stderr, destroys the error, runs normal Ez cleanup and exits nonzero. An error with a `Text` field named `message`, its own or of a base, has it printed after the name when it is not empty: `Unhandled fault: Problem: Could not open data.txt`. `Problem` of the library is such an error. A `fail` escaping the entry point is a compile error.

## Raw C resources

Hand-written frees of raw C resources leak when a call in between faults. This is expected: hand-written C-style code stays as written and its author is responsible for cleanup. Wrap such resources in a `memory` or `object` type with `fini`.

## Deferred

- Re-raising a caught error; `!!` handlers that produce a value.
- Source file and line in errors.
- Effect declarations for traits, function values and `@C`.
- Chaining errors ("caused by").
- Rejecting, by analysis, conditions that would let two errors of the same kind be pending at once.

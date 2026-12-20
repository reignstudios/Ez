# Bindings, parameters and returns

Part of the [Ez language specification](../SPEC.md).

A binding keyword says what a name does with the value it refers to: `def` is a compile-time constant, `var` owns, `ref` borrows, and `out` (with its parameter form `in`) carries ownership across the stack.

## `def`

- **Model intent**: Compile-time constant values.
- **Function type parameters**: A bare uppercase parameter declares a type slot, as in `func identity(T, value T) T`. Callers supply a concrete type explicitly, as in `identity(Int, 42)`. Type arguments select a specialization and are omitted from the runtime signature.
- **Function and initializer parameters**: `func add(x Int, def y Int) Int` and `init(def value Int)` specialize on the literals supplied to their `def` slots. These parameters are read-only and are omitted from the generated runtime signature.
- **Initializer**: A compile-time value: a literal, a parenthesized compile-time value, or a non-assignment operator expression whose operands are all compile-time values. Calls and binding references are excluded. Allowing references to other `def` constants is planned. An `@extern` declaration can omit the initializer.
- **Allowed types**: `struct` (with `@integer(signed)` or `@decimal`), `enum` values

## `var`

- **Model intent**: Owning binding. A weak (`!`) type cannot be written on a `var`; it only arrives through a generic type argument.
- **Allowed types**: `enum`, `union`, `struct`, `object`, `aspect`, `piece` (field **only**), `tuple`, `trait`
- **Additional Notes**: 
	- Allowed for locals, globals, and type fields (`var me.field`).
	- Local owning `var` bindings cannot transfer ownership and **always** invoke destruction at every scope exit (end of block, `return`, `break`).
	- Assigning to an owning `var` local destroys the owner it held. The new value is fully evaluated first, so it may read the old owner, and a failing value (`!?`) leaves the old owner in place. A local that is assigned on only some paths to the assignment is tested at run time.
	- Assigning to an owning heap field, or to an optional (`?`) owning global, also destroys the owner it held, after the new value is fully evaluated. The first assignment to a field inside an `init` replaces nothing.
	- The assigned value must be a fresh owner: a constructor or `out` result, `copy other`, or `take other`. A plain `owning = other` is not a special case. It is accepted only where the `take` can be implied, which requires `other` to be an `out` local or `in` parameter that is not read again before it is reassigned. Naming another `var` local or a borrowed parameter is an error, since it would leave two owners.

> **Review:** the allowed-types list conflicts with [Types.md](Types.md) in three places. It lists `piece` as "field only", while the `piece` entry describes owning `var` locals and globals. It lists `aspect`, while the `aspect` entry says an aspect cannot be bound strongly via `var` (an aspect field of an `entity` is written `var me.life Life`, so the intent is probably "field of an entity only"). It omits `memory` and `error`.

## `ref`

- **Model intent**: Non-owning binding: a stack borrow (`ref x T`) or a weak reference (`ref x T!`).
- **Allowed types**: `enum`, `union`, `struct`, `object`, `entity`, `aspect`, `piece`, `tuple`, `trait`
- Can be used with **all** types (including `struct`, `object`, `entity`, `aspect`, and `enum`).
- **Additional Notes**: 
	- Never transfers ownership and **never** auto-frees at scope exit.
	- An unmarked `ref` has zero runtime overhead (no Generation ID check) and is valid **only** on the stack (never on type fields except `tuple`).
	- A weak `ref T!` is also valid on globals and type fields. It stores a Generation ID and must be checked against `nil` before use.

## `out`

- **Model intent**: Strict owning stack binding.
- **Allowed types**: `object`, `tuple`
- **Additional Notes**: 
	- Valid **only** on the stack (never on type fields except `tuple`).
	- Never auto-frees at scope exit.
	- Ownership must be explicitly transferred (`take`) or destroyed (`free`) before scope exit.
	- Never auto-frees on assignment either: an `out` local or `in` parameter that still holds an owner must be taken or freed before it is assigned again.

> **Review:** `out`, the `in` parameter and the `out T` return all list `object` and `tuple` only. The `piece` entry allows `in`/`out`, "Fresh owners" below counts `memory`, `error` and `piece` constructors as owners, and `PLAN_FINAL.md` decision 5 settled that `tuple` and `piece` both allow `in`/`out`.

## Fresh owners

- A constructor of an owning type (`object`, `memory`, `error`, `piece`, `tuple`) and a call with an `out` return each produce a fresh owner. The result **must** go directly to an owning destination: a `var` or `out` binding (local, field, or global), an `in` argument, an `out` return, or `fault`. Anything else is a compile-time error, since nothing would destroy the value.
- The compiler never creates hidden temporaries to hold an owner. A fresh owner cannot be discarded as a statement (`Part(1)`), bound to a `ref`, passed to a borrowing parameter (`peek(Obj(1))`), used as a receiver (`Part(1).get()`, `make(1).id`), or returned from a function without an `out` return. Assign it to a local first.
- `entity` constructors are exempt: the ECS owns the instance, so the result is a borrow.

## Function parameters and return bindings

- **Default parameter (`x T`)**:
	- Non-owning borrow (`ref`) for pass-by-reference types: `object`, `entity`, `aspect`, `piece`, `tuple`
	- Data-copy for pass-by-value types: `enum`, `union`, `struct`, `trait`

- **`ref` parameter (`ref x T`)**: Explicit non-owning borrow.
	- **Allowed types**: **all** types.
	- Allowed as redundant explicit syntax on pass-by-reference types.

- **`in` parameter (`in x T`)**:
	- **Allowed types**: `object`, `tuple`
	- Incoming strict owning parameter (the parameter equivalent of `out`).

- **Return types (`T`, `ref T`, `out T`)**:
	- Unmodified `T` returns by value for value types or as a non-owning borrow (`ref`) for pass-by-reference types: `object`, `entity`, `aspect`, `piece`, `tuple`
	- `ref T` explicitly returns a non-owning borrow.
	- `out T` explicitly returns an owning binding.
		- **Allowed types**: `object`, `tuple`

> **Note: `piece` and `tuple` borrow by default.** Although they use inline storage, `piece` and `tuple` **SHOULD** be borrowed by default as parameters and return types: an unmodified `x T` parameter or `T` return is a non-owning borrow (`ref`), never a copy or a move. The explicit `in` / `out` keywords are **REQUIRED** to move these bindings into or out of a function.

## Definite assignment, `@unsafe` and global facts

- Locals subject to definite assignment must be assigned before being read. At a scope exit, a local that is unset on every incoming path is skipped for cleanup and produces a warning. If the local is assigned on only some incoming paths, explicitly initialize it or assign it on the remaining paths. Use `nil` for nullable types where an empty value is intended.
- `@unsafe` on a data binding opts out of its assignment and ownership-flow checks. For an owning local, this also disables automatic scope-exit cleanup; the programmer is responsible for its lifetime. The attribute does not make a non-nullable type accept `nil`.
- An ordinary internal function can rely on a direct optional global being non-`nil` on entry if every known call establishes that fact and the function does not escape as a value. A call invalidates facts about globals it may write, including writes through its callees. Calls that may destroy an owner also invalidate weak global facts.

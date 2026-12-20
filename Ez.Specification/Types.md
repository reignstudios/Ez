# Type categories

Part of the [Ez language specification](../SPEC.md).

## Overview

Every type is declared with one of these category keywords. The category fixes where instances are stored, how they are passed, and who destroys them.

| Category | Intent | Storage | Default parameter | Destruction |
|---|---|---|---|---|
| `enum` | Named integer constants | inline | copy | never |
| `union` | Overlapping data, C unions | inline | copy | never |
| `struct` | Small copyable data | inline | copy | never |
| `piece` | Inline substructure with owned fields | inline | borrow | with its owner or scope |
| `tuple` | Stack-only bundle of owners, borrows and data | inline, locals only | borrow | at scope exit |
| `object` | Single owner, weak references allowed | heap | borrow | when its owner goes away |
| `memory` | One variable-sized allocation | heap | borrow | when its owner goes away |
| `error` | Owned payload of a `fault` | heap | borrow | when its handler exits |
| `entity` | ECS-owned instance that owns aspects | heap (ECS) | borrow | explicit `free` only |
| `aspect` | ECS component of an `entity` | ECS SoA only | borrow | with its entity |
| `trait` | Polymorphism through a vtable | inline | copy | never |

The sections below are normative; the table is a summary.

## Common rules

- Non-extern, non-primitive value types require at least one instance field or a base with storage. Enums require at least one enumerator. Type aliases use the layout of their target.

## `enum`
- **Model intent**: Named integer constants.
- **Memory storage**: inline (local, global, field)
- **Memory management**: Never destructs. Forgotten when its owning `var` exits scope.
- **Parameter type**: copy (`in`/`out` **banned**)
- **Allowed members**: enum values
- **Additional notes**:
	- Lowers directly to C enum.
	- Must use `lowerCase` member names.

## `union`
- **Model intent**: Small "copy by default" data structures and GPU programming.
- **Memory storage**: inline (local, global, field)
- **Memory management**: Never destructs. Forgotten when its owning `var` exits scope. Inherently **unsafe**!
- **Parameter type**: copy (`in`/`out` **banned**)
- **Allowed members**: `init`, `func`, `def`, `var`
- **Allowed field types**: `enum`, `union`, `struct`, `object`, `trait`
- **Additional notes**: Lowers directly to C union.

## `struct`
- **Model intent**: Small "copy by default" data structures and GPU programming.
- **Memory storage**: inline (local, global, field)
- **Memory management**: Never destructs. Forgotten when its owning `var` exits scope.
- **Parameter type**: copy (`in`/`out` **banned**)
- **Allowed members**: `init`, `func`, `def`, `var`
- **Allowed field types**: `enum`, `union`, `struct`
- **Additional rules**: Only type which allows mathematical operators (`+`, `-`, etc) -- planned.
- **Additional notes**: Compiler may optimize into pass-by-reference for large structs (above cache line) **only** if not mutated within function.

## `object`
- **Model intent**: Single-owner, multi-weak-ref complex structures.
- **Memory storage**: heap instance (local, global, field)
- **Memory management**: Automatically destructed (`_free`) when its owning `var` exits scope or via `free` command (through owning binding).
- **Parameter type**: reference (`ref` default, `in`/`out` allowed)
- **Allowed members**: `init`, `func`, `def`, `var`
- **Allowed field types**: `enum`, `union`, `struct`, `piece`, `object`, `entity`, `trait`

## `entity`
- **Model intent**: ECS-owned, multi-weak-ref complex structures and `aspect` owners.
- **Memory storage**: heap instance (ECS SoA planned)
- **Memory management**: Never automatically destructed. Must be explicitly destructed (`_free`) via `free` command (through **any** binding). Its `fini` runs just before its aspects are destroyed and its ECS slot is removed.
- **Parameter type**: reference (`ref` default, `in`/`out` **banned**)
- **Allowed members**: `init`, `func`, `def`, `var`
- **Allowed field types**: `enum`, `union`, `struct`, `piece`, `object`, `entity`, `trait`, `aspect`
- **Additional rules**:
	- Cannot be bound strongly via `var` or `out`.
	- May only be referenced: a `ref` on the stack, or a weak `ref T!` binding anywhere.

> **Review:** the entries from `enum` to `entity` and from `aspect` to `trait` share one field format; `memory` below uses a different one (no model intent, parameter type, allowed members or allowed field types). No "Allowed field types" list mentions `memory` or `error`, although `struct` fields of type `Text` (a `memory` type) are used throughout the examples.

## `memory`
- **Storage**: One variable-sized heap allocation, with an implicit `Memory` header containing `next`.
- **Inheritance**: Concrete types implicitly derive directly from `Memory`. Explicit bases and further derivation are not supported.
- **Layout**: Fixed instance fields may be followed by one flexible array member. A flexible member is optional.
- **Lifetime**: Uses `_lost` for deferred destruction in `free { ... }`. Destruction releases the allocation directly; there is no `_dead` list or weak (`!`) binding.
- **Construction**: `me(size)` invokes the implicit `Memory` base constructor. `size` is the byte count beyond the `Memory` header, including the concrete type's fixed fields, any layout padding, and any trailing elements. Public constructor parameters can describe logical values such as count or capacity independently of the byte size.
- **Raw storage**: Direct construction with `Memory(size)` provides unsafe raw storage. Access to trailing elements is unchecked.

## `error`
- **Model intent**: The owned payload of a `fault`. See [Errors.md](Errors.md).
- **Memory storage**: heap instance
- **Memory management**: Single owner. Destroyed when the handler that caught it exits, or by the entry point if unhandled.
- **Inheritance**: Implicitly derives from `Ez.Error`. No further inheritance.
- **Additional rules**:
	- Cannot be weakly referenced (`!`) and has no `genID`.
	- Uses the ordinary allocator and a per-type freelist. Failing to allocate an error is fatal.

> **Review:** this entry was carried over from `PLAN_FINAL_3_ERRORS.md` (section 6); `SPEC.md` named `error` only in passing under "Fresh owners". The plan says "no inheritance beyond the implicit root `Ez.Error`", while `Ez.Library/Ez.ez` declares `error Problem Error`.

## `aspect`
- **Model intent**: ECS-component stored in efficient SoA lists directly tied to an `entity` type.
- **Memory storage**: inline (ECS SoA **only**)
- **Memory management**: Automatically destructed (`_free`) along with the `entity` which owns it. Its `fini` runs after the entity's and before the ECS slot is removed.
- **Parameter type**: reference (`ref` default, `in`/`out` **banned**)
- **Allowed members**: `init`, `func`, `def`, `var`
- **Allowed field types**: `enum`, `union`, `struct`, `piece`, `object`, `entity`, `trait`
- **Additional rules**:
	- Cannot be bound strongly via `var` or `out`.
	- May only be referenced (`ref`) on stack.
	- An `init` runs only as `me.field = Aspect(args)` directly inside the owning `entity`'s `init`, and builds the aspect in its slot. It may `fail`; handle it with `!?`. If the entity's `init` fails afterwards, the aspects already built are dropped and the row is never published.

## `piece`
- **Model intent**: Inline substructure of another type which can be passed around efficiently via zero-overhead references (`ref`).
- **Memory storage**: inline (local, global, field)
- **Memory management**: Automatically destructed (`_free`) with the enclosing owner or at the owning local `var`'s scope exit: runs `fini`, then releases owned fields. Local `out` bindings must be explicitly taken or freed.
- **Parameter type**: reference (`ref` default, `in`/`out` allowed)
- **Allowed members**: `init`, `func`, `def`, `var`
- **Allowed field types**: `enum`, `union`, `struct`, `piece`, `object`, `entity`, `trait`, `aspect` (**only** when `piece` used within `entity`)
- **Additional rules**:
	- Constructors produce an inline value whose owned fields transfer to the destination. `take` transfers ownership from an `out` local or `in` parameter and invalidates that binding.
	- Fields cannot use `ref`, `in`, or `out` bindings. Pieces containing aspects remain tied to entity storage and may only be borrowed on the stack.

## `tuple`
- **Model intent**: Stack-only transient type used to transfer ownership, references, and data as a unit.
- **Memory storage**: inline (local **only**)
- **Memory management**: Automatically destructed (`_free`) when its owning `var` exits scope: runs `fini`, then releases owned `var` fields. Any `out` fields are **required** to be explicitly handled beforehand.
- **Parameter type**: reference (`ref` default, `in`/`out` allowed)
- **Allowed members**: `init`, `func`, `def`, `var`, `out`, `ref`
- **Allowed field types**: `enum`, `union`, `struct`, `piece`, `object`, `entity`, `trait`
- **Additional rules**:
	- Can **not** appear as type fields.
	- Can **only** be on stack.

## `trait`
- **Model intent**: Used to model polymorphism. Defines vtable to be used with `object` or `entity` via the `impl` command.
- **Memory storage**: inline
- **Memory management**: Never destructs. Forgotten when its owning `var` exits scope.
- **Parameter type**: copy (`in`/`out` **banned**)
- **Allowed members**: `func`

> **Review:** `impl` appears here as the way a `trait` vtable is attached to an `object` or `entity`, and under "Type extensions" below as a way to add declarations to an existing type. The trait form is not described anywhere else.

## Type extensions

- A module-scope `impl Type { ... }` adds declarations to an existing non-generic type with a code body. The target may be module-qualified.
- An `impl` in the type's module can add instance fields, globals, constants, and functions. An `impl` in another module can add globals, constants, and functions; it cannot add instance fields, initializers, or finalizers.
- Cross-module extension functions can access the target's members through `me` and resolve module-level names in the module containing the `impl`.

## Inheritance

- Declared as `<kind> Derived Base { ... }`.
- Lowered in C by embedding `Base base;` as the **first** field of `Derived` (preserving layout across arbitrary inheritance depths without pointer-cast UB).
- Derived instances inherit base fields, methods, and operators, and implicitly upcast where a base type is expected.
- Downcast is **not** supported by design. Use `trait` for polymorphism.

- A `memory` type cannot declare a base or be used as a base. Its implicit `Memory` header is the sole exception.

## Type recursion

- Direct or indirect self-containment across inline types (`struct`, `union`, `piece`) or non-marked strong `object` fields (`var me.field T`) is **banned** to prevent infinite layout or ownership recursion.
- Recursive type graphs must break cycles using a nullable or raw type mark (`?`, `!`, or `*`).

## Type aliases and generic parameters

- A type alias names a type, optionally supplying type names or forwarding its own generic parameters, as in `struct WithInt<T> = Pair<T, Int>`.
- A generic type may declare value parameters, as in `struct Box<T, def value Count>`. Supply a compatible literal (including a negative numeric literal) in a value slot, as in `Box<Int, 3>`. An enclosing generic type may forward one of its value parameters to another generic type. The parameter is read-only and has no runtime storage. Assignments that depend on a type parameter are checked when the type is specialized.

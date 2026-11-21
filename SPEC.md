# Ez Language Specification (Draft)

## Naming & Modules
- **UpperCase** identifiers denote types and modules.
- **lowerCase** identifiers denote variables, fields, parameters, functions, enum values, and value constants.
- Each `.ez` source file defines a module matching its file name; sibling files in a directory share a package/namespace hierarchy.

## Type Categories
- **`enum`**: Named integer constants (must use `lowerCase` member names).
- **`struct`**: Inline value type. Zero runtime overhead. Stored by value unless marked as pointer (`*`). Passed by copy unless marked as pointer (`*`) or optional (`?`). Compiler may optimize into pass-by-reference for large structs (above cache line) if not mutated within function. Cannot be used with weak (`!`) bindings.
- **`object`**: Heap-allocated single-owner reference type. Passed and stored by pointer. Supports runtime-checked weak (`!`) bindings. Automatically destructed (`_free`) when its owning `var` exits scope.
- **`entity`**: Heap-allocated ECS instance with **zero** user ownership (owned by the ECS runtime). Supports runtime-checked weak (`!`) bindings. Cannot be bound strongly via `var` or `out`; may only be referenced (`ref`) on stack or weak (`!`) bindings.
- **`aspect`**: ECS component data stored in contiguous SoA arrays. Cannot define `init` constructors or be instantiated/copied outside of an `entity` (which is the only place allowed to define owning `aspect` members). Everywhere else (stack variables, function parameters, `all` loops, return values) `aspect` works exclusively via zero-overhead `ref` borrows. Cannot be bound with `var`, `out`, `in`, or `!` outside an `entity`.
- **`tuple`**: Stack-bound aggregate intended for multi-value ownership transfer (planned). Is the only type which can hold `ref` and `out` member bindings as the instance itself is bound by the same rules which those bindings use for safety.
- **`trait`**: Defines a set of functions used for polymorphism (planned). Instance of a trait are a fat-pointer to the instance and it's vtable implimentation.

## Inheritance
- Declared as `<kind> Derived Base { ... }`.
- Lowered in C by embedding `Base base;` as the **first** field of `Derived` (preserving layout across arbitrary inheritance depths without pointer-cast UB).
- Derived instances inherit base fields, methods, and operators, and implicitly upcast where a base type is expected.
- Downcast is not supported by design.

## Type Marks
- **`T?`**: Optional (nullable) binding.
- **`T!`**: Weak binding checked via Generation ID at runtime. Valid **only** on `object` and `entity` types. Requires validity check before member access.
- **`T*`**: Raw C pointer (for C interop / manual buffers; not managed by automatic destructors).

## Variable & Field Bindings
- **`def`**: Compile-time constant (`lowerCase`, inlined at use sites).
- **`var`**: Owning binding (unless marked `!`). Allowed for locals, globals, and type fields (`var me.field`). Local owning `var` bindings cannot transfer ownership and **always** invoke destruction at every scope exit (end of block, `return`, `break`).
- **`ref`**: Non-owning stack borrow. Can be used with **all** types (including `struct`, `object`, `entity`, `aspect`, and `enum`). Zero runtime overhead (no Generation ID check). Valid **only** on the stack (never on type fields except `tuple`). Never transfers ownership and **never** auto-frees at scope exit.
- **`out`**: Strict owning stack binding. Valid **only** on the stack (never on type fields except `tuple`). Can **only** be used with `object` types. Never auto-frees at scope exit; ownership must be explicitly transferred (`take`) or destroyed (`free`) before scope exit.

## Function Parameters & Return Bindings
- **Default parameter (`x T`)**: Non-owning borrow (`ref`) for reference types (`object`, `entity`, `aspect`); pass-by-value for value types (`struct`, `enum`, `tuple`).
- **`ref` parameter (`ref x T`)**: Explicit non-owning borrow. Valid with **all** types (passes value types by reference; allowed as redundant explicit syntax on `object`, `entity`, and `aspect`).
- **`in` parameter (`in x T`)**: Incoming strict owning parameter (the parameter equivalent of `out`). Valid **only** with `object` types.
- **Return types (`T`, `ref T`, `out T`)**: Unmodified `T` returns by value for value types or as a non-owning borrow (`ref`) for `object`, `entity`, and `aspect`. `ref T` explicitly returns a non-owning borrow. `out T` transfers ownership of a returned `object` instance to the caller (valid **only** with `object` types).

## Ownership Operations
- **`copy <target>`**: Produces a deep copy of `<target>` without transferring ownership of the source. Valid on `object` and value (`struct`, `enum`) types: recursively deep-copies owned `object` fields (preserving `nil` on optional `?` fields) while shallow-copying value fields, weak (`!`) bindings, and raw (`*`) pointers.
- **`take <target>`**: Transfers ownership out of `<target>` into another binding, call, or return. Valid on `out` locals, `in` parameters, and optional (`?`) strong-owned `object` member fields (`var me.field T?`). Invalidates `in`/`out` locals at compile time with zero runtime overhead, and nulls out (`nil`) optional member fields at runtime.
- **`free <target>`**: Explicitly runs the destructor and releases heap memory. On local bindings, valid only on `out` bindings (for `object` types) **or** any `entity` reference.
- **`free { ... }`**: Defines a scope inside which other `free <target>` calls will be delayed to the end it's scope. Works by having two static "free list" roots for each heap type: one for 'LOST' and one for 'DEAD'. Heap types have a header with `next` pointer and Generation ID. When an object is lost (by 'drop' or explict `free` call) it is placed on either the LOST-list (when inside a 'free-scope') or DEAD-list (when outside). At free-scope end LOST-list is destructued (Generation IDs incremented) then appened to DEAD-list (available for reuse on next allocation).

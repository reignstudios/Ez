# Bindings, parameters and returns

Part of the [Ez language specification](../Overview.md).

A binding keyword says what a name does with the value it refers to: `def` is a compile-time constant, `var` owns, `ref` borrows, and `out` (with its parameter form `in`) carries ownership across the stack.

## `def`

- **Model intent**: Compile-time constant values.
- **Where**: at module level, inside a type (read as `Type.name`), and inside a function body. A `def` is declared `def name = value` or `def name Type = value`, and cannot be assigned again.
- **Function type parameters**: A bare uppercase parameter declares a type slot, as in `func identity(T, value T) T`. Callers supply a concrete type explicitly, as in `identity(Int, 42)`. Type arguments select a specialization and are omitted from the runtime signature. A type parameter may be followed by a constraint, as in `func show(T Drawable, item T)`, with the rules of a constrained type parameter of a generic type ([Types.md](Types.md), "Type aliases and generic parameters"): the type argument must fit, and `item` has the functions of the trait.
- **A parameter that declares its type parameter**: `func show(shape <T>)`, or with a constraint `func show(shape <T Drawable>)`. The call writes the value only, `show(sprite)`, and the type argument is the type of that argument without its marks (`?`, `!`, pointers). Everything else is as for a type parameter written on its own: the function is specialized for each type, and a constraint has the same rules.
	- The type parameter is declared where it is written. Parameters after it and the result may use it, as in `func larger(a <T Shape>, b T) T`.
	- The type is never written at the call: `show(Sprite, sprite)` is an error for this form.
	- The parameter may be `ref` or `in`. A `def` parameter and the variable of an `all` loop cannot declare a type parameter.
	- These are the three forms of a generic function, and each call matches its declaration argument for argument: `func example(def x Int)` is called `example(123)`, `func example(T)` is called `example(Int)`, and `func example(x <T>)` is called `example(value)`. A function has no `<T>` list after its name.
- **Function and initializer parameters**: `func add(x Int, def y Int) Int` and `init(def value Int)` specialize on the literals supplied to their `def` slots. These parameters are read-only and are omitted from the generated runtime signature.
- **Initializer**: A compile-time value: a literal, a parenthesized compile-time value, or a non-assignment operator expression whose operands are all compile-time values. Calls and binding references are excluded. Allowing references to other `def` constants is planned. An `@C` declaration can omit the initializer.
- **Allowed types**: numbers and `Bool` (a `struct` with `@integer(signed)`, `@decimal` or `@boolean`), characters, `enum` values, and a `Text` literal that is not a formatted literal ([Types.md](Types.md#text)).

## `var`

- **Model intent**: Owning binding. A weak (`!`) type cannot be written on a `var`; it only arrives through a generic type argument.
- **Allowed types**: `enum`, `union`, `struct`, `object`, `memory`, `error`, `piece`, `tuple`, `trait`, and `aspect` (as a field of an `entity` **only**)
- **Additional Notes**: 
	- Allowed for locals, globals, and type fields (`var me.field`). This includes `piece`, which is no longer limited to fields. A `tuple` remains local-only.
	- Local owning `var` bindings cannot transfer ownership and **always** invoke destruction at every scope exit (end of block, `return`, `break`).
	- Assigning to an owning `var` local destroys the owner it held. The new value is fully evaluated first, so it may read the old owner, and a failing value (`!?`) leaves the old owner in place. A local that is assigned on only some paths to the assignment is tested at run time.
	- Assigning to an owning field (an `object`, `entity` or `piece` field, or a field of a generic type bound to one of those), or to an optional (`?`) owning global, also destroys the owner it held, after the new value is fully evaluated. A `var` field of a `tuple` does the same; an `out` field of a `tuple` is not dropped for you and must be taken or freed before it is assigned again. The first assignment to a field inside an `init` replaces nothing.
	- The assigned value must be a fresh owner: a constructor or `out` result, `copy other`, or `take other`. A plain `owning = other` is not a special case. It is accepted only where the `take` can be implied, which requires `other` to be an `out` local or `in` parameter that is not read again before it is reassigned. Naming another `var` local or a borrowed parameter is an error, since it would leave two owners.

## `ref`

- **Model intent**: Non-owning binding: a stack borrow (`ref x T`) or a weak reference (`ref x T!`).
- **Allowed types**: **all** types (including `struct`, `object`, `memory`, `error`, `entity`, `aspect`, and `enum`).
- **Additional Notes**: 
	- Never transfers ownership and **never** auto-frees at scope exit.
	- An unmarked `ref` has zero runtime overhead (no Generation ID check) and is valid **only** on the stack (never on type fields except `tuple`).
	- A weak `ref T!` is also valid on globals and type fields. It stores a Generation ID and must be checked against `nil` before use.
	- **A `ref` holds an address, in every type category.** `r = other` re-aims it and never writes the value it referred to, whether the type is a `struct` or an `object`. The right side must therefore be a place (a variable, field or element), or `nil` for an optional `ref`.
	- The value a `ref` of an inline type (`struct`, `enum`, `union`, `piece`, `tuple`, a number) refers to is written `r[]`: `r[] = value` assigns it, `r[] += 1` updates it, and `r[]` reads it. A plain read (`var v = r`, `r.x`, `r + 1`) and a field assignment (`r.x = 1`) go through the reference as before. `r[]` is not available on a `ref` of a heap type, where an instance is not a value. See "Assignment" below.
	- A compound assignment directly on a `ref` of an inline type (`r += 1`) is an error for the same reason `r = r + 1` is one: write `r[] += 1`.
	- A `ref` cannot be re-aimed at a local declared in a scope inside the one that declares the `ref`.
	- A local `ref` aimed at an item of a collection through its index operator (`ref t = names[i]`) points into the collection's item array. It cannot be used after a call, in the same function, that may move the items of that collection, until it is re-aimed. A method moves the items of its receiver when it assigns a pointer field of `me` (`List.add`, `List.reserve`). Any function moves the items of a collection that it reaches from `me` or from a parameter and passes on to a function that moves them: `refill(list)` moves the items of `list` when `refill` calls `list.add`, and `world.spawn()` moves the items of `world.things` when `spawn` calls `me.things.add`. This is followed through any number of calls. Assigning the collection as a whole moves its items too. A loop body is checked twice, so a `ref` bound before the loop is caught on the next pass. The check does not see a `ref` from a function result (`first()`, `last()`) or a loop variable, nor a collection that a function reaches some other way than through `me` or a parameter (a global, a stored reference): those remain the programmer's care.
	- A `ref` of an inline type that was aimed at an `out` local or `in` parameter (or at a field inside one) cannot be used after that owner is moved or freed: the record it points at has gone. The check considers every place the `ref` was aimed at in the function, so re-aim a fresh `ref` if one of them is still valid.

## `out`

- **Model intent**: Strict owning stack binding.
- **Allowed types**: `object`, `memory`, `error`, `piece`, `tuple`
- **Additional Notes**: 
	- Valid **only** on the stack (never on type fields except `tuple`).
	- Never auto-frees at scope exit.
	- Ownership must be explicitly transferred (`take`) or destroyed (`free`) before scope exit.
	- Never auto-frees on assignment either: an `out` local or `in` parameter that still holds an owner must be taken or freed before it is assigned again.

An optional mark (`T?`) cannot be combined with `in` or `out` on a `piece` or `tuple`; see [TypeMarks.md](TypeMarks.md).

## Assignment

`=` assigns the binding or place on its left. What that means depends only on what the left side is, never on the type's category.

| Left side | Holds | `x = v` |
|---|---|---|
| `var`, `out`, `in` | a value or an owned instance | assigns the value, or replaces the owner |
| `ref` and weak `ref` | an address | re-aims it. Never stores through. |
| `T*` | an address | re-aims it |
| `me` in a `struct` | the value | assigns the whole value |
| a place: `a.b`, `list[i]`, `r[]`, `p[]` | the field, element or referred value | assigns it |

- `x[]` is the value a reference points at. It is valid on an instance pointer (`T*`, see [TypeMarks.md](TypeMarks.md)) and on a `ref` of an inline type, including a borrowed parameter and a loop variable yielded by reference (`for item = list.each() { item[] = 0 }`).
- `r[] = value` on a `ref` to a `piece` or `tuple` replaces it: the value must be a fresh owner, and the old value is dropped once the new one is complete. This is not yet done in a generic body where the type is a parameter.
- A `ref` bound to a field that the module cannot write ([Modules.md](Modules.md)) cannot be assigned through.
- A `const` `ref` can be re-aimed; `r[] = value` on it is an error.

## Fresh owners

- A constructor of an owning type (`object`, `memory`, `error`, `piece`, `tuple`) and a call with an `out` return each produce a fresh owner. The result **must** go directly to an owning destination: a `var` or `out` binding (local, field, or global), an `in` argument, an `out` return, or `fault`. Anything else is a compile-time error, since nothing would destroy the value.
- The compiler never creates hidden temporaries to hold an owner. A fresh owner cannot be discarded as a statement (`Part(1)`), bound to a `ref`, passed to a borrowing parameter (`peek(Obj(1))`), used as a receiver (`Part(1).get()`, `make(1).id`), or returned from a function without an `out` return. Assign it to a local first.
	- **Exception:** a new `Text` may be an operand, an argument to a borrowing parameter, or the value of a `ref` declaration. See [Types.md](Types.md#text).
- `entity` constructors are exempt: the ECS owns the instance, so the result is a borrow.

## Function parameters and return bindings

- **Default parameter (`x T`)**:
	- Non-owning borrow (`ref`) for pass-by-reference types: `object`, `memory`, `error`, `entity`, `aspect`, `piece`, `tuple`, and a `trait` ([Types.md](Types.md), "`trait`")
	- Data-copy for pass-by-value types: `enum`, `union`, `struct`

- **`ref` parameter (`ref x T`)**: Explicit non-owning borrow.
	- **Allowed types**: **all** types.
	- Allowed as redundant explicit syntax on pass-by-reference types.

- **`in` parameter (`in x T`)**:
	- **Allowed types**: `object`, `memory`, `error`, `piece`, `tuple`
	- Incoming strict owning parameter (the parameter equivalent of `out`).

- **Return types (`T`, `ref T`, `out T`)**:
	- Unmodified `T` returns by value for value types or as a non-owning borrow (`ref`) for pass-by-reference types: `object`, `memory`, `error`, `entity`, `aspect`, `piece`, `tuple`
	- `ref T` explicitly returns a non-owning borrow.
	- A borrow of an inline type (`ref` of a value type, or an unmarked `piece` or `tuple`) is returned as the address of its storage. Returning a borrow of a local of the function is an error, since the local is destroyed on return.
	- The same holds for a borrow that is carried out: a result that holds a borrow of a local, or of an `in` parameter, is an error. A result holds such a borrow when it is a `tuple` with a `ref` field that was constructed from the local (`return View(it)`), or the result of a function that may return a borrow of what it was given (`return same(it)`, `return box.peek()` for a local `box`). What a function's result may borrow is known per parameter and for `me`, and is followed through any number of calls and through `ref` locals. A function without a body is taken to return a borrow of every parameter it receives by reference. An `out` result moves its own storage to the caller, so only the borrows it holds are checked, and what an `in` parameter holds came from the caller and may be handed back.
	- `out T` explicitly returns an owning binding.
		- **Allowed types**: `object`, `memory`, `error`, `piece`, `tuple`

- **Generic parameter types (`in item Item`, `out Item`)**: When the type of an `in` parameter or `out` return is a generic parameter, each specialization decides what it means. With an owning type argument (`object`, `memory`, `error`, `piece`, `tuple`) it is an ordinary `in` or `out` and moves the owner. With any other type argument (a value type, a weak reference, a raw pointer) there is no owner to move, so the value is passed or returned by value and the caller follows the rules of a plain parameter or result. Inside the generic body the binding is treated as an owner either way: it must be taken or freed.

> **Note: `piece` and `tuple` borrow by default.** Although they use inline storage, `piece` and `tuple` **SHOULD** be borrowed by default as parameters and return types: an unmodified `x T` parameter or `T` return is a non-owning borrow (`ref`), never a copy or a move. The explicit `in` / `out` keywords are **REQUIRED** to move these bindings into or out of a function.

## Definite assignment, `@unsafe` and global facts

- Locals subject to definite assignment must be assigned before being read. At a scope exit, a local that is unset on every incoming path is skipped for cleanup and produces a warning. If the local is assigned on only some incoming paths, explicitly initialize it or assign it on the remaining paths. Use `nil` for nullable types where an empty value is intended.
	- This covers a local of a number type, a `Bool`, an `enum`, a pointer, an `object`, `entity`, `memory` or `error` type, and a `piece`. A `piece` is a value only once an `init` built it, so `var items List<Int>` followed by `items.add(4)` is an error: write `var items = List<Int>()`, or assign the local on every path before it is used.
	- **A local of a `struct`, `union` or `tuple` declared without a value** (`var spot Spot`) may be filled piece by piece, so its rule is looser. It is not read before the first of these, on every path: an assignment to it or to a part of it, a call it is lent to as a `ref` or pointer argument, a call on it of a function that gives nothing back, and a `ref` or pointer aimed at it. After that it counts as assigned as a whole; which fields were set is not followed. A type without fields, a type of C and an `@unsafe` local are not checked.
	- A local of a `struct`, `union` or `tuple` type, and of an external (`@C`) type, is not covered yet: it may be filled field by field or by a C call (`TODO.md`).
- **A field takes no value where it is declared.** `var me.size Int = 2`, also on a field of a node, is an error: a field gets its value in an `init`, and a field an `init` leaves out gets its default ([Construction.md](Construction.md)).
- `@unsafe` on a data binding opts out of its assignment and ownership-flow checks. For an owning local, this also disables automatic scope-exit cleanup; the programmer is responsible for its lifetime. For an owning field it does the same: the field is not destroyed with its instance and assigning to it drops nothing, `take` moves the value out of it without requiring `?` and leaves the storage as it was, and `free` destroys it in place. The type's own code (usually its `fini`) must track whether the field still holds a value. The attribute does not make a non-nullable type accept `nil`.
- `@unsafe` on a `func`, `init` or `fini` marks its body as unsafe code: `func me.grow() @unsafe { ... }`. Unsafe code may cast away `const` ([TypeMarks.md](TypeMarks.md), "Casts"). The attribute covers the body only; it says nothing to callers, and a function called from unsafe code is checked as usual.
- An ordinary internal function can rely on a direct optional global being non-`nil` on entry if every known call establishes that fact and the function does not escape as a value. A call invalidates facts about globals it may write, including writes through its callees. A call through a trait counts as a call of every function that implements it.
- **What a `free` ends.** A checked weak reference needs its check again only after something it may point at was destroyed. Which statements those are is in [What a `free` ends](#what-a-free-ends).

## What a `free` ends

A checked weak reference needs its check again only after something it may point at was destroyed. The compiler knows which types a statement can destroy:

- A `free` of a value of an entity type: that type. Through a trait (`free owner` with `owner Spaceship`): the entity types that implement it. Through the owner of an `all` loop: of those, only the types the loop can visit, so the ones that have its aspects.
- A drop of an owned value (a local at the end of its scope, a value replaced by an assignment, a `free`): its type.
- With each destroyed type: the types it owns through its fields and type arguments, and whatever its `fini` and `free` destroy in turn. A `union` never destructs and holds no owner ([Types.md](Types.md), "`union`"), so one that goes destroys nothing.
- A call: what the called function can destroy, through its callees too.
- **A function of a generic type destroys what the type arguments of its receiver own.** Where `List<Item>.clear()` drops a value of `Item`, a call `names.clear()` on a `List<Text>` destroys a `Text`, and a call on a `List<Ship>` a `Ship` with what it owns. The same holds for the value a destructor runs for (a local `List<Text>` that ends) and for the type a constructor names. A type argument that is weak (`Some<Bind!>`) owns nothing. Inside a function of a generic type, a value of a parameter of that type may be anything.
- A weak reference of type `T` may point at a destroyed type `D` when `D` is `T`, derives from `T`, or is a base of `T`. A weak reference of a trait type may point at anything.
- Where the compiler cannot tell, every weak reference needs its check again: an owned value of a trait type, a value of a type parameter of a function (`func swap<T>`), a generic type that is named without its arguments or is a base of the destroyed type, a consuming `take`, a function the compiler cannot see into, and a type nested deeper than 16 levels.

So after a loop frees ships, `camera` stays checked when a `Camera3D` is not a ship: `all owner Spaceship, hull Hull { free owner }` cannot end it, and neither can clearing a list of names. Inside one function this holds for a weak local or global variable; a checked field path (`me.target`) still needs its check again after any `free`.

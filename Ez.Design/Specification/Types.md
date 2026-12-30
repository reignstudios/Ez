# Type categories

Part of the [Ez language specification](../Overview.md).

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
| `memory` | One variable-sized allocation, no weak references | heap | borrow | when its owner goes away |
| `error` | Owned payload of a `fault` | heap | borrow | when its handler exits |
| `entity` | ECS-owned instance that owns aspects | heap (ECS) | borrow | explicit `free` only |
| `aspect` | ECS component of a host (an `entity`, or an `object` or `piece` that declares one) | ECS SoA only | borrow | with its host |
| `trait` | A set of functions that types implement | none | | |

The sections below are normative; the table is a summary.

## Common rules

- Non-extern, non-primitive value types require at least one instance field or a base with storage. Enums require at least one enumerator. Type aliases use the layout of their target.
- **Members.** Each category lists its "Allowed members". `var` is an instance field (`var me.x T`, or several of one type as `var me.x|y|z T`, see "Fields declared together"); in a type it is also how a type-level global is written. `iter` is a member iterator ([ControlFlow.md](ControlFlow.md)), `fini` a finalizer ([Construction.md](Construction.md)) and `copy` a user-written copy ([Ownership.md](Ownership.md)).
- **`entity` in a field list** means a weak reference field (`ref me.target Ship!`). An entity is never strongly owned, so `var me.ship Ship` is an error in every category.

## Fields declared together

```ez
struct V3D<T>
{
	var me.x|y|z T
}
```

- **`var me.x|y|z T` declares the fields `x`, `y` and `z`**, each exactly as `var me.x T` would, in that order, and marks them as declared together. A type has them as fields in every other respect.
	- Each name is one letter, and none is written twice. The line has one type and no value.
	- It is written in a type, with `me`.
- **A swizzle reads several of them at once.** `v.zy` is a value made of `v.z` and `v.y`, in the order written. A field may be named twice (`v.xx`), and more fields may be named than the type has (`v.xyx`).
	- A name is a swizzle when the type has no member and no path name of that name, it has two letters or more, and every letter is a field of one line of fields declared together.
	- **Its type is found, not written**: the type in the module of `v`'s type whose own fields declared together are that many, of that type. For `x|y|z T` in `V3D<T>`, `v.xy` is the `V2D<T>` that declares `x|y T`, and `v.zyx` is a `V3D<T>`. It is an error when no type of the module fits, and when two do.
	- The value is built with the `init` of that type that takes one argument for each field.
	- What is before the swizzle is read once for each letter, so it is a name or a path of names: `me.xy`, `ship.place.position.xz`. A computed value (`make().xy`, `(a + b).xy`) is computed once and can be read this way; writing its swizzle is an error, since it would change a copy.
	- A function of the value is called on it as on any value: `v.xy.dot(other)`.
- **A swizzle is written as a whole**: `v.xy = other` assigns `v.x` and `v.y` from a value of the swizzle's type, and `v.xy *= 2` is `v.xy = v.xy * 2`, for `+=`, `-=`, `*=` and `/=`.
	- The value is read whole before any field is written, so `v.xy = v.yx` swaps the two.
	- A swizzle that names a field twice cannot be written.
	- Each field is written under the rules of writing it alone ([Modules.md](Modules.md), "Access").
- A swizzle is a value and not a place: it cannot be borrowed with `ref`, a function cannot be called on it (assign it to a local first), and a field of it cannot be written (`v.xy.x = 1` is an error).

## `enum`
- **Model intent**: Named integer constants.
- **Memory storage**: inline (local, global, field)
- **Memory management**: Never destructs. Forgotten when its owning `var` exits scope.
- **Parameter type**: copy (`in`/`out` **banned**)
- **Allowed members**: enum values
- **Additional notes**:
	- Lowers directly to C enum.
	- Must use `lowerCase` member names.
	- A value cannot be given an explicit number (`north = 1` is a syntax error); values are numbered by C, from zero in the order written. The underlying integer type is the C compiler's choice.
	- An enum value converts to and from an integer only by a cast (`Int::direction`, `Direction::1`).
	- Values are compared (`==`, `!=`, `<` and the like) and nothing else: no arithmetic, and no `|` or `&`, since two values joined are no value of the enum. An enum whose values are held several at once is written with `@flags`. An enum of C (`@C`) is not held to this for `|` and `&`.
	- With `@mode`, a field of the enum in the root of a host sorts the rows of the host type. See [Modes](ECS.md#modes-mode).

## Flags: `@flags`
- **Model intent**: A set of named choices, each of which is in the set or not.
- An `enum` written with `@flags` names bits and not numbers: `enum Shown @flags { on  visible  selected }`. Its values are 1, 2, 4 and so on, in the order written. A variable of the type holds any set of the values, none of them and all of them included.
- **Memory storage**: the smallest unsigned integer with a bit for every value: 8 bits for up to 8 values, then 16, 32 and 64. More than 64 values is an error.
- **The empty set** is `Shown()`. No value of the type stands for it. A field that no `init` assigns holds it, as a field of any `enum` holds zero.
- **Joining**: `a | b` is the set of every value that is in either side. It is a constant when both sides are.
- **Comparing**: `==` and `!=` compare whole sets.
- **Functions**, each called on a value of the type. `bits` is a value of the same type: one value, or several joined with `|`.

	| Call | Meaning |
	|---|---|
	| `state.on(bits)` | Adds the values of `bits` |
	| `state.off(bits)` | Removes the values of `bits` |
	| `state.toggle(bits)` | Removes each value of `bits` that is in the set, and adds each that is not |
	| `state.set(bits, value)` | `on(bits)` when the `Bool` `value` is true, and `off(bits)` when it is not |
	| `state.clear()` | Removes every value |
	| `state.has(bits)` | True when every value of `bits` is in the set |
	| `state.any(bits)` | True when at least one value of `bits` is in the set |
	| `state.isEmpty()` | True when no value is in the set |
	| `state.isFull()` | True when every value of the type is in the set |

	- `on`, `off`, `toggle`, `set` and `clear` change the set they are called on, so they are called on a variable, a field or an element. The others are called on any value: `Shown.on.has(bits)`, `(a | b).isFull()`.
- **Additional notes**:
	- Nothing else is defined for a set: no arithmetic, no `&`, no ordering (`<`) and no `match`. Both sides of `|`, `==` and `!=` are of the same `@flags` type.
	- A set converts to and from an integer only by a cast, as an `enum` does (`Int::state`, `Shown::3`).
	- Each function and each `|` is written where it is used, as operations on the integer. No function is called, and nothing but the integer is stored.
	- The other rules of an `enum` hold: `lowerCase` value names, no explicit numbers, copied when passed.
	- An `enum` that is a C type (`@C`) cannot be `@flags`.

## `union`
- **Model intent**: Overlapping data: fields that share one storage, as in a C union. It exists for C interop: matching a union declared by a C library.
- **Memory storage**: inline (local, global, field)
- **Memory management**: Never destructs. Forgotten when its owning `var` exits scope. Inherently **unsafe**: nothing records which field was written last, so every use of a union is the programmer's care.
- **Parameter type**: copy (`in`/`out` **banned**)
- **Allowed members**: `init`, `func`, `iter`, `def`, `var`
- **Allowed field types**: the same as a `struct`: `enum`, `union`, `struct`, and raw pointers (`T*`, `T[]`) to any type. A union never destructs, so it cannot hold an owner (an `object`, `piece` or `memory` field is an error).
- **Additional notes**: Lowers directly to C union.
- **Future plans (speculative)**: a `kind` field that records which field is in use may make a union safe to use outside C interop.

## `struct`
- **Model intent**: Small "copy by default" data structures and GPU programming.
- **Memory storage**: inline (local, global, field)
- **Memory management**: Never destructs. Forgotten when its owning `var` exits scope.
- **Parameter type**: copy (`in`/`out` **banned**)
- **Allowed members**: `init`, `func`, `iter`, `def`, `var`
- **Allowed field types**: `enum`, `union`, `struct`, and raw pointers (`T*`, `T[]`) to any type
- **Additional rules**: Planned to be the only category that allows mathematical operators (`+`, `-`, etc). Not enforced: see the note under "Operator overloads" in [Expressions.md](Expressions.md).
- **Additional notes**: Compiler may optimize into pass-by-reference for large structs (above cache line) **only** if not mutated within function.

## `object`
- **Model intent**: Single-owner, multi-weak-ref complex structures.
- **Memory storage**: heap instance (local, global, field)
- **Memory management**: Automatically destructed (`_free`) when its owning `var` exits scope or via `free` command (through owning binding).
- **Parameter type**: reference (`ref` default, `in`/`out` allowed)
- **Allowed members**: `init`, `fini`, `func`, `iter`, `def`, `var`
- **Allowed field types**: `enum`, `union`, `struct`, `piece`, `object`, `memory`, `entity`, `trait`, `aspect`
- **Additional rules**:
	- An object that declares an aspect field is a host: it has rows of aspects that `all` loops visit ([ECS.md](ECS.md), "Hosts and nodes"). It keeps its one owner.

## `entity`
- **Model intent**: ECS-owned, multi-weak-ref complex structures and `aspect` owners.
- **Memory storage**: heap instance (ECS SoA planned)
- **Memory management**: Never automatically destructed. Must be explicitly destructed (`_free`) via `free` command (through **any** binding). Its `fini` runs just before its aspects are destroyed and its ECS slot is removed.
- **Parameter type**: reference (`ref` default, `in`/`out` **banned**)
- **Allowed members**: `init`, `fini`, `func`, `iter`, `def`, `var`
- **Allowed field types**: `enum`, `union`, `struct`, `piece`, `object`, `entity`, `trait`, `aspect`
- **Additional rules**:
	- Cannot be bound strongly via `var` or `out`.
	- May only be referenced: a `ref` on the stack, or a weak `ref T!` binding anywhere.

## `Text`
`Text` is a library `piece` (`Ez.Library/Ez-Text.z`) with compiler support for its literals.

- **Record**: `{ string const C.Char[], count Count }`. `string` points at a NUL-terminated C string and is never `nil`. `count` is the number of characters, without the NUL.
- **Buffer**: the characters follow a header `{ capacity UInt32, refs Int32 }`. `refs` is negative for a literal (never counted, never freed), `0` when one record holds the buffer, and `n` when `n` other records share it. `copy` shares the buffer and adds one; destruction takes one away and frees the buffer at zero.
- **Automatic copies**: `Text` is marked `@autoCopy` ([Ownership.md](Ownership.md)), so `me.name = name`, `var s = bob.name`, `names.add(name)` and `Person("Bob")` to an `in` parameter copy without `copy` being written.
- **Immutable characters**: `string` is `const`, so nothing outside `Text` writes a character. Changing a text makes a new value.
- **Literals**: each distinct literal of a C file is one static record with the header in place (`EZTEXT` in `Ez.h`).
	- A literal is addressable: it initializes or is assigned to an owner (`var a Text = "A"`, a field, a global), and it is borrowed like a variable (`greet("A")`, `ref x = "A"`).
	- Nothing may change a literal. A `ref` aimed at one cannot be the receiver of a function that changes `me`, and a literal cannot be passed to a parameter the function changes.
	- A literal whose target is a `C.Char` pointer, or that is passed in a C variadic position, is written as a bare C string literal and makes no record.
	- A global `Text` initialized with a literal holds the contents of that record. A global `Text` given no value is the empty text.
- **Conversions are one-way**:
	- `Text` converts implicitly to `const C.Char*` and `const C.Char[]`, and gives its `string`. A non-`const` target is an error, except for a literal.
	- A C string does not convert to `Text` implicitly, since it has no header. `Text(cstring)` copies it.
- **`@toParam`**: a field marked `@toParam` is what a value of its type passes in a C variadic (`...`) position. `Text.string` is marked, so `IO.printf("%s", name)` passes the characters.
- **Comparison**: `==`, `!=` and `match` compare the counts first and then the characters.
- **Formatted literals**: ``"Hello `name`!"`` is exactly ``"Hello " + (name) + "!"``. The literal is split at its unescaped backticks into pieces of text and expressions; each expression is parenthesized, an empty piece is left out, and the first piece leads the chain even when it is empty, so the chain always starts with a `Text`. Everything else is the chain below: one buffer, the `@autoInit` conversions in view, the same errors and the same ownership.
	- Between the backticks stands any expression that fits on the line: a name, a member path, a call, arithmetic, a comparison, a cast. A text literal there is an error (give it a name first), as are an empty pair, a backtick that is not closed before the literal or the line ends, and a backtick outside a text literal.
	- It applies to literals only. A text in a variable is never scanned.
	- It is a new text, not a literal, so it is refused where a compile-time value is required: a `def`, a `match` case, a global initializer, an attribute argument, the `fatal` message. `r"..."` and `p"..."` are literals and are accepted there.
	- A function marked `@noFormat` takes its text arguments as written, and a formatted literal given to it is an error that asks for `p"..."` or `r"..."`. The `printf` and `scanf` functions are marked, since a format made of run-time text would read a `%` in a value as a directive.
- **Concatenation**: `a + b` makes a new text, a fresh owner like a constructor result.
	- A chain (`a + b + c`, with or without parentheses) is one operation: one buffer of exactly the summed size, into which each operand is copied.
	- Literals next to each other join at compile time. A chain of literals only is a literal and allocates nothing.
	- `a += b` appends. A text that holds its buffer alone grows in place, doubling the buffer when it is full; otherwise it moves to a new buffer and lets go of the old one at once.
	- The left end of a chain must be a text. Any other operand is a text or a value with a conversion to `Text` in view (see "Conversions"), so `"Count: " + count` works and `count + "!"` does not.
- **Conversions to `Text`**: the library converts `Bool` (to `true` or `false`), `Char`, the signed and unsigned integers (through their 32 or 64 bit form) and `Num32`/`Num64` (in the shortest `%g` form, six significant digits). Any module adds its own with `impl Text { init(value Foo) @autoInit { ... } }`.
- **Library functions**: `isEmpty`, `equals`, `find(part)` and `findFrom(part, start)` (an index, or -1), `contains`, `startsWith`, `endsWith`, `slice(start, count)` (a new text), `toUpper` and `toLower` (the letters `a` to `z` only), `trim` (a new text without the spaces, tabs and line ends at its start and its end), `split(separator)` (a `List<Text>` of the parts between each `separator`: a text without one is the one part, two in a row give an empty part, and with an empty separator the text is the one part), `toInt` and `toNum` (the whole text as a number; they fail otherwise), and `view(start, count)`.
- **`TextView`**: a `struct` of a pointer and a count into a `Text` or `TextBuilder`, with no NUL at its end. It owns nothing and is not counted. It is valid while its source is unchanged; this is not checked. `toText()` copies it into a new text.
- **`TextBuilder`**: a mutable `piece` (`string`, `count`, `capacity`) that holds its buffer alone and has no count. `append`, `appendView`, `add(char)`, `insert`, `remove`, `set`, `at`, `clear`, `reserve`, `view`. Its `copy` duplicates the characters. Its buffer has the `Text` header in front, so `take()` hands it to a new `Text` without copying and leaves the builder empty; `toText()` copies.
- **New text held by the compiler**: a new `Text` (a constructor result, an `out` result, a `+` chain, a formatted literal) may be used in four places without a `var`. The compiler owns it and drops it, on a failure exit as well.
	- An operand of `+`, `+=`, `==` or `!=`: dropped when the operation is done.
	- An argument to a borrowing parameter (`greet(a + b)`) or to a `const C.Char*` parameter (`IO.print(a + b)`): dropped when the call returns. The call must not return a borrow (a `ref` or unmarked `piece`/`tuple`, a raw pointer, or a tuple that holds a `ref`), which could refer to it.
	- Given to an `in` parameter (`Problem("Failed: `reason`")`) it is the fresh owner the parameter takes over, as a constructor result is: nothing is held, copied or dropped by the caller.
	- A `ref` declaration (`ref x = a + b`): a hidden `var` in the same scope owns it, and it is dropped at scope exit like any `var`. Re-aiming `x` does not drop it earlier.
	- This is the exception to "the compiler never creates hidden temporaries to hold an owner" in [Bindings.md](Bindings.md). It is granted to `Text` only.

## `memory`
- **Model intent**: Variable-sized heap instances with a single owner and no weak references. Used for buffers whose size is chosen at construction, such as transfer-data buffers. Like every Ez-managed heap instance, a `memory` instance lost inside a `free { ... }` scope stays alive until that scope drains, which keeps borrows of it safe from use-after-free there.
- **Memory storage**: One variable-sized heap allocation, with an implicit `MemoryBase` header containing `next`.
- **Memory management**: Automatically destructed (`_free`) when its owning `var` exits scope or via `free`. Uses `_lost` for deferred destruction in `free { ... }`. Destruction releases the allocation directly; there is no `_dead` list.
- **Parameter type**: reference (`ref` default, `in`/`out` allowed)
- **Allowed members**: `init`, `fini`, `func`, `iter`, `def`, `var`
- **Inheritance**: Concrete types implicitly derive directly from `MemoryBase`. Explicit bases and further derivation are not supported.
- **Layout**: Fixed instance fields may be followed by one flexible array member. A flexible member is optional. `memory` is the only category that may declare one ([TypeMarks.md](TypeMarks.md)).
- **Construction**: `me.base(size)` invokes the implicit `MemoryBase` base constructor. `size` is the byte count beyond the `MemoryBase` header, including the concrete type's fixed fields, any layout padding, and any trailing elements. Public constructor parameters can describe logical values such as count or capacity independently of the byte size.
- **Raw storage**: Direct construction with `MemoryBase(size)` provides unsafe raw storage. Access to trailing elements is unchecked.
- **Additional rules**:
	- Cannot be weakly referenced (`!`): the header has no `genID`.

## `error`
- **Model intent**: The owned value a `fault` raises toward its callers. See [Errors.md](Errors.md).
- **Memory storage**: Fixed-size heap instance from the fixed allocator, with an implicit `Ez.Error` header containing `kind` and `next`.
- **Memory management**: Single owner. Destroyed when the handler that caught it exits, or by the entry point if unhandled. Uses a per-type freelist.
- **Parameter type**: reference (`ref` default, `in`/`out` allowed)
- **Allowed members**: `init`, `fini`, `func`, `iter`, `def`, `var`
- **Additional rules**:
	- Carries the same restrictions as `memory`, except that it is fixed-size: it cannot be weakly referenced (`!`) and has no `genID`.
	- `kind` identifies the concrete error type and is assigned automatically by the compiler.
	- Failing to allocate an error is fatal.
	- An `error` may name another `error` as its base (`error Missing Problem`) and inherits its fields and functions. The base does not widen a handler: a typed `!!` handler matches the exact type only ([Errors.md](Errors.md), "Error types").
- **Future plans (speculative)**: `error` may be generalized into a base for fixed-size heap types that carry an OOP-style `kind` field assigned by type id, not dedicated to error handling. Nothing needs this yet.

## `aspect`
- **Model intent**: ECS-component stored in efficient SoA lists directly tied to a host type: an `entity`, or an `object` or `piece` that declares one ([ECS.md](ECS.md), "Hosts and nodes").
- **Memory storage**: inline (ECS SoA **only**)
- **Memory management**: Automatically destructed (`_free`) along with the host which owns it. Its `fini` runs after the host's and before the ECS slot is removed.
- **Parameter type**: reference (`ref` default, `in`/`out` **banned**)
- **Allowed members**: `init`, `fini`, `func`, `iter`, `def`, `var`
- **Allowed field types**: `enum`, `union`, `struct`, `piece`, `object`, `entity`, `trait`
- **Additional rules**:
	- Cannot be bound strongly via `var` or `out`.
	- May only be referenced (`ref`) on stack.
	- An `init` runs only as `me.field = Aspect(args)` directly inside the `init` of the host that owns it, and builds the aspect in its slot. The field may be in a node of the host: `me.body.place = Place(args)`. It may `fail`; handle it with `!?`. If the entity's `init` fails afterwards, the aspects already built are dropped and the row is never published.

## `piece`
- **Model intent**: Inline substructure of another type which can be passed around efficiently via zero-overhead references (`ref`).
- **Memory storage**: inline (local, global, field)
- **Memory management**: Automatically destructed (`_free`) with the enclosing owner or at the owning local `var`'s scope exit: runs `fini`, then releases owned fields. Local `out` bindings must be explicitly taken or freed.
- **Parameter type**: reference (`ref` default, `in`/`out` allowed)
- **Allowed members**: `init`, `fini`, `copy`, `func`, `iter`, `def`, `var`
- **Allowed field types**: `enum`, `union`, `struct`, `piece`, `object`, `memory`, `entity`, `trait`, `aspect`
- **Additional rules**:
	- Constructors produce an inline value whose owned fields transfer to the destination. `take` transfers ownership from an `out` local or `in` parameter and invalidates that binding.
	- Fields cannot use `ref`, `in`, or `out` bindings.
	- A piece that declares an aspect field is a host with its own storage, and stays where it is built: a field of an `entity`, an `object`, another `piece` or a node ([ECS.md](ECS.md), "Hosts and nodes").

## Nodes

- **A node** is a part of a type that is declared in place and has no type name: `var me.body { ... }`. It is declared in an `entity`, an `object` or a `piece`, or inside another node. The type it is part of is its *host*.
	- A node holds fields, functions, aspects and further nodes. It is stored inline in its host, at a fixed place.
	- **`it` is the node, `me` is the host.** Inside the braces of a node, its fields and functions are declared with `it` (`var it.armor Int`, `func it.grab()`), and `it` in a function body is the innermost node. `me` there is the host, so a function of a node can read and change the whole host (`me.score += 1`). `it` is a reserved word, and an error outside a node.
	- A node cannot be generic, and its host cannot be a generic type.
- **A node is never a value of its own.** It is reached through its host (`player.body.armor`) and can be borrowed (`ref body = player.body`). It cannot be held by a local, copied, assigned as a whole, passed as `in` or `out`, or be a type argument.
- **Setup.** A node has no constructor to call. In the `init` of its host it gets the defaults of its fields before the first statement that uses a part of it, and its parts are then assigned (`me.body.armor = 5`, `me.body.place = Place(1)`).
	- A field of a node that has no default ([Construction.md](Construction.md)) is left out of the node's defaults, and the `init` of the host assigns it as a whole (`me.moon.mesh = MeshInstance3D(mesh)`): on every path before the `init` ends, and before a part of it is used. This holds at any depth (`me.moon.satellite.mesh`). An `init` that can fail cannot build such a field yet.
	- A node may instead declare an `init()` of its own, which then runs in place of its defaults and assigns every such field. It takes no arguments and has no name.
- **Path names.** `def me.rightArm = me.body.chest.rightArm` declares another name for a field at a path inside the type. `player.rightArm` then means `player.body.chest.rightArm`, as a value and as the target of an assignment; nothing is stored for it. Inside a node the path starts at `it` (`def it.arm = it.rightArm`).
	- The path names fields only, and each must exist. A step may be another path name.
	- The name cannot be that of a field or a function of the type.
- **More for a node.** `impl me.body.chest { ... }`, written in the body of the type or in an `impl` of it ("Type extensions"), adds fields, nodes and functions to a node of the type: one the type declares, or one it gets from a trait ("`trait`" below). Inside it `it` is that node. A deeper node is extended from inside with `impl it.name { ... }`.
	- A step of the path may be a path name that leads to a node: with `def me.rightArm = me.body.chest.rightArm`, `impl me.rightArm { ... }` extends that node. So code that extends a node by a path name is not changed when the node moves and the path name is kept.
- **A node may implement a trait**, with `impl as SomeTrait { ... }` inside its braces. The functions are declared with `it`, and `me` in them is the host. The short form is `var me.wing as SomeTrait { ... }`, or `as A, B` for several: the node gets the fields each trait declares, and implements the trait with the functions it declares and with the trait's default bodies ("`trait`" below). In a default body `me` is the node, and the host is not reached. A node is not converted to a binding of the trait where it is passed or assigned; the trait is reached from an `all` loop, as `up parent SomeTrait` ([ECS.md](ECS.md), "ECS iteration").
- A node shares the rows of its host: see "Hosts and nodes" in [ECS.md](ECS.md).

## `tuple`
- **Model intent**: Stack-only transient type used to transfer ownership, references, and data as a unit.
- **Memory storage**: inline (local **only**)
- **Memory management**: Automatically destructed (`_free`) when its owning `var` exits scope: runs `fini`, then releases owned `var` fields. Any `out` fields are **required** to be explicitly handled beforehand.
- **Parameter type**: reference (`ref` default, `in`/`out` allowed)
- **Allowed members**: `init`, `fini`, `copy`, `func`, `iter`, `def`, `var`, `out`, `ref`
- **Allowed field types**: `enum`, `union`, `struct`, `piece`, `object`, `memory`, `entity`, `trait`
- **Additional rules**:
	- Can **not** appear as type fields.
	- Can **only** be on stack.
	- Can **not** be a type argument of a generic type (`List<SomeTuple>`), which may keep its argument in raw storage. A raw pointer to one (`List<SomeTuple*>`) is unchecked, like every raw pointer.
	- Only a `tuple` can inherit from a `tuple`: any other type would carry its `ref` and `out` fields off the stack. A `tuple` may inherit from a `piece`.

## `trait`
- **Model intent**: One set of functions that several types provide, each in its own way. A type implements a trait with `impl Type as SomeTrait { ... }`.
- **Memory storage**: none. A trait has no instances. A field it declares is stored in each type that takes the trait.
- **Allowed members**: `func`, as a declaration without a body (`func me.area() Num`) or with a default body in braces, `var me.name Type` fields, and nodes (`var me.name { ... }`).
- **Declaring**:
	- A trait holds member functions only, each written `func me.name(parameters) Result`, fields and nodes. An `init`, a `def`, an `iter`, a global or an operator other than `==` in a trait is an error.
	- **Fields.** A trait may declare instance fields: `var me.count Int`. Like a default body, a field is not part of the trait. Each type that takes the trait gets the field as its own, as if it were written in the type after the type's own fields, with the default the declaration gives it. So:
		- **The type of a field is named as the module of the trait sees it**, and not as the type that takes the trait does: `var me.place Place` in a trait of a library means the `Place` of that library, whatever the taker's module has by that name or can see. The same holds for the fields inside a node of the trait,, for the traits such a node takes (`var me.bar as DragBar { }`), and for the names a function written in such a node uses, as for a default body below.
		- A trait with a field is taken where the type is declared: `impl as SomeTrait { }` inside the type, or `var me.node as SomeTrait { }` for a node. An `impl Type as SomeTrait` at module scope is an error, since it cannot add a field.
		- A type that declares a field of that name itself is an error.
		- A field may be of any type the taking type may hold. An `aspect` field makes the trait one for an `entity`, an `object`, a `piece` or a node, and the error for another type is the ordinary one for that field.
		- A field is not reached through a binding of the trait or through a type parameter constrained by it. The functions of the trait are.
	- **Nodes.** A trait may declare nodes ("Nodes" above): `var me.bar { ... }`, or `var me.bar as OtherTrait { ... }`. A node is a field of the trait, and all that holds for a field holds for it: each type that takes the trait gets the node as its own, at a fixed place inside it, and nothing is shared or looked up at run time. Also:
		- Such a trait is one for an `entity`, an `object`, a `piece` or a node, since only those have nodes. A node of a trait that a node takes is a node inside that node.
		- Inside the node `it` is the node, and **`me` is the type that takes the trait**, as in a default body. So with a node as the taker, `me` is that node and not its host.
		- The taker adds to the node as to any node of its own: `impl it.bar { ... }` inside a node that takes the trait, `impl me.bar { ... }` in a type that does, or by its whole path from the host (`impl me.window.bar { ... }`). The `impl` may be written above or below the `as`.
		- A node of the trait that takes a trait is given the functions that trait asks for where the node is declared in the trait, or by the taker in such an `impl`.
		- The rows of the node are rows of the taker's host ([ECS.md](ECS.md), "Hosts and nodes"), in the order the nodes come to be in the type: the node follows what the taker itself declares.
	- **Default body.** A function of a trait may have a body in braces: `func me.tick() { me.count += 1 }`. The body is not part of the trait. Each type that implements the trait, and neither declares a member function of that name nor writes one in the `impl`, gets the function as its own member function, as if the text were written in the type. So:
		- `me` in the body is the implementing type, also when that type is a node. The body may use anything that type has, its fields included, and what the module of the trait sees (a function or a global of that module, without its module's name). A member of the type is found before a name of the trait's module; it is checked once for each type that takes it, and what a type lacks is an error that names the type.
		- Names in the body are looked up from the type that takes it, not from the module of the trait.
		- Each type has its own copy, called directly where the type is known. There is no shared code and no cost at run time.
		- A type that has the function from a base type still gets the default, which then is the one the type uses.
		- An alias (`func me.tick() = ...`) is not a default body and is an error.
	- **`Me`** names the type that implements the trait, as in `func me == (other Me) Bool`. A function that implements it takes its own type in that place, without marks. A trait that names `Me` is the constraint of a type parameter only: it cannot be the type of a binding, because a binding does not know the type of its instance.
	- A trait may name a category as its base, `trait Killable Entity` or `trait Shown Object`. Only a type of that category implements it. A trait without a base is implemented by a type of any category. A trait is never the base of a type.
	- The one other base is `GPU.Shader`, as in `trait LitShader GPU.Shader`. It makes the trait a kind of shader, which a module takes and no type implements, and whose functions are written without `me` ([Shaders.md](Shaders.md), "Kinds of shader").
- **Implementing**:
	- `impl Type as SomeTrait { ... }` makes `Type` implement the trait. It is written at module scope, in the module that declares `Type` or the module that declares `SomeTrait`, and once for each pair of type and trait. `Type` is not generic.
	- Every function of the trait must be supplied: by a member function `Type` has, itself or from a base type, with the same name, the same parameters and the same result, or by one written in the `impl`. The error names the first function that is missing.
	- The `impl` holds functions of the trait only. A function that `Type` already has, with that name and those parameters, is the one the trait uses: writing it again in the `impl` is an error, and so an `impl` for a type that has every function is empty.
	- A function written in the `impl` is an ordinary member function of the type, as if it were written in `impl Type { ... }` in the same module ("Type extensions"): called directly, it is found where that module is in view.
	- A derived type implements what its base types implement.
- **Effects**: a function of a trait cannot declare that it may `fail` or `fault` yet, so a function that implements one must handle its own effects. One that may `fail` or `fault` is an error at the function.
- **Using a trait**: as the constraint of a type parameter ("Type aliases and generic parameters"), which works for every category and calls directly, and as the type of a binding, below.
- **A binding of trait type**: a local, a parameter, a result or a field may have a trait as its type, as in `ref shape Shape`. It refers to an instance of any `object` or `entity` type that implements the trait, and a call on it runs the function of that instance's type.
	- **What it holds**: two words, the instance and the table of the instance's type. The instance stores nothing for it. One table exists for each implementing type and trait: the type's destructors, then the functions that implement the trait's.
	- **Forms**: the rules of a binding of an `object` apply. `ref x Shape`, and a parameter `x Shape`, borrow. `var`, `out` and `in` own: the owner moves and is dropped as an owner of an `object` is, and destroying it destroys the instance as its own type, with its `fini` and its fields. `Shape?` is optional and compares with `nil`.
	- **Weak**: `ref x Shape!` is a weak reference to an instance of any implementing type, with the rules of a weak reference: it holds the instance, its generation and the table, and it is checked before use. A weak reference of an implementing type is given to one and keeps its generation.
	- **Conversion**: a value of an implementing type is given to a binding of the trait where it is assigned, passed or returned, with nothing written. An owner gives an owner, as in `var shape Shape = Square(2)`, and a borrow gives a borrow. These are errors: a value of a `struct` or another category that is not an `object` or `entity` (it uses the trait as a constraint); a type that does not implement the trait; a generic type (not supported yet); a binding of the trait given to a binding of the instance's type, because nothing converts back; and a binding of one trait given to a binding of another.
	- **Members**: the functions of the trait, and nothing else. The fields of the instance are not reached through the binding.
	- **Comparison**: `==` and `!=` compare the instances two bindings refer to.
	- **Copy**: `copy` of a binding of trait type is an error. A trait does not say how its instances are copied.
	- **Derived types**: an instance of a derived type is given with the table of the derived type: the functions of its base and its own destructors. A borrow through a base type is given with the table of the base type, which is the same for an `object`, because a borrow never destroys one.
	- **As a type argument**: a generic type takes a trait as it takes an `object` type, so a `List<Shape>` holds owners of any shapes.
	- **In an `all` loop**: a parameter of type `Entity`, or of a trait of `Entity`, binds the entity that owns the row (see "ECS iteration" in [ECS.md](ECS.md)).
	- **A call through a binding** may run any implementation. So it changes its receiver or an argument when any implementation does (`const`, and field access in [Modules.md](Modules.md)); it may grow a collection, store a borrow or return a part of a field when any implementation does ([Bindings.md](Bindings.md), [Ownership.md](Ownership.md)).
- **`Object` and `Entity`** are two traits of the library without functions. Every `object` implements `Object` and every `entity` implements `Entity`, with no `impl`; writing one is an error. So `ref target Entity!` refers weakly to any entity, `func remove(target Entity) { free target }` frees any entity, a `List<Object>` owns any objects, and `<Item Object>` constrains a type parameter to the category. They are also what the base of a trait names.
- **A trait of `Entity`** (`trait Killable Entity`): a binding of it always borrows, since no binding owns an entity, and it may be freed with `free`, which destroys the entity as the type it was converted from. So the conversion counts as a `free` of the entity for the rule in "Inheritance", and an entity is given to a binding of a trait only where its exact type is known:
	- A function that gives its parameter or `me` to a binding of a trait cannot be passed an entity of a derived type.
	- An entity read from a field, a global or the result of a call is not given to one when its type has derived types.
	- An entity of a derived type is not given to one when a function with which its base implements the trait may free `me`.
- **A trait without that base**: a borrow of it may refer to an `object`, which its owner destroys, so `free` on a borrowed binding of it is an error. An owner of it cannot be given an entity.
- **Not covered yet**:
	- The instance an owning global of trait type holds is not finalized when the program exits.
	- A generic type is not given to a binding of a trait.
	- A binding of a trait cannot be asked which type its instance has.

## Type extensions

`impl` has two forms:

- `impl Type { ... }` extends an existing type with more declarations. The rules below describe this form. Inside it, `var me.name { ... }` adds a node and `impl me.node { ... }` adds to one (see "Nodes" above); a node can only be added in the module of the type.
- `impl Type as SomeTrait { ... }` implements the trait `SomeTrait` for `Type` (see "`trait`" above). Inside the body of a type it is written without the type, `impl as SomeTrait { ... }`, and means the same for the type it is written in. No other `impl` is written inside a type.

- A module-scope `impl Type { ... }` adds declarations to an existing non-generic type with a code body. The target may be module-qualified.
- **A generic type** is extended with its type parameters written as it declares them, `impl List<Item> { ... }`. Such an `impl` holds functions and iterators only, and is written in the module of the type.
	- A type parameter may be followed by a trait, `impl List<Item Equal> { ... }`. That is a requirement of the functions in this `impl`, not of the type: inside them a value of `Item` has the functions of the trait, and they exist only for the specializations whose type argument fits ("Type aliases and generic parameters"). `List<Dot>` is a valid type whether or not `Dot` is `Equal`; calling `contains` on it is the error.
	- A function of the type that is written outside such an `impl` cannot call one written inside it, since it is written for every type argument.
	- A generic type cannot implement a trait yet (`impl List<Item> as SomeTrait`).
- An `impl` in the type's module can add instance fields, globals, constants, and functions. An `impl` in another module can add globals, constants, and functions; it cannot add instance fields, initializers, or finalizers.
- A cross-module `impl` may add one kind of constructor: a conversion, an `init` marked `@autoInit` (see "Conversions").
- **Visibility.** An `impl` written in the type's own module is part of the type and is found wherever the type is. A member added by an `impl` in another module `X` is found through the type only where `X` is in view:
	- inside `X` and the modules nested in it;
	- in a scope that says `using X`, or `using` a module nested in `X` (a child sees what its parents see, so `using Foo.Bar` also shows the extensions written in `Foo`);
	- for one expression, through a receiver written as a path that names `X` or a module nested in it (`X.shared.area()`). A binding made from such a path (`ref c = X.shared`) does not carry it.
	- Naming `X` somewhere else in the module does not bring its extensions into view. The error for a member that exists and is not in view names the module to `using`.
- Cross-module extension functions can access the target's members through `me` and resolve module-level names in the module containing the `impl`. They have the field access of that module, not of the type: an unmarked field can be read and not assigned, and a `@hidden` field cannot be named ([Modules.md](Modules.md)).

## Conversions

- A constructor marked `@autoInit` is a conversion. It takes exactly one parameter, the value it converts. `Text(value)` calls it explicitly like any constructor.
- It is called implicitly where a value of its parameter's type is given and its own type is expected: the value of a `var`, global or field declaration with a written type, the right side of `=`, an argument, the value of a `return` from a function with an `out` result, and an operand of a `Text` `+` chain other than its left end.
- At most one conversion is applied to a value: conversions do not chain. A constructor that is not marked is never called implicitly.
- The result is a new value. Where the target is a `Text` it follows the rules of a new text held by the compiler, so `greet(point)` lends the converted text for the call.
- A parameter of exactly the value's type is preferred, then a type alias of the same layout, then, for an integer of another width, the 32 or 64 bit conversion of its sign.
- A conversion written in another module with `impl` is the one constructor a module may add to a type that is not its own. It follows the visibility rule of "Type extensions": it is used only where its module is in view, and the error for a value that was not converted names the module when one exists.
- A plain value of an unrelated type given to a `piece`, a `tuple`, a `struct`, an `object` or an `entity` with no conversion in view is an error. A type is related to itself and to the types it derives from.

## Inheritance

- Declared as `<kind> Derived Base { ... }`.
- Lowered in C by embedding `Base base;` as the **first** field of `Derived` (preserving layout across arbitrary inheritance depths without pointer-cast UB).
- Derived instances inherit base fields, methods, and operators, and implicitly upcast where a base type is expected.
- Downcast is **not** supported by design. Use `trait` for polymorphism.

- **One category per chain**: a base has the category of the derived type. Inheritance embeds the base, shares its functions and lets a derived instance stand in for it, and all three need both types to be stored, passed and destroyed the same way. A `struct` with an `object` base, an `object` with an `entity` base, and every other mix is an error at the derived type.
	- The one exception is a `tuple`, which may inherit from a `piece` (see "`tuple`"). Only a `tuple` can inherit from a `tuple`.
	- A `memory` type cannot declare a base or be used as a base. Its implicit `MemoryBase` header is the sole exception.
- **No owning upcast** (`object`, `error`): nothing is dispatched at run time, so an instance is destroyed as the type its owner names. An owner of a base type therefore cannot be given a derived instance: a `var` local, field or global, an `in` parameter, an `out` return, and an item of a collection of the base type (`List<Base>`) all reject it. Otherwise the derived `fini` would not run and the derived fields would not be dropped. Borrowing through a base type (`ref`, a plain parameter, a weak `Base!`) is not restricted. Code that must own "whatever this is" waits for `trait`.
- **No `free` through a base type** (`entity`): an entity is freed through any binding, and it is destroyed as the type that binding names. So a derived entity cannot reach a `free` through a base-typed binding:
	- The compiler keeps one fact for every function and parameter: "may `free` what this parameter (or `me`) refers to", either directly or by passing it to a function for which the fact holds. A `ref` local set from a parameter stands for that parameter.
	- Passing a derived entity to a base-typed parameter for which the fact holds is a compile error at the call, as is calling a base function that may free `me` on a derived entity. The message names the chain: which function passes the parameter on, and which one frees it.
	- An external function is assumed to free what it is given.
	- **Stored references**: a `free` needs a binding whose exact type is known: a parameter or `me` (covered by the fact above), the variable of an `all` loop (which visits one exact type), or a local that holds what a constructor of that type built in this function. A `free` of anything else (a value read from a field or a global, or the result of a call) is a compile error when its entity type has a derived type anywhere in the program, since it may refer to a derived entity. The message names such a derived type.
	- A base type frees its own instances without restriction, and a function that takes the derived type (`func remove(dog Dog) { free dog }`) frees a derived instance as what it is.
- **A base function is not redeclared**: a derived type cannot declare a function (or iterator or operator) that a base type has with the same name and the same parameters. A function of the same name with other parameters is a further overload and is allowed. What redeclaring means is to be decided with `trait`.

## Type recursion

- Direct or indirect self-containment across inline types (`struct`, `union`, `piece`) or non-marked strong `object` fields (`var me.field T`) is **banned** to prevent infinite layout or ownership recursion.
- Recursive type graphs must break cycles using a nullable or raw type mark (`?`, `!`, or `*`).

## Type aliases and generic parameters

- A type alias names a type, optionally supplying type names or forwarding its own generic parameters, as in `struct WithInt<T> = Pair<T, Int>`.
- **A type declared inside a generic type is an error for now.** Declare it beside the generic type, with the type parameters it needs, as `StackLink<Item>` is beside `Stack<Item>`.
- A `ref` field whose type is a type parameter (`ref me.value T`) holds the reference itself when the argument is a heap type, and the address of the value when it is an inline type.
- A type-level `var` of a generic type belongs to each specialization: `Tally<Int>` and `Tally<Num>` do not share one.
- **Constraints.** A type parameter may be followed by one constraint, as in `object Frame<Item Shape>`. The type parameter of a function takes one the same way, `func show(T Shape, item T)`, and the rules below apply to it with the call in the place of the type argument. Type parameters and type arguments are separated by `,`, so two names without one are a parameter and its constraint; on a type argument (`Pair<Int Num>`) that is an error.
	- The constraint is a trait, which includes `Object` and `Entity` for any type of that category, or one of the two names the compiler answers itself:
		- `Zeroable`: a type whose value is valid as zeroed storage. That is a number type, a `Bool`, an optional (`Thing?`), a weak reference (`Thing!`) and a pointer. `Array<Item Zeroable, def count Count>` requires it, because its items start as zeroed storage.
		- `Numeric`: a number type. A `Bool` is not one. A `Numeric` parameter fits where `Zeroable` is required.
		- Neither gives a value members. They are names of the constraint position only, and a type of the same name declared elsewhere is not looked up there.
	- A type argument must fit: it implements the trait, itself or through a base type, or it is a type of the category. A pointer type never fits. The error is reported where the argument is written and names the `impl` that is missing.
	- A type parameter passed on as a type argument (`Frame<Item>` inside `object Pair<Item Shape>`) must be declared with the same constraint.
	- Inside the generic type, a value whose type is a parameter constrained to a trait has the functions of that trait, and no other member. A value of an unconstrained parameter, or of one constrained to a category, has no members. The body is checked once, against the trait.
	- A call through a constraint is a direct call: each specialization calls the function that implements the trait for its type argument. Every category may be a type argument. A function written in an `impl ... as` is reached this way from any module, whether or not the `impl`'s module is in view.
	- The call changes its receiver, for the rules on `const` and on field access, when any implementation of that trait function does.
	- An entity type that implements the trait through a base type is rejected as a type argument when one of the base's implementing functions may free `me`, directly or through its calls: the entity would be destroyed as its base ("Inheritance").
- A generic type may declare value parameters, as in `struct Box<T, def value Count>`. Supply a compatible literal (including a negative numeric literal) in a value slot, as in `Box<Int, 3>`. An enclosing generic type may forward one of its value parameters to another generic type. The parameter is read-only and has no runtime storage. Assignments that depend on a type parameter are checked when the type is specialized. Inside a generic type, `C.sizeof(T)` of a type parameter is the size of one stored `T`: a pointer for a heap type argument, the value itself otherwise.

> **Review:** the "Allowed field types" lists are not complete for `memory` and `error`. Today the compiler checks one list, shared by `struct` and `union`: a field of either must be an `enum`, `union` or `struct` (or a raw pointer), so a `struct` cannot hold a `piece` and therefore cannot hold a `Text`. An `object`, `piece` or `tuple` accepts an owning `memory` field (added to their lists above). Whether an `error` may be a field, and whether a `struct` should be able to hold a `Text`, still need to be decided.

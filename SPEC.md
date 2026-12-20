# Ez Language Specification (Draft)

## Naming & Modules
- **UpperCase** identifiers denote types and modules.
- **lowerCase** identifiers denote variables, fields, parameters, functions, enum values, and value constants.
- Each `.ez` source file defines a module matching its file name; sibling files in a directory share a package/namespace hierarchy.
- Each `.ini` config file which corresponds to an adjacent `.ez` file provides additional configuration for the source (and it's namespace).
- Relative paths in `[Ez]` `PackagePaths` are resolved from the directory containing the `.ini` file.
- A top-level module in a loaded package can be referenced by its qualified name (such as `SDL.Window`) without a `use` statement. `use` makes the target module's own names available unqualified; it does not re-export the target's imports or enclosing scopes.

### Field and variable access (planned)
- Fields are externally read-only by default: code in modules above the defining module can read fields but cannot assign them. Fields remain mutable within the defining module.
- Write access from sibling and child modules is still to be decided. The planned `@hidden`, `@private`, and `@public` attributes will refine access control.
- The compiler does not yet enforce these rules. Library APIs can rely on the intended model when designing types whose constructors establish invariants.

### Program entry point

A module can declare one program entry point with `init() { ... }`. It takes no parameters and returns no value. Without an explicit target, Ez selects the entry point only when exactly one top-level module in the project declares one. `func main()` is an ordinary function.

## Type Categories

- Non-extern, non-primitive value types require at least one instance field or a base with storage. Enums require at least one enumerator. Type aliases use the layout of their target.

### Type extensions

- A module-scope `impl Type { ... }` adds declarations to an existing non-generic type with a code body. The target may be module-qualified.
- An `impl` in the type's module can add instance fields, globals, constants, and functions. An `impl` in another module can add globals, constants, and functions; it cannot add instance fields, initializers, or finalizers.
- Cross-module extension functions can access the target's members through `me` and resolve module-level names in the module containing the `impl`.

### `enum`
- **Model intent**: Named integer constants.
- **Memory storage**: inline (local, global, field)
- **Memory management**: Never destructs. Forgotten when it's owning `var` exits scope.
- **Parameter type**: copy (`in`/`out` **banned**)
- **Allowed members**: enum values
- **Additional notes**:
	- Lowers directly to C enum.
	- Must use `lowerCase` member names.

### `union`
- **Model intent**: Small "copy by default" data structures and GPU programming.
- **Memory storage**: inline (local, global, field)
- **Memory management**: Never destructs. Forgotten when it's owning `var` exits scope. Inheritly **unsafe**!
- **Parameter type**: copy (`in`/`out` **banned**)
- **Allowed members**: `init`, `func`, `def`, `var`
- **Allowed field types**: `enum`, `union`, `struct`, `object`, `trait`
- **Additional notes**: Lowers directly to C union.

### `struct`
- **Model intent**: Small "copy by default" data structures and GPU programming.
- **Memory storage**: inline (local, global, field)
- **Memory management**: Never destructs. Forgotten when it's owning `var` exits scope.
- **Parameter type**: copy (`in`/`out` **banned**)
- **Allowed members**: `init`, `func`, `def`, `var`
- **Allowed field types**: `enum`, `union`, `struct`
- **Additional rules**: Only type which allows mathmatical operators (`+`, `-`, etc) -- planned.
- **Additional notes**: Compiler may optimize into pass-by-reference for large structs (above cache line) **only** if not mutated within function.

### `object`
- **Model intent**: Single-owner, multi-weak-ref complex structures.
- **Memory storage**: heap instance (local, global, field)
- **Memory management**: Automatically destructed (`_free`) when its owning `var` exits scope or via `free` command (through owning binding).
- **Parameter type**: reference (`ref` default, `in`/`out` allowed)
- **Allowed members**: `init`, `func`, `def`, `var`
- **Allowed field types**: `enum`, `union`, `struct`, `piece`, `object`, `entity`, `trait`

### `entity`
- **Model intent**: ECS-owned, multi-weak-ref complex structures and `aspect` owners.
- **Memory storage**: heap instance (ECS SoA planned)
- **Memory management**: Never automatically destructed. Must be explicity destructed (`_free`) via `free` command (through **any** binding). Its `fini` runs just before its aspects are destroyed and its ECS slot is removed.
- **Parameter type**: reference (`ref` default, `in`/`out` **banned**)
- **Allowed members**: `init`, `func`, `def`, `var`
- **Allowed field types**: `enum`, `union`, `struct`, `piece`, `object`, `entity`, `trait`, `aspect`
- **Additional rules**:
	- Cannot be bound strongly via `var` or `out`.
	- May only be referenced: a `ref` on the stack, or a weak `ref T!` binding anywhere.

### `memory`
- **Storage**: One variable-sized heap allocation, with an implicit `Memory` header containing `next`.
- **Inheritance**: Concrete types implicitly derive directly from `Memory`. Explicit bases and further derivation are not supported.
- **Layout**: Fixed instance fields may be followed by one flexible array member. A flexible member is optional.
- **Lifetime**: Uses `_lost` for deferred destruction in `free { ... }`. Destruction releases the allocation directly; there is no `_dead` list or weak (`!`) binding.
- **Construction**: `me(size)` invokes the implicit `Memory` base constructor. `size` is the byte count beyond the `Memory` header, including the concrete type's fixed fields, any layout padding, and any trailing elements. Public constructor parameters can describe logical values such as count or capacity independently of the byte size.
- **Raw storage**: Direct construction with `Memory(size)` provides unsafe raw storage. Access to trailing elements is unchecked.

### `aspect`
- **Model intent**: ECS-component stored in effecient SoA lists directly tied to an `entity` type.
- **Memory storage**: inline (ECS SoA **only**)
- **Memory management**: Automatically destructed (`_free`) along with the `entity` which owns it. Its `fini` runs after the entity's and before the ECS slot is removed.
- **Parameter type**: reference (`ref` default, `in`/`out` **banned**)
- **Allowed members**: `init`, `func`, `def`, `var`
- **Allowed field types**: `enum`, `union`, `struct`, `piece`, `object`, `entity`, `trait`
- **Additional rules**:
	- Cannot be bound strongly via `var` or `out`.
	- May only be referenced (`ref`) on stack.
	- An `init` runs only as `me.field = Aspect(args)` directly inside the owning `entity`'s `init`, and builds the aspect in its slot. It may `fail`; handle it with `!?`. If the entity's `init` fails afterwards, the aspects already built are dropped and the row is never published.

### `piece`
- **Model intent**: Inline substructure of another type which can be passed arround effeciently via zero-overhead references (`ref`).
- **Memory storage**: inline (local, global, field)
- **Memory management**: Automatically destructed (`_free`) with the enclosing owner or at the owning local `var`'s scope exit: runs `fini`, then releases owned fields. Local `out` bindings must be explicitly taken or freed.
- **Parameter type**: reference (`ref` default, `in`/`out` allowed)
- **Allowed members**: `init`, `func`, `def`, `var`
- **Allowed field types**: `enum`, `union`, `struct`, `piece`, `object`, `entity`, `trait`, `aspect` (**only** when `piece` used within `entity`)
- **Additional rules**:
	- Constructors produce an inline value whose owned fields transfer to the destination. `take` transfers ownership from an `out` local or `in` parameter and invalidates that binding.
	- Fields cannot use `ref`, `in`, or `out` bindings. Pieces containing aspects remain tied to entity storage and may only be borrowed on the stack.

### `tuple`
- **Model intent**: Stack-only transient type used to transfer ownership, references, and data as a unit.
- **Memory storage**: inline (local **only**)
- **Memory management**: Automatically destructed (`_free`) when its owning `var` exits scope: runs `fini`, then releases owned `var` fields. Any `out` fields are **required** to be explicitly handled beforehand.
- **Parameter type**: reference (`ref` default, `in`/`out` allowed)
- **Allowed members**: `init`, `func`, `def`, `var`, `out`, `ref`
- **Allowed field types**: `enum`, `union`, `struct`, `piece`, `object`, `entity`, `trait`
- **Additional rules**:
	- Can **not** appear as type fields.
	- Can **only** be on stack.

### `trait`
- **Model intent**: Used to model polymorphism. Defines vtable to be used with `object` or `entity` via the `impl` command.
- **Memory storage**: inline
- **Memory management**: Never destructs. Forgotten when it's owning `var` exits scope.
- **Parameter type**: copy (`in`/`out` **banned**)
- **Allowed members**: `func`

## Type Marks

- **`T*`**
	- Raw instance pointer (for C interop / manual buffers).
	- `T*` explicitly marks an unsafe instance pointer.
	- Flexible members are supported as the final field of a `struct` with a preceding field, or of an `object` with its inherited header. For this prototype, allocate the header and tail together explicitly through C interop. Ordinary object constructors do not yet accept a tail size.
	- Inherently **unsafe**!

- **`T[]`**
	- Raw array pointer (for C interop / manual buffers).
	- `T[]` explicitly marks an unsafe array pointer.
	- It has the same C representation as `T*`, but the two are distinct kinds: `[]` points to an array, `*` to one instance.
	- Indexing has no bounds checks.

### Pointer kinds

- **Instance levels are implicit.** Trailing `*` marks are added (address-of) or removed (dereference) automatically in initializers, assignments, arguments, and returns. For `var a Int**`, `var x Int* = a` lowers to `x = *a`.
- **Pointers bind, they do not store.** Assigning to a `T*` rebinds the pointer, so the value must have an address: `p = local` is allowed, `p = 7` and `p = a + b` are errors. Write through a pointer with a field (`p.x = 3`) or an index. A dedicated store-through syntax is undecided.
- **Array levels are explicit.** Only `value[i]` crosses a `[]` mark. Apart from trailing `*` marks, the marks of the source and target must match, so `Int[]`, `Int[]*`, and `Int*[]` do not convert to `Int*`.
- **Indexing** requires a `[]` mark (or a flexible member). It first dereferences any trailing `*` marks, then indexes the last `[]`; the result is an element of the type written before that `[]`. Indexing a pointer with only `*` marks is an error.

	| Declaration | Expression | C |
	|---|---|---|
	| `d Int[]` | `var p Int* = d[i]` | `p = &d[i]` |
	| `a Int[]*` | `var z Int* = a[0]` | `z = &(*a)[0]` |
	| `b Int*[]` | `var w Int* = b[0]` | `w = b[0]` |
	| `b Int*[]` | `var r Int = b[0]` | `r = *b[0]` |

- **Array of one.** An instance converts implicitly to an array pointer of its type, as in passing a single struct to a `T[]` parameter with a count of one. This includes an element, so `data[i]` converts to a `T[]` that starts at that element.
- **`Void`.** `Void*` and `Void[]` convert to and from any pointer of either kind. A `Void[]` cannot be indexed; cast it to a typed array first.
- **C strings.** `Char*`, `Char[]`, and `Text` convert between one another. Indexing characters still requires `Char[]`.
- **Casts.** `T[]::value` and `T*::value` convert between the kinds explicitly.
- Compiler-generated code (such as ECS storage and `all` loops) follows the same rules. An entity type's aspect storage is an `Aspect[]` whose elements are the aspects themselves.

- **`T?`**
	- Optional binding (nullable).
	- Requires validity check before access.
	- Valid on locals with reference binding (`ref`).
	- Valid on parameters passed as reference (`ref`).
	- Valid on pass-by-reference types.
	- Null used for validity.

- **`T!`**
	- Weak binding (nullable).
	- Requires validity check before access.
	- Valid on `object` and `entity` types **only**.
	- A local, global, or field written with `!` must be declared with `ref` (`ref me.peer Node!`); `var x T!` is an error. A weak reference never owns its target.
	- Generic exception: a `var` whose type is a generic parameter `T` accepts a weak type argument, as in `List<Node!>`.
	- Null and **Generation ID** used for validity.
	- **NOTE**: Implimented as a "fat-pointer" which has a **Generation ID** value.

- **`var me.items[] T`**
	- Declares a trailing C flexible array member (`T _items[]`).
	- The `[]` must be contiguous.
	- Only a concrete `memory` type may declare such a field, and it must be the last instance field.
	- The field cannot have an initializer. Its elements occupy trailing storage in the same allocation as the instance.
	- Indexing has no bounds checks.

## Type Recursion
- Direct or indirect self-containment across inline types (`struct`, `union`, `piece`) or non-marked strong `object` fields (`var me.field T`) is **banned** to prevent infinite layout or ownership recursion.
- Recursive type graphs must break cycles using a nullable or raw type mark (`?`, `!`, or `*`).

## Inheritance
- Declared as `<kind> Derived Base { ... }`.
- Lowered in C by embedding `Base base;` as the **first** field of `Derived` (preserving layout across arbitrary inheritance depths without pointer-cast UB).
- Derived instances inherit base fields, methods, and operators, and implicitly upcast where a base type is expected.
- Downcast is **not** supported by design. Use `trait` for polymorphism.

### Casts

- `Type::operand` explicitly converts a value to `Type`, including C pointer types, as in `Int::count` or `C.Void*::buffer`. The type comes first and is parsed as a type slot, so a `*` or `[]` after it is always a pointer mark.
- `::` binds tighter than every binary operator and looser than `.`, calls, and indexing on its operand: `Num::i * 2.5` is `(Num::i) * 2.5`, and `T::a.b` is `T::(a.b)`. A unary operand needs no parentheses (`Int::-x`). Any other operand must be parenthesized, as in `Int::(a + b)`; so must a cast whose result is accessed or indexed, as in `(Item*::p)[0]`.
- A cast never produces an owner. `Type(args)` always constructs; `Type::value` always converts. Ez rejects direct casts between pointers and decimal values and casts involving native struct or union values without a matching `@as` conversion. Conversions involving opaque C types may still be diagnosed by the C compiler.
- `@as(Target)` on a source type declares a one-way implicit conversion for initialization, assignment, return values, and by-value arguments. Repeat the attribute for multiple targets. A target may use the source type's generic parameters, as in `struct Direction<T> @as(Vector<T>)`.
- For Ez aggregate values, `@as` reinterprets the representation and requires equal size and alignment. The declaration is responsible for matching field representations.
- A `memory` type cannot declare a base or be used as a base. Its implicit `Memory` header is the sole exception.

## C runtime allocation

- On Windows x64, `T.memSize` and `T.memAlignment` are Ez compile-time `Count` values. They describe the concrete instance, including inherited storage; an explicit pointer type describes the pointer instead. C's layout operators remain direct C mappings.
- For layout queries, declare foreign layouts with `@extern("name", size, alignment)`. Both arguments must be integer compile-time expressions. Use `use Ez.RAM` to access target layout constants such as `RAM.addrSize` and `RAM.addrAlignment`. A name-only declaration can still be used for opaque types behind pointers.

- `-GCC` (default), `-Clang`, and `-MSVC` select the compiler driver used for both compilation and linking. The selected driver must be on `PATH`. For MSVC, use a Visual Studio Developer Command Prompt; MSVC supports `-C11` (default) and `-C17`. Raw `IncludeExtras` and `LibraryExtras` must use options accepted by the selected driver.

- `EZLIBC` points to the directory containing the C runtime header, `Ez.h`.
- Fresh `object` and `entity` instances use the page-backed bump allocator by default (`-allocEz`). `-allocC` uses `malloc` and provides its alignment guarantee. Both modes reuse instances from their type's freelist before allocating fresh storage. Generated C supplies the size and alignment of the concrete heap layout.
- The bump allocator maps fixed 64 KiB regions. It terminates the process if a request cannot fit in one region, including the region header and worst-case alignment padding, or if the alignment is zero or not a power of two.
- Allocator entry points live in `Ez.RAM`. Flexible allocations use `allocFlex`, `reallocFlex`, and `freeFlex`; `callocFlex` and `callocFixed` allocate zero-filled storage.
- `RAM.allocFixed(T)`, `RAM.callocFixed(T)`, `RAM.allocFlex(T)`, and `RAM.callocFlex(T)` allocate storage for one concrete `T` and return `C.Void*`. The fixed forms pass both `T.memSize` and `T.memAlignment` to the fixed allocator. For pointer-sized storage, pass an explicit pointer type or `Pointer`.

## Regions (planned)

- A `region` declaration will define a named memory arena with its own fixed and flexible allocators. Regions can nest, and a type can declare its region with `in RegionName`.
- Raw pointers may refer within the same region or outward to an enclosing region. The compiler will reject inward references so an enclosing region cannot retain a raw pointer into a child arena that may be released first. Weak references within a region will still support freelist recycling.

## Finalizers

- Normal program termination finalizes live entities and owning globals in linked modules, including their owned fields. Shutdown invokes finalizers without reclaiming storage. Fatal termination can bypass finalization.

- A non-extern `object`, `memory`, `entity`, `aspect`, `piece`, or `tuple` can declare one `fini() { ... }` body. It receives `me` and takes no arguments or return value. Other value types (`enum`, `union`, `struct`, `trait`) never destruct and cannot declare one.
- Finalizers run during destruction, before owned fields are dropped, the entity is removed, or storage is recycled. The concrete destructor runs finalizers from the derived type to its bases. An owner's finalizer runs before those of its fields.
- When each kind is finalized:
	- `object`, `memory`: when the owner is destroyed. A deferred `free` runs the finalizers when the deferred destruction is processed.
	- `entity`: when it is killed, just before its aspects are destroyed and its slot is removed. A deferred `free` runs the finalizer when the deferred destruction is processed.
	- `aspect`: along with its owning `entity`, after the entity's own finalizer and before the slot is removed.
	- `piece`: at the end of its lifetime. An owning field is always finalized with its enclosing owner. An owning local is finalized at scope exit, or when it is replaced by assignment, only if it holds a valid value.
	- `tuple`: at the scope exit of a valid owning `var` local, or on an explicit `free`. A tuple whose ownership was transferred (`take`, `in` argument, `out` return) is finalized by its final owner only.
- A local is valid once its construction has succeeded and until its ownership is taken. A local that is unset, or whose `init` failed, is not finalized.
- `piece` and `tuple` storage is inline and cannot wait on a lost list, so their finalizers run at the drop point even inside a `free { ... }` scope. Only their owned heap fields are deferred.
- A failing `init` does not run the finalizer of the instance being built. Fields and aspects it had already built are complete values and are finalized as they are dropped.
- Cleanup after partial initialization or failure is part of the future error-handling design.

## Constructors & Base Initialization (Planned)

### Shared Rules
- **Construction**: `Type(args)` obtains storage, runs the selected `init`, and returns the initialized instance. The internal initializer receives existing storage and does not return a value.
- **Base call**: Inside an initializer, `me(args)` selects an initializer overload on the immediate base. It initializes that base subobject of the same instance.
- **Required call**: A derived initializer must invoke exactly one base initializer per construction when the base exposes initializers. Compiler-managed headers without a source initializer require no explicit call.
- **Implementation status**: Inline and fixed-size heap constructors use a storage wrapper and an internal initializer with explicit base calls. Concrete `memory` constructors obtain storage at the `me(size)` call site. Control-flow enforcement and tracking initialized fields are deferred.

### Inline Storage (`struct`, `piece`, `tuple`)
- **Construction**: The constructor wrapper creates an inline value, passes its address to the initializer, and returns the initialized value.
- **Base call**: Passes the address of the embedded base subobject. No heap allocation is involved.

### Fixed-Size Heap Storage (`object`, `entity`)
- **Construction**: The wrapper obtains storage for the concrete type, including freelist reuse or fresh allocation as applicable, then invokes the initializer. Entity registration belongs to the storage setup for the concrete instance.
- **Base call**: Passes the address of the embedded base subobject. It can occur anywhere in the initializer and does not allocate or register a second instance.

### Variable-Size Heap Storage (`memory`)
- **Construction**: The `Memory` base constructor allocates `sizeof(Memory) + size` bytes and initializes the header. The concrete constructor treats that allocation as storage for its own type and runs its initializer on it.
- **Base call**: Only `Memory` takes a required `size C.Size` parameter. Concrete constructors choose their own parameters and may compute the size in local variables before calling `me(size)`. The call evaluates its argument once and assigns the allocated storage to `me`. Accessing `me` before allocation, or omitting or repeating the call on an execution path, is currently unchecked and unsafe.

## ECS iteration

Each concrete entity type has separate backing arrays for its aspect fields, including fields inherited from base entity types.

An `all` loop accepts either a single entity parameter (`all ship Ship { ... }`) or one or more aspect parameters. An entity parameter cannot be combined with any other parameter. Each iteration binds the entity or aspects by `ref`.

Each entity type tracks the number of live slots separately from its backing array capacity. When an entity is killed, its aspect destructors run before its slot is removed. Removal moves the last live entity and its aspect values into the vacated slot, updates the moved entity's slot index and aspect pointers, and retains the allocated capacity for reuse. Iteration order can therefore change after a `free`.

## Heap Management (`object`, `entity`, and `memory`)
- Native heap types have a `_lost` root. Objects and entities also have a `_dead` root:
	- `_lost`: The head of the single list of instances awaiting destruction. Each instance remains alive until the scope it was lost in exits.
	- `_dead`: Destroyed instances available for allocation reuse.
- Heap instances have a standard-library header as their inheritance root: `Object`, `Entity`, or `Memory`. Native heap types without an explicit base inherit the corresponding header implicitly.
	- `next`: A **Next Pointer** ("freelist") to the next `lost` or `dead` item.
	- `genID` (`Object` and `Entity` only): A pointer-sized unsigned **Generation ID** (`UIntPtr`) used for weak (`!`) binding validity checks. A weak reference stores the target pointer and a snapshot of this generation. `x != nil` checks that the pointer is non-null and the generation still matches; `x == nil` is true for either a null or a stale weak reference.
	- `index` (`Entity` only): The `UInt32` index in the concrete entity type's backing storage.
- Drop points call the compiler-generated `_free`. If the runtime's free depth (`Ez__free_depth`, the number of active `free { ... }` scopes) is nonzero, `_free` pushes the instance onto its type's lost list; otherwise it calls `_kill` directly.
- `free { ... }` defers destruction until that scope exits. Every free scope drains, at any nesting level, so a `free { ... }` inside a loop body bounds how much dead memory accumulates.
	- The runtime keeps a chain of registrations, innermost first. Each records a type, the type's `_lost` head when it registered (its marker), and the type's previous registered depth. Entries are pooled and reused.
	- On entry, the scope saves the chain head in one local and increments the free depth. The cost does not depend on how many types the scope can drop.
	- Each type has a `_lost_depth`: the free depth of the scope it is registered with, or zero. When `_free` defers and `_lost_depth` differs from the free depth, the type first registers with the innermost scope. This happens once per type per scope.
	- On every exit (fall-through, `return`, `break`, `fail`, `fault`), local cleanup runs first. The scope then walks the chain back to its saved head. For each registration it pops and destroys instances until `_lost` is back at the marker, restores the type's previous `_lost_depth`, and returns the entry to the pool; everything below the marker belongs to enclosing scopes. Anything a destructor drops while draining is deferred and destroyed by the same exit. Finally it decrements the free depth.
	- No static analysis is involved: any heap type dropped while a scope is active is drained by the innermost scope, including drops reached through generics or external callbacks.
- A borrow taken inside a free scope cannot outlive it, since the scope may destroy its target when it drains. Inside a `free { ... }`:
	- A `ref` local of a heap type, or a `tuple` local with a non-weak `ref` field, can only be assigned if it is declared inside that scope.
	- A `ref` tuple field can only be assigned through a `var` local declared inside that scope.
	- `return` and `yield` cannot produce a borrowed result (a `ref` return, an unmarked return of a pass-by-reference type, or a tuple carrying a `ref` field). Move the statement after the scope.
	- Weak (`!`) references, raw pointers, and `nil` are exempt.
- Locals subject to definite assignment must be assigned before being read. At a scope exit, a local that is unset on every incoming path is skipped for cleanup and produces a warning. If the local is assigned on only some incoming paths, explicitly initialize it or assign it on the remaining paths. Use `nil` for nullable types where an empty value is intended.
- `@unsafe` on a data binding opts out of its assignment and ownership-flow checks. For an owning local, this also disables automatic scope-exit cleanup; the programmer is responsible for its lifetime. The attribute does not make a non-nullable type accept `nil`.
- An ordinary internal function can rely on a direct optional global being non-`nil` on entry if every known call establishes that fact and the function does not escape as a value. A call invalidates facts about globals it may write, including writes through its callees. Calls that may destroy an owner also invalidate weak global facts.
- `_kill` releases owned members. For objects and entities it then increments `genID` and links the instance into the dead list. The generation change lets weak (`!`) bindings detect destruction.
- `memory` instances follow object ownership and use the same lost-list mechanism. They allocate with `malloc` and release their storage with `free` when destroyed. Their header contains only `next`, and they cannot be weakly referenced.
- Heap allocation takes an instance from the type's dead list when available, preserving its generation. When the list is empty, allocation uses `malloc` and initializes `genID` to zero. Reused entities keep their existing backing-storage index.

## Variable & Field Bindings

### Aliases and named initializers
- `func addOne(y Int) Int = add(1, y)` forwards a call. Each argument must be a compile-time value or a parameter of the alias. A value-returning alias declares its return type.
- `init fromX(x Int) { ... }` declares a named initializer, called as `T.fromX(x)`. The same declaration can forward a call with `= T(x, 123)`.
- `init unit = T(1, 0)` declares a parameterless initializer accessed as `T.unit`. Each access constructs a value.
- An initializer alias can call another named initializer in the same type without qualification, as in `init unit = assume(1, 0)`.
- A type alias names a type, optionally supplying type names or forwarding its own generic parameters, as in `struct WithInt<T> = Pair<T, Int>`.
- A generic type may declare value parameters, as in `struct Box<T, def value Count>`. Supply a compatible literal (including a negative numeric literal) in a value slot, as in `Box<Int, 3>`. An enclosing generic type may forward one of its value parameters to another generic type. The parameter is read-only and has no runtime storage. Assignments that depend on a type parameter are checked when the type is specialized.

### `def`
- **Model intent**: Compile-time constant values.
- **Function type parameters**: A bare uppercase parameter declares a type slot, as in `func identity(T, value T) T`. Callers supply a concrete type explicitly, as in `identity(Int, 42)`. Type arguments select a specialization and are omitted from the runtime signature.
- **Function and initializer parameters**: `func add(x Int, def y Int) Int` and `init(def value Int)` specialize on the literals supplied to their `def` slots. These parameters are read-only and are omitted from the generated runtime signature.
- **Initializer**: A compile-time value: a literal, a parenthesized compile-time value, or a non-assignment operator expression whose operands are all compile-time values. Calls and binding references are excluded. Allowing references to other `def` constants is planned. An `@extern` declaration can omit the initializer.
- **Allowed types**: `struct` (with `@integer(signed)` or `@decimal`), `enum` values

### C variadic functions
An `@extern` `func` can end its parameter list with `...`, as in `func printf(format const Char*, ...) Int @extern("printf")`. It must be the last parameter and follow at least one named parameter. A call must supply every named parameter and can pass any number of further values, which are not type-checked and are passed as written (C applies its default argument promotions). Variadic arguments cannot take ownership. Functions with an Ez body cannot declare `...`.

`@integer(signed)` marks an integer type and takes a Boolean signedness flag. Bare `@decimal` marks a floating-point type. Both require `@extern(name, size, alignment)`; its constant size and alignment expressions describe the target representation in bytes.

Integer literals use the smallest fitting fixed-width Ez type, preferring a signed type at the same width. For example, `127` is `Int8`, `128` is `UInt8`, and `-129` is `Int16`. Integer variable declarations inferred directly from a literal use at least `Int32` when the value fits it, then `Int64` or `UInt64` as needed. Decimal literals use `Num32` when the shortest round-trip decimal spelling of the rounded 32-bit value parses to the same 64-bit value as the original spelling (for example, `-0.2`); otherwise they use `Num64`.

`Int`, `Uint`, and `Num` are fixed aliases for `Int32`, `UInt32`, and `Num32`. `Integer` and `Number` are fixed aliases for `Int64` and `Num64`.

A decimal literal supplied directly to a `Num` initializer, assignment, value parameter, or return is rounded from its source spelling to `Num` precision. Parentheses and a leading minus preserve this behavior.
The compiler rejects an implicit conversion if that rounding would produce infinity.
An integer literal implicitly converted to an integer type must fit the destination's signed or unsigned range.
Other integer expressions may implicitly convert to an integer type only if the destination can represent every value of the source type. Use a cast (`Type::value`) for a potentially lossy conversion.
Typed decimal expressions may widen implicitly, but narrowing or converting them to an integer requires an explicit cast. Integer values may convert implicitly to decimal types even when the result rounds. An integer expression is evaluated using its integer operand types before its result is converted.

Built-in binary arithmetic and bitwise expressions infer their result type from both numeric operands. Integer operands narrower than 32 bits promote to `Int32`; the wider integer type then determines the result, with unsigned winning at equal widths. For arithmetic with decimal operands, the widest decimal operand determines the result type. Overloaded operators use their declared return type.

Overloads in the same scope, including initializers, cannot differ solely in their numeric value parameter types. Numeric pointers and references retain their distinct types for overload declarations.

Integer types provide static `min(a, b)` and `max(a, b)` using integer comparisons. Decimal types backed by C `float`, `double`, or `long double` provide `min`, `max`, `sqrt`, `floor`, `ceil`, and `round`, mapped to the corresponding C math functions for their representation.

The compiler injects four concrete iterators into each `@integer` type before resolution. Call them through the type, for example `UInt32.countTo(n)`:

- `countTo(n)` yields from zero up to, excluding, `n`.
- `countFrom(a, b)` yields from `a` up to, excluding, `b`.
- `countDown(n)` yields from `n` down to, excluding, zero.
- `countBack(a, b)` yields from `b` down to and including `a`. It yields nothing if `b < a`.

### `var`
- **Model intent**: Owning binding. A weak (`!`) type cannot be written on a `var`; it only arrives through a generic type argument.
- **Allowed types**: `enum`, `union`, `struct`, `object`, `aspect`, `piece` (field **only**), `tuple`, `trait`
- **Additional Notes**: 
	- Allowed for locals, globals, and type fields (`var me.field`).
	- Local owning `var` bindings cannot transfer ownership and **always** invoke destruction at every scope exit (end of block, `return`, `break`).
	- Assigning to an owning `var` local destroys the owner it held. The new value is fully evaluated first, so it may read the old owner, and a failing value (`!?`) leaves the old owner in place. A local that is assigned on only some paths to the assignment is tested at run time.
	- Assigning to an owning heap field, or to an optional (`?`) owning global, also destroys the owner it held, after the new value is fully evaluated. The first assignment to a field inside an `init` replaces nothing.
	- The assigned value must be a fresh owner: a constructor or `out` result, `copy other`, or `take other`. A plain `owning = other` is not a special case. It is accepted only where the `take` can be implied, which requires `other` to be an `out` local or `in` parameter that is not read again before it is reassigned. Naming another `var` local or a borrowed parameter is an error, since it would leave two owners.

### `ref`
- **Model intent**: Non-owning binding: a stack borrow (`ref x T`) or a weak reference (`ref x T!`).
- **Allowed types**: `enum`, `union`, `struct`, `object`, `entity`, `aspect`, `piece`, `tuple`, `trait`
- Can be used with **all** types (including `struct`, `object`, `entity`, `aspect`, and `enum`).
- **Additional Notes**: 
	- Never transfers ownership and **never** auto-frees at scope exit.
	- An unmarked `ref` has zero runtime overhead (no Generation ID check) and is valid **only** on the stack (never on type fields except `tuple`).
	- A weak `ref T!` is also valid on globals and type fields. It stores a Generation ID and must be checked against `nil` before use.

### `out`
- **Model intent**: Strict owning stack binding.
- **Allowed types**: `object`, `tuple`
- **Additional Notes**: 
	- Valid **only** on the stack (never on type fields except `tuple`).
	- Never auto-frees at scope exit.
	- Ownership must be explicitly transferred (`take`) or destroyed (`free`) before scope exit.
	- Never auto-frees on assignment either: an `out` local or `in` parameter that still holds an owner must be taken or freed before it is assigned again.

### Fresh owners
- A constructor of an owning type (`object`, `memory`, `error`, `piece`, `tuple`) and a call with an `out` return each produce a fresh owner. The result **must** go directly to an owning destination: a `var` or `out` binding (local, field, or global), an `in` argument, an `out` return, or `fault`. Anything else is a compile-time error, since nothing would destroy the value.
- The compiler never creates hidden temporaries to hold an owner. A fresh owner cannot be discarded as a statement (`Part(1)`), bound to a `ref`, passed to a borrowing parameter (`peek(Obj(1))`), used as a receiver (`Part(1).get()`, `make(1).id`), or returned from a function without an `out` return. Assign it to a local first.
- `entity` constructors are exempt: the ECS owns the instance, so the result is a borrow.

## Function Parameters & Return Bindings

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
	- `out T` explicitly returns a owning binding.
		- **Allowed types**: `object`, `tuple`

> **Note: `piece` and `tuple` borrow by default.** Although they use inline storage, `piece` and `tuple` **SHOULD** be borrowed by default as parameters and return types: an unmodified `x T` parameter or `T` return is a non-owning borrow (`ref`), never a copy or a move. The explicit `in` / `out` keywords are **REQUIRED** to move these bindings into or out of a function.

### Future plans: destructor dispatch

`piece` and `tuple` locals use `_free`, which runs `fini` and calls `_free` on owned fields, so each heap field defers while a free scope is active. A destructor running `_kill` calls `_kill` directly on owned heap and piece fields. Future semantic analysis can select `_kill` for local cleanup when it proves the drop cannot occur inside an active `free` scope.

## Ownership Operations

- **`copy <target>`**:
	- Produces a fresh owned instance (for `object` and `tuple`) that **must** be bound to an owning target (`var`, `out`, `in` parameter, or `out` return).
	- Binding `copy` to a `ref` borrow is a compile-time error (for `entity`, which is ECS-owned, `copy` returns an ECS-managed `ref`).
	- **Deep-copy types**: `object`, `entity`, `tuple`
		- Recursively deep-copies owned `object` fields (preserving `nil` on optional `?` fields).
		- Shallow-copying value fields, weak (`!`) bindings, and raw (`*`) pointers.
	- **Shallow-copy types**: `enum`, `union`, `struct`, `trait`

- **`take <target>`**:
	- Transfers ownership out of `<target>` into another binding, call, or return.
	- A direct `out` local or `in` parameter can transfer ownership implicitly into an owning local or owning return. The source cannot be read after the transfer unless reassigned. All paths must still satisfy the existing ownership rules at scope exit.
	- An `in` argument can implicitly take an `out` local, an `in` parameter, or an optional owning field eligible for `take`. Assigning into an owning binding can also implicitly take an eligible field; assigning into an owning field can take a direct `out` local or `in` parameter. Field transfers clear the source just as explicit `take` does.
	- An owning local declaration or owning return can also implicitly take an eligible field.
	- Valid on `out` locals, `in` parameters, and optional (`?`) owning member fields (`var me.field T?`, or `out me.field T?` in a tuple).
	- Invalidates `in`/`out` locals at compile time with zero runtime overhead, and nulls out (`nil`) optional member fields at runtime.

- **`free <target>`**:
	- Explicitly runs the destructor and releases heap memory.
	- On stack bindings, valid only on `out` locals or `in` parameters (for `object`/`tuple` types), **or** any `entity` reference.
	- Tuple destruction releases owned `var` fields. Owning tuple locals and `in` parameters must have their `out` fields taken, freed, or proven nil before scope cleanup or before the tuple is taken or freed. A `var` tuple is destroyed automatically at scope exit.

- **`free { ... }`**:
	- Defines a scope where embedded `free <target>` calls will be deferred to the end it's scope.
	- **NOTE**: Heap types have two global "freelist" roots each: `lost`, `dead`
	- **NOTE**: Heap types have a header with **Next Pointer** (`next`) and **Generation ID** (`genID`).
	- When an object is "lost" (by 'drop' or explict `free` call) it is placed on either the `lost`-list (when inside a 'free-scope') or `dead`-list (when outside).
	- At free-scope end `lost`-list is destructued (Generation IDs incremented) then appened to `dead`-list (available for reuse on next allocation).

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

## Type name qualifiers and marks

A type name may start with `const`, followed by the name and any generic arguments, then at most one `?` or `!`, then zero or more pointer suffixes (`*` or `[]`). Pointer suffixes can be mixed. A `?` or `!` after a pointer suffix is a syntax error.

`const T`, `const T*`, and `const T**` are valid for all types, including value types. `const` protects content, not the binding: nothing can be mutated through a `const` binding at any pointer depth, but a `const` pointer (`const T*`, `const T[]`) can itself be rebound, matching C's `const T *x`. A `const` value without pointer marks cannot be assigned, and a pointer reached through `const` storage cannot be rebound. The `!` mark requires a heap type (`memory`, `object`, or `entity`). The `?` mark also supports `ref` locals and parameters of inline-storage types (`enum`, `union`, `struct`, `piece`, `aspect`, and `tuple`): they may hold `nil` and must be checked before accessing members. Raw pointers (`T*`) are unsafe and may hold `nil` without `?`.

`ref` applies to both inline-storage and heap types. An inline-storage `ref` introduces one reference level; a heap type name already implies one reference level, so `ref` does not add another. Each `*` or `[]` suffix adds one level independently of that reference and of the `?` mark. For an inline `T`, `var a T*` has depth one and `ref b T?*` has depth two. For a heap `U`, `var x U*` and `ref y U?*` both have depth two. Existing storage restrictions still apply: for example, an `aspect` local borrows existing aspect storage.

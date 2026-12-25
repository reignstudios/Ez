# Type marks and casts

Part of the [Ez language specification](../Overview.md).

## Type name qualifiers and marks

A type name may start with `const`, followed by the name and any generic arguments, then at most one `?` or `!`, then zero or more pointer suffixes (`*` or `[]`). Pointer suffixes can be mixed. A `?` or `!` after a pointer suffix is a syntax error.

`const T`, `const T*`, and `const T**` are valid for all types, including value types. `const` protects content, not the binding: nothing can be mutated through a `const` binding at any pointer depth, but a `const` pointer (`const T*`, `const T[]`) can itself be rebound, matching C's `const T *x`. A `const` value without pointer marks cannot be assigned, and a pointer reached through `const` storage cannot be rebound. The `!` mark requires an `object` or `entity` type; `memory` and `error` have no `genID` and cannot be weakly referenced. The `?` mark applies to pass-by-reference types under both `var` and `ref` (see "Optional: `T?`"). It also supports `ref` locals and parameters of the value types (`enum`, `union`, `struct`): the `ref` adds the reference level, so they may hold `nil` and must be checked before accessing members. Raw pointers (`T*`) are unsafe and may hold `nil` without `?`.

`ref` applies to both inline-storage and heap types. An inline-storage `ref` introduces one reference level; a heap type name already implies one reference level, so `ref` does not add another. Each `*` or `[]` suffix adds one level independently of that reference and of the `?` mark. For an inline `T`, `var a T*` has depth one and `ref b T?*` has depth two. For a heap `U`, `var x U*` and `ref y U?*` both have depth two. Existing storage restrictions still apply: for example, an `aspect` local borrows existing aspect storage.

### `const` in conversions

The protection of `const` survives a conversion.

- **Adding `const` is implicit.** A `T[]` converts to a `const T[]` anywhere, and likewise for `T*` and for a borrow.
- **Dropping `const` is never implicit.** It is an error to give a `const` value to a destination that is not `const` and that refers to the value's storage: an initializer, an assignment, an argument, a return, a `ref` or `T*` taken from an element or member reached through `const`, and the receiver of a mutating function. This includes a C parameter: a `const` buffer cannot be passed to `C.Lib.free` or `C.String.memset`, whose parameters are writable.
- **A copy is not a conversion.** Reading a value out of `const` storage into a `var` of a value type copies it, and the copy is not `const`: `var n Int = items[0]`.
- **Reached through `const`.** A member, an element or an index operator result reached through a `const` value is itself `const`, at any depth.
- **An inferred type keeps `const`.** `var view = holder.items` declares a `const` pointer when the field is one.
- **Dropping `const` takes an explicit cast** (`Int[]::items`), which is allowed only in `@unsafe` code; see "Casts".
- A `const` binding can be assigned: `const` protects the content, so a constructor may build a buffer through a plain local and then assign it to a `const` field.
- Not covered yet: a `const` at an inner pointer level cannot be written, a copy of a `const` struct that holds a plain pointer yields that pointer unprotected, and a function called on a `const` value may return a borrow that is not `const`.

## Raw pointers: `T*` and `T[]`

- **`T*`**
	- Raw instance pointer (for C interop / manual buffers).
	- `T*` explicitly marks an unsafe instance pointer.
	- Inherently **unsafe**!

- **`T[]`**
	- Raw array pointer (for C interop / manual buffers).
	- `T[]` explicitly marks an unsafe array pointer.
	- It has the same C representation as `T*`, but the two are distinct kinds: `[]` points to an array, `*` to one instance.
	- Indexing has no bounds checks.

### Pointer kinds

- **Instance levels are implicit.** Trailing `*` marks are added (address-of) or removed (dereference) automatically in initializers, assignments, arguments, and returns. For `var a Int**`, `var x Int* = a` lowers to `x = *a`.
- **No arithmetic on an instance pointer.** A compound assignment (`p += 1`, `p -= 1`, and the others) on a `T*` is an error that suggests `p[] += 1`, since the value was almost certainly meant. An array pointer (`T[]`) can be moved with `+=` and `-=`.
- **Pointers bind, they do not store.** Assigning to a `T*` rebinds the pointer, so the value must have an address: `p = local` is allowed, `p = 7` and `p = a + b` are errors. Write through a pointer with a field (`p.x = 3`), an index, or the value-of form `p[]`.
- **`p[]` is the value an instance pointer points at.** `p[] = v` stores through, `var v = p[]` reads through, and `p[] += 1` updates it. Each `[]` crosses exactly one `*` level: for `pp Int**`, `pp[]` is an `Int*` and `pp[][]` is the `Int`. It is an error on an array pointer (`T[]`, write `a[0]`) and on a `Void*`. Implicit reads through a `T*` remain (`var v Int = p`); `p[]` is required only for a store, and where the choice between the address and the value matters. The same form applies to a `ref` of an inline type ([Bindings.md](Bindings.md), "Assignment").
- **A cast takes its operand as written.** It never dereferences on its own: `UIntPtr::p` is the address held by `p`, and `UIntPtr::(p[])` is the pointee's value converted. `UIntPtr::(a[0])` on an array pointer is the value of element 0, not its address. An element or variable yields its address only when the cast's target is an instance pointer to its type, as in `Int*::a[0]`; the address as an integer is `UIntPtr::(Int*::a[0])`.
- **Array levels are explicit.** Only `value[i]` crosses a `[]` mark. Apart from trailing `*` marks, the marks of the source and target must match, so `Int[]`, `Int[]*`, and `Int*[]` do not convert to `Int*`.
- **Indexing** a pointer requires a `[]` mark (or a flexible member). A value without pointer marks can only be indexed when its type declares an index operator ([Expressions.md](Expressions.md)). It first dereferences any trailing `*` marks, then indexes the last `[]`; the result is an element of the type written before that `[]`. Indexing a pointer with only `*` marks is an error.

	| Declaration | Expression | C |
	|---|---|---|
	| `d Int[]` | `var p Int* = d[i]` | `p = &d[i]` |
	| `a Int[]*` | `var z Int* = a[0]` | `z = &(*a)[0]` |
	| `b Int*[]` | `var w Int* = b[0]` | `w = b[0]` |
	| `b Int*[]` | `var r Int = b[0]` | `r = *b[0]` |

- **Array of one.** An instance converts implicitly to an array pointer of its type, as in passing a single struct to a `T[]` parameter with a count of one. This includes an element, so `data[i]` converts to a `T[]` that starts at that element.
- **`Void`.** `Void*` and `Void[]` convert to and from any pointer of either kind. A `Void[]` cannot be indexed; cast it to a typed array first.
- **C strings.** `Char*` and `Char[]` convert between one another. Indexing characters still requires `Char[]`. A `Text` converts one way, to a `const C.Char*` or `const C.Char[]`; see [Types.md](Types.md#text).
- **Casts.** `T[]::value` and `T*::value` convert between the kinds explicitly.
- Compiler-generated code (such as ECS storage and `all` loops) follows the same rules. An entity type's aspect storage is an `Aspect[]` whose elements are the aspects themselves.

## Optional: `T?`

- Optional binding (nullable). `nil` is used for validity.
- Requires a validity check before access.
- A local set from a reference that is known to be valid at that point (`ref found = me.next` inside `if me.next != nil`) is valid too, and needs no check of its own. The same holds for a weak reference.
- **Heap types** (`memory`, `object`, `entity`, `error`): valid with both owning (`var`) and borrowing (`ref`) bindings, on fields, locals, globals, parameters and returns. `var me.left Node?` is an optional owner; `ref found Item?` is an optional borrow. Valid with `in` and `out` (`in lower Node?`, `out Node?`).
- **Inline types** (`piece`, `tuple`, `aspect`, and the value types `enum`, `union`, `struct`): valid only on a `ref` local or a `ref` parameter, where the `ref` adds the reference level that can be `nil`. Their storage sits inside its owner and has no room for `nil`, so:
	- an optional owner (`var me.depth Res?` with a `piece` type) is a compile error. A resource that may be absent is an `object`, or the owner keeps a `Bool` next to it;
	- an optional `ref` field or global of an inline type is a compile error;
	- `in` and `out` cannot be optional for a `piece` or `tuple`: their lowering may pass small values by value. A factory that may find nothing fails (`fail`) in place of returning `nil`.
- Raw pointers (`T*`, `T[]`) may hold `nil` without `?`.

## Weak: `T!`

- **`T!`**
	- Weak binding (nullable).
	- Requires validity check before access.
	- Valid on `object` and `entity` types **only**. `memory` and `error` have no `genID` to support it.
	- A local, global, or field written with `!` must be declared with `ref` (`ref me.peer Node!`); `var x T!` is an error. A weak reference never owns its target.
	- Generic exception: a `var` whose type is a generic parameter `T` accepts a weak type argument, as in `List<Node!>`.
	- Null and **Generation ID** used for validity.
	- **NOTE**: Implemented as a "fat-pointer" which has a **Generation ID** value.

## Flexible array members: `var me.items[] T`

- **`var me.items[] T`**
	- Declares a trailing C flexible array member (`T _items[]`).
	- The `[]` must be contiguous.
	- Only a concrete `memory` type may declare such a field, and it must be the last instance field. No other category (`struct`, `object`, ...) supports flexible members.
	- The field cannot have an initializer. Its elements occupy trailing storage in the same allocation as the instance.
	- Indexing has no bounds checks.

## Casts

- `Type::operand` explicitly converts a value to `Type`, including C pointer types, as in `Int::count` or `C.Void*::buffer`. The type comes first and is parsed as a type slot, so a `*` or `[]` after it is always a pointer mark.
- `::` binds tighter than every binary operator and looser than `.`, calls, and indexing on its operand: `Num::i * 2.5` is `(Num::i) * 2.5`, and `T::a.b` is `T::(a.b)`. A unary operand needs no parentheses (`Int::-x`). Any other operand must be parenthesized, as in `Int::(a + b)`; so must a cast whose result is accessed or indexed, as in `(Item*::p)[0]`.
- A cast never produces an owner. `Type(args)` always constructs; `Type::value` always converts. Ez rejects direct casts between pointers and decimal values and casts involving native struct or union values without a matching `@autoCast` conversion. Conversions involving opaque C types may still be diagnosed by the C compiler.
- A cast that drops `const` from what a pointer or reference refers to (`Int[]::items` where `items` is a `const Int[]`) is allowed only in `@unsafe` code: inside a `func`, `init` or `fini` marked `@unsafe` ([Bindings.md](Bindings.md)). A cast to a value (`Int::count`) or to another `const` type is not affected.
- `@autoCast(Target)` on a source type declares a one-way implicit conversion for initialization, assignment, return values, and by-value arguments. Repeat the attribute for multiple targets. A target may use the source type's generic parameters, as in `struct Direction<T> @autoCast(Vector<T>)`.
- For Ez aggregate values, `@autoCast` reinterprets the representation and requires equal size and alignment. The declaration is responsible for matching field representations.

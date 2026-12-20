# Type marks and casts

Part of the [Ez language specification](../SPEC.md).

## Type name qualifiers and marks

A type name may start with `const`, followed by the name and any generic arguments, then at most one `?` or `!`, then zero or more pointer suffixes (`*` or `[]`). Pointer suffixes can be mixed. A `?` or `!` after a pointer suffix is a syntax error.

`const T`, `const T*`, and `const T**` are valid for all types, including value types. `const` protects content, not the binding: nothing can be mutated through a `const` binding at any pointer depth, but a `const` pointer (`const T*`, `const T[]`) can itself be rebound, matching C's `const T *x`. A `const` value without pointer marks cannot be assigned, and a pointer reached through `const` storage cannot be rebound. The `!` mark requires a heap type (`memory`, `object`, or `entity`). The `?` mark also supports `ref` locals and parameters of inline-storage types (`enum`, `union`, `struct`, `piece`, `aspect`, and `tuple`): they may hold `nil` and must be checked before accessing members. Raw pointers (`T*`) are unsafe and may hold `nil` without `?`.

`ref` applies to both inline-storage and heap types. An inline-storage `ref` introduces one reference level; a heap type name already implies one reference level, so `ref` does not add another. Each `*` or `[]` suffix adds one level independently of that reference and of the `?` mark. For an inline `T`, `var a T*` has depth one and `ref b T?*` has depth two. For a heap `U`, `var x U*` and `ref y U?*` both have depth two. Existing storage restrictions still apply: for example, an `aspect` local borrows existing aspect storage.

> **Review:** this section says the `!` mark requires a heap type (`memory`, `object`, or `entity`). The `T!` entry below says `object` and `entity` only, and [Types.md](Types.md) and [Memory.md](Memory.md) say a `memory` instance cannot be weakly referenced.

## Raw pointers: `T*` and `T[]`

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

> **Review:** the flexible-member bullet under `T*` allows a flexible member on a `struct` or an `object` "for this prototype". The "Flexible array members" section below says only a concrete `memory` type may declare one.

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

## Optional: `T?`

- **`T?`**
	- Optional binding (nullable).
	- Requires validity check before access.
	- Valid on locals with reference binding (`ref`).
	- Valid on parameters passed as reference (`ref`).
	- Valid on pass-by-reference types.
	- Null used for validity.

> **Review:** this list reads as if `?` were limited to `ref` bindings, but optional owning fields and locals (`var me.left Node?`, `out made Item?`) are used by `take`, by `var` assignment and by the examples. "Type name qualifiers and marks" above adds `ref` locals and parameters of inline-storage types. One combined list of where `?` is valid would remove the doubt.

## Weak: `T!`

- **`T!`**
	- Weak binding (nullable).
	- Requires validity check before access.
	- Valid on `object` and `entity` types **only**.
	- A local, global, or field written with `!` must be declared with `ref` (`ref me.peer Node!`); `var x T!` is an error. A weak reference never owns its target.
	- Generic exception: a `var` whose type is a generic parameter `T` accepts a weak type argument, as in `List<Node!>`.
	- Null and **Generation ID** used for validity.
	- **NOTE**: Implemented as a "fat-pointer" which has a **Generation ID** value.

## Flexible array members: `var me.items[] T`

- **`var me.items[] T`**
	- Declares a trailing C flexible array member (`T _items[]`).
	- The `[]` must be contiguous.
	- Only a concrete `memory` type may declare such a field, and it must be the last instance field.
	- The field cannot have an initializer. Its elements occupy trailing storage in the same allocation as the instance.
	- Indexing has no bounds checks.

## Casts

- `Type::operand` explicitly converts a value to `Type`, including C pointer types, as in `Int::count` or `C.Void*::buffer`. The type comes first and is parsed as a type slot, so a `*` or `[]` after it is always a pointer mark.
- `::` binds tighter than every binary operator and looser than `.`, calls, and indexing on its operand: `Num::i * 2.5` is `(Num::i) * 2.5`, and `T::a.b` is `T::(a.b)`. A unary operand needs no parentheses (`Int::-x`). Any other operand must be parenthesized, as in `Int::(a + b)`; so must a cast whose result is accessed or indexed, as in `(Item*::p)[0]`.
- A cast never produces an owner. `Type(args)` always constructs; `Type::value` always converts. Ez rejects direct casts between pointers and decimal values and casts involving native struct or union values without a matching `@as` conversion. Conversions involving opaque C types may still be diagnosed by the C compiler.
- `@as(Target)` on a source type declares a one-way implicit conversion for initialization, assignment, return values, and by-value arguments. Repeat the attribute for multiple targets. A target may use the source type's generic parameters, as in `struct Direction<T> @as(Vector<T>)`.
- For Ez aggregate values, `@as` reinterprets the representation and requires equal size and alignment. The declaration is responsible for matching field representations.

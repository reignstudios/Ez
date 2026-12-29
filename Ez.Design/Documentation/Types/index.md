---
title: Overview
description: The type categories of Ez, what each one decides, and how to choose between them.
nav_order: 2000
---

# Types

In Ez you choose a *category* when you declare a type. The category decides where instances live, how they are passed to functions, and who destroys them.

| Category | Use it for | Lives | Passed by | Destroyed |
|---|---|---|---|---|
| [`enum`](Enum.md) | A set of named constants | inline | copy | never |
| [`struct`](Struct.md) | Small plain data, such as a vector or a color | inline | copy | never |
| [`union`](Union.md) | Fields that share one storage, as in C | inline | copy | never |
| [`piece`](Piece.md) | An owned section of a larger structure | inline | reference | with its owner or scope |
| [`tuple`](Tuple.md) | A short-lived bundle of owners, borrows and data | inline, locals only | reference | at scope exit |
| [`object`](Object.md) | Something with identity, one owner and weak references | heap | reference | when its owner goes away |
| [`memory`](Memory.md) | One allocation whose size is chosen when it is made | heap | reference | when its owner goes away |
| [`error`](Error.md) | The value a `fault` carries | heap | reference | when its handler exits |
| [`entity`](Entity.md) | An instance owned by the ECS, made of aspects | heap | reference | only by `free` |
| [`aspect`](Aspect.md) | A component of an entity | the entity's storage | reference | with its entity |
| [`trait`](Trait.md) | A set of functions that types implement | | | |

## Choosing a category

- **Plain data that is cheap to copy** is a `struct`. It owns nothing, so a copy is always safe.
- **Data that owns something** (an object, a buffer, a text) and belongs to one place is a `piece`. A piece is an owned section of another structure: it sits inline in its owner and costs no allocation.
- **Something other code must be able to point at** is an `object`. An object is only needed when weak references are: it is the category that a `ref name Type!` can refer to.
- **A value that only travels**, such as several results returned together, is a `tuple`.
- **A buffer sized at run time** is a `memory`.
- **Data processed in bulk across many instances** is an `aspect` on an `entity`. See [ECS](../ECS/index.md).

## What a type can contain

| Page | What it covers |
|---|---|
| [Flags](Flags.md) | An `enum` whose values are bits (`@flags`), held as a set |
| [Members](Members.md) | Fields, member functions, type-level functions and constants |
| [Swizzles](Swizzles.md) | Fields declared together (`var me.x\|y\|z T`), read and written several at once (`v.xy`) |
| [Construction](Construction.md) | `init`, overloads, named initializers, base calls |
| [Default construction](Defaults.md) | What a field gets when an `init` does not assign it, and the `init()` the compiler writes |
| [Finalizers](Finalizers.md) | `fini` and when it runs |
| [Inheritance](Inheritance.md) | Extending a type of the same category |
| [Generics](Generics.md) | Type and value parameters |
| [Aliases](Aliases.md) | A second name for a type |
| [Extensions](Extensions.md) | `impl`, adding to a type that already exists |
| [Steps](Steps.md) | `step`, a part of a function that another file of the module writes |
| [Nodes](Nodes.md) | A part of a type declared in place, and path names into it |
| [Conversions](Conversions.md) | `@autoInit` constructors |
| [Operator overloads](OperatorOverloads.md) | `+`, `-`, `*` and `/` on your own types |
| [Indexing](Indexing.md) | `value[index]` on your own types |

## Specification

- [Type categories](../../Specification/Types.md), with the normative section for each category
- [Bindings: Function parameters and return bindings](../../Specification/Bindings.md#function-parameters-and-return-bindings), for how each category is passed

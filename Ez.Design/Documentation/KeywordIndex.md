---
title: Keyword index
description: Every Ez keyword and symbol on one page, each linked to the page that explains it.
nav_order: 30
---

# Keyword index

Every keyword of Ez, with one line on what it does and a link to its page. The symbols that act like keywords are at the end.

## Bindings and ownership

| Keyword | Description |
|---|---|
| [`var`](Ownership/Var.md) | Own a value until the end of the scope. Also declares a [local](Basics/Variables.md), a field and a [global](Modules/Globals.md). |
| [`ref`](Ownership/Ref.md) | Borrow a value without owning it. With `!` it is a [weak reference](Ownership/Weak.md). |
| [`out`](Ownership/InAndOut.md) | Own a value that must be handed on or freed explicitly. Also marks a result that hands ownership to the caller. |
| [`in`](Ownership/InAndOut.md) | Receive ownership through a parameter. |
| [`def`](Basics/Constants.md) | Name a value that is known when the program is compiled. |
| [`const`](Ownership/Const.md) | Protect what a binding refers to from being changed through it. |
| [`take`](Ownership/Take.md) | Move a value out of its current binding. |
| [`copy`](Ownership/Copy.md) | Duplicate a value and what it owns. |
| [`free`](Ownership/Free.md) | Destroy a value now. As `free { }` it is a [scope](Ownership/FreeScopes.md) that defers and batches destruction. |

## Types

| Keyword | Description |
|---|---|
| [`enum`](Types/Enum.md) | A set of named constants. |
| [`struct`](Types/Struct.md) | Small plain data that is copied. |
| [`union`](Types/Union.md) | Fields that share one storage. |
| [`object`](Types/Object.md) | A heap instance with one owner, which can be weakly referenced. |
| [`piece`](Types/Piece.md) | An owned part stored inline in a larger structure. |
| [`tuple`](Types/Tuple.md) | A bundle of owners, borrows and data that lives on the stack. |
| [`memory`](Types/Memory.md) | One heap allocation whose size is chosen when it is made. |
| [`error`](Types/Error.md) | The value a `fault` carries. |
| [`entity`](Types/Entity.md) | A type owned by the ECS and made of aspects. |
| [`aspect`](Types/Aspect.md) | A component of an entity. |
| [`trait`](Types/Trait.md) | A set of functions that types implement with `impl Type as Trait`. |
| [`impl`](Types/Extensions.md) | Add members to a type that already exists. |
| [`step`](Types/Steps.md) | A named part of a function that is written elsewhere in the type's module. |
| [`me`](Types/Members.md) | The instance, inside a type. |

## Functions and iteration

| Keyword | Description |
|---|---|
| [`func`](Basics/Functions.md) | Declare a function. |
| [`return`](Basics/Functions.md) | End a function, with or without a result. |
| [`init`](Types/Construction.md) | Set up a new value. At module level it is the program's [entry point](Modules/EntryPoint.md). |
| [`fini`](Types/Finalizers.md) | Run just before a value is destroyed. |
| [`iter`](Basics/Iterators.md) | Declare an iterator. |
| [`yield`](Basics/Iterators.md) | Hand the next value to the loop. |
| [`for`](Basics/Loops.md) | Loop forever, while a condition holds, or over an iterator. |
| [`break`](Basics/Loops.md) | Leave the innermost loop. |
| [`all`](ECS/AllLoops.md) | Visit every matching set of aspects, or every entity of a type. |

## Decisions

| Keyword | Description |
|---|---|
| [`if`](Basics/Conditions.md) | Run a block when a condition holds. |
| [`else`](Basics/Conditions.md) | Run the alternative. Followed by a condition, it tests the next one. |
| [`and`](Basics/Conditions.md) | Both conditions hold. |
| [`or`](Basics/Conditions.md) | At least one condition holds. |
| [`match`](Basics/Match.md) | Pick one branch by comparing a value with constants. |

## Error handling

| Keyword | Description |
|---|---|
| [`fail`](Errors/Fail.md) | Report an expected failure that the caller must handle on the spot. |
| [`fault`](Errors/Fault.md) | Raise an error value that passes up until it is handled. |
| [`fatal`](Errors/Fatal.md) | Stop the program with a message. |

## Modules

| Keyword | Description |
|---|---|
| [`module`](Modules/Files.md) | Declare a child module inside a file. |
| [`using`](Modules/Using.md) | Make the names of a module available without its name. |

## Built-in values

| Keyword | Description |
|---|---|
| [`true`, `false`](Basics/Bool.md) | The two `Bool` values. |
| [`nil`](Ownership/Optional.md) | "No value", for an optional, weak or raw pointer binding. |

## Reserved words

These words are taken by the language and do nothing yet.

| Keyword | Status |
|---|---|
| `continue` | Skips the rest of this pass of a [loop](Basics/Loops.md). |
| `by` | After the parameters of an `all` loop: [the rows run on every core](Library/ParallelLoops.md), in pieces of a number of rows or `*`. |
| `send` | As `send x`, makes a value [ready to go to another thread](Library/Threads.md); as `send() { }` in a type, says how. A word with this meaning only at the start of a statement, or of a member. |
| `lock` | Holds one or more [`@shared` variables](Library/SharedData.md) for a block. A word with this meaning only at the start of a statement. |
| `region` | Reserved. A named memory arena, set aside for now. See the [specification](../Specification/Memory.md#regions-set-aside). |
| `is`, `swap` | Reserved. No meaning yet. |

## Symbols

| Symbol | Description |
|---|---|
| [`#`](Basics/SourceText.md) | Starts a comment. |
| [`Type::value`](Basics/Casts.md) | Cast a value to a type. |
| [`!?`](Errors/Fail.md) | Handle a `fail`. |
| [`!!`](Errors/Fault.md) | Handle a `fault`. |
| [`??`](Errors/Fallbacks.md) | Fall back when a value is `nil`, `false` or a weak reference whose target is gone. |
| [`T?`](Ownership/Optional.md) | A type that may be `nil`. |
| [`T!`](Ownership/Weak.md) | A weak reference type. |
| [`T*`, `T[]`](C-Interop/Pointers.md) | Raw pointers to one instance and to an array. |
| [`x[]`](Ownership/Assignment.md) | The value a reference or pointer refers to. |
| [`value[i]`](Types/Indexing.md) | Index a value. |
| [`...`](C-Interop/Variadics.md) | The variable arguments of a C function. |
| [`` `value` ``](Library/TextFormatting.md) | Inside a text literal: write a value into the text. |
| [`@name`](AttributeIndex.md) | An attribute. |

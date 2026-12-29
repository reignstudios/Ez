# GuideBench tasks

Each task is given to a fresh session as written. The key is for grading and is not shown. A key names the section that holds the rule, as `ez guide` prints it, so "cites the right section" can be graded apart from "answers right".

All twenty keys were checked against the specification on 2026-12-28.

## Rule questions

| # | Task | Key | Section |
|---|---|---|---|
| 1 | Can a `struct` have a field of type `Text`? Name the section of the specification that decides it. | No. A field of a struct is an `enum`, a `union`, another `struct` or a raw pointer; `Text` is owned. | `Types.md#struct` |
| 2 | Can a `struct` declare a `fini`? | No. | `Types.md#struct` or `Construction.md#finalizers` |
| 3 | A function takes a parameter of a `struct` type and changes it. Does the caller see the change? What is written to make it so? | No, the parameter is a copy. `ref` on the parameter. | `Types.md#struct` or `Bindings.md#function-parameters-and-return-bindings` |
| 4 | May the `init` of a `struct` `fail`? | No. The initializer of a `struct` must be total. | `Errors.md#outcomes` |
| 5 | A program has an error in a file that its entry module never reaches. Which `ez` commands report it? | `check`, `test` and `parse`, and any command with `-reparse`. `build` and `run` do not. | `CInterop.md#driver-commands`, `Modules.md#loading-modules` |
| 6 | Does `-reparse` recompile the C modules? | No. `-rebuild` does. | `CInterop.md#driver-commands` or `Modules.md#loading-modules` |
| 7 | What does `ez check` write to disk? | Nothing. | `CInterop.md#driver-commands` or `Modules.md#build-output` |
| 8 | Which symbol marks a weak reference type, and which section defines it? | `T!`. | `TypeMarks.md#weak-t` |
| 9 | After `take holder.item` on an optional owning field, what does the field read? | `nil`. | `Ownership.md#copy-take-and-free` |
| 10 | Is the value of an `out` local freed automatically at the end of its scope? | No. It must be taken or freed before the scope ends. | `Bindings.md#out` |
| 11 | Inside a `free { }` scope the owner of an `object` leaves scope. When does the finalizer of the object run? | When the innermost `free { }` scope that was active exits and drains, not at the drop point. | `Ownership.md#free----scopes` |
| 12 | `Part` is an `object`. Is `Part(1).get()` allowed? | No. A fresh owner cannot be a receiver; assign it to a local first. | `Bindings.md#fresh-owners` |
| 13 | Can a `const T[]` be passed to a parameter of type `T[]`? What does it take? | Not implicitly. An explicit cast, which is allowed only in `@unsafe` code. | `TypeMarks.md#const-in-conversions` |
| 14 | A function may `fail`. Can its caller leave the failure unhandled so that it passes up by itself? | No. It is handled at the call with `!?`; `!? fail` passes it on. | `Errors.md#outcomes` |
| 15 | Does `!?` catch a `fault`? What happens to a fault nothing handles at the call? | No. It propagates after scope cleanup. | `Errors.md#outcomes` or `Errors.md#operators` |
| 16 | Can the operand of a `match` be an optional value? Must a `match` over an `enum` name every value? | No, it is rejected. No. | `ControlFlow.md#match` |
| 17 | What does `!Life` mean among the parameters of an `all` loop? | It leaves out the nodes that have the aspect `Life`, and binds nothing. | `ECS.md#ecs-iteration` |
| 18 | Can an `impl` written in another module add an instance field to a type? | No. It can add globals, constants and functions (and an `@autoInit` conversion). | `Types.md#type-extensions` |
| 19 | How many parameters does an `@autoInit` constructor take? Are two conversions applied one after the other? | Exactly one. No, conversions do not chain. | `Types.md#conversions` |
| 20 | Inside a `lock` block, may a called function take a lock of its own? | No. Inside a `lock` nothing may lock; it is an error. | `Threads.md#the-three-rules` or `Threads.md#lock` |
## Program tasks (full pass)

Graded by `ez test` of the result. To be written: six small programs, each needing one rule that is easy to get wrong (a weak reference that is checked before use, a `free { }` scope with a borrow, an `out` parameter that is handed on, a fallible `init` with `!?`, an `all` loop that frees its entity, a `match` over an `enum`).

## Fix tasks (full pass)

Graded by `ez check` of the result. Take six programs of `Ez.Tests/Fail` whose error ends with a `GUIDE:` line, and ask for the smallest change that makes the program compile and keeps what it does. The Before arm gets a compiler built without the `GUIDE:` lines.

## Compiler tasks (full pass)

Graded by the file named. To be written: six questions of the form "Where does the compiler refuse X?", each with one file as its key.

# GuideBench tasks

Each task is given to a fresh session as written. The key is for grading and is not shown. A key names the section that holds the rule, as `ez guide` prints it, so "cites the right section" can be graded apart from "answers right".

The first eight keys were checked against the specification and the documentation on 2026-12-28. **Twelve more rule questions are needed before the first pass**, one for each of: `take`, `out`, `free` scopes, fresh owners, `const`, `fail`, `fault`, `match`, `all` loops, `impl`, `@autoInit`, `lock`. Write each from the "Limits at a glance" of its page and check it against the section before it is used.

## Rule questions

| # | Task | Key | Section |
|---|---|---|---|
| 1 | Can a `struct` have a field of type `Text`? Name the section of the specification that decides it. | No. A field of a struct is an `enum`, a `union`, another `struct` or a raw pointer; `Text` is owned. | `Types.md#struct` |
| 2 | Can a `struct` declare a `fini`? | No. | `Types.md#struct` |
| 3 | A function takes a parameter of a `struct` type and changes it. Does the caller see the change? What is written to make it so? | No, the parameter is a copy. `ref` on the parameter. | `Types.md#struct` |
| 4 | May the `init` of a `struct` `fail`? | No. The initializer of a `struct` must be total. | `Errors.md#outcomes` |
| 5 | A program has an error in a file that its entry module never reaches. Which `ez` commands report it? | `check`, `test` and `parse`, and any command with `-reparse`. `build` and `run` do not. | `CInterop.md#driver-commands`, `Modules.md#loading-modules` |
| 6 | Does `-reparse` recompile the C modules? | No. `-rebuild` does. | `CInterop.md#driver-commands` |
| 7 | What does `ez check` write to disk? | Nothing. | `CInterop.md#driver-commands` |
| 8 | Which symbol marks a weak reference type, and which section defines it? | `T!`. | `TypeMarks.md#weak-t` |

## Program tasks (full pass)

Graded by `ez test` of the result. To be written: six small programs, each needing one rule that is easy to get wrong (a weak reference that is checked before use, a `free { }` scope with a borrow, an `out` parameter that is handed on, a fallible `init` with `!?`, an `all` loop that frees its entity, a `match` over an `enum`).

## Fix tasks (full pass)

Graded by `ez check` of the result. Take six programs of `Ez.Tests/Fail` whose error ends with a `GUIDE:` line, and ask for the smallest change that makes the program compile and keeps what it does. The Before arm gets a compiler built without the `GUIDE:` lines.

## Compiler tasks (full pass)

Graded by the file named. To be written: six questions of the form "Where does the compiler refuse X?", each with one file as its key.

---
title: Overview
description: What Ez is, what it is for, and where the language stands today.
nav_order: 10
---

# Ez

Ez is a compiled, strongly typed programming language built around three ideas:

- **Simple to read and write.** A small set of familiar features, without a runtime.
- **Fast by design.** Ez compiles to C today. Types say how their data is stored, so the compiler can keep data inline, batch allocations and avoid heap sprawl.
- **Memory safety without a garbage collector.** Every value has one owner. Destruction is deterministic and mostly automatic, with no tracing, no borrow-checker annotations and no lifetime variables.

It also has a built-in entity component system (ECS) for data-oriented code.

```ez
init main() { IO.print("Hello, World!") }
```

## Status

Ez is in active development. The compiler is written in C# and emits C. Expect missing pieces and breaking changes. The standard library is small: text, collections, vector math and the C standard library.

## How these pages are organized

Each page covers one feature: what it is, why it exists, an example that compiles, and its limits at a glance. The exact rules live in the [language specification](../Specification/Types.md), and every page links to the sections that hold them.

| Section | What it covers |
|---|---|
| [Getting started](GettingStarted.md) | Building the compiler and running a first program |
| [Basics](Basics/index.md) | Naming, variables, numbers, functions, control flow |
| [Types](Types/index.md) | The type categories, their members, and when to use each |
| [Ownership](Ownership/index.md) | Owners, borrows, moves, weak references, `free` |
| [Errors](Errors/index.md) | `fail`, `fault`, `fatal` and their operators |
| [Modules](Modules/index.md) | Files, packages, `using`, field access, the entry point |
| [ECS](ECS/index.md) | Entities, aspects and `all` loops |
| [Library](Library/index.md) | Text, collections, output, math, raw memory |
| [C interop](C-Interop/index.md) | Pointers, `@extern`, variadic calls, layout |
| [Tooling](Tooling/index.md) | The `ez` command, configuration, the build cache, C compilers |

Two indexes list everything by name: the [keyword index](KeywordIndex.md) and the [attribute index](AttributeIndex.md).

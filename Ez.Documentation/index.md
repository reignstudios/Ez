---
title: Overview
description: What Ez is, what it is for, and where the language stands today.
nav_order: 1
---

# Ez

Ez is a compiled, strongly typed programming language built around three ideas:

- **Simple to read and write.** A small set of familiar features, without a runtime.
- **Fast by design.** Ez compiles to C today. Types say how their data is stored, so the compiler can keep data inline, batch allocations and avoid heap sprawl.
- **Memory safety without a garbage collector.** Every value has one owner. Destruction is deterministic and mostly automatic, with no tracing, no borrow-checker annotations and no lifetime variables.

It also has a built-in entity component system (ECS) for data-oriented code.

```ez
init() {
	IO.print("Hello, World!")
}
```

## Status

Ez is in active development. The compiler is written in C# and emits C. Expect missing pieces and breaking changes. In particular, `Text` is still a thin wrapper over a C string, and the standard library is small.

These pages are a starting point. They introduce the parts of the language that have settled and leave the details to the language specification until each area is ready to document.

## Where to go next

| Page | What it covers |
|---|---|
| [Getting started](getting-started.md) | Building the compiler and running a first program |
| [Language basics](basics.md) | Naming, variables, functions, control flow |
| [Types](types.md) | The type categories and when to use each |
| [Ownership](ownership.md) | Owners, borrows, weak references, `free` |
| [Entities and aspects](ecs.md) | The built-in ECS |
| [Error handling](errors.md) | `fail`, `fault`, `fatal` and their operators |

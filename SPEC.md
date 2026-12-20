# Ez Language Specification (Draft)

This file is the index. The specification itself lives in [`Ez.Specification/`](Ez.Specification/), one file per feature category. User-facing documentation is indexed in [`DOCS.md`](DOCS.md).

| File | Covers |
|---|---|
| [Modules.md](Ez.Specification/Modules.md) | Naming rules, comments, modules and packages, `use`, field access, the `init()` entry point |
| [Types.md](Ez.Specification/Types.md) | The type categories (`enum`, `union`, `struct`, `object`, `entity`, `memory`, `error`, `aspect`, `piece`, `tuple`, `trait`), `impl` extensions, inheritance, recursion, type aliases and generic parameters |
| [TypeMarks.md](Ez.Specification/TypeMarks.md) | `const`, `T?`, `T!`, `T*`, `T[]`, pointer kinds, flexible array members, casts (`Type::value`) and `@as` |
| [Bindings.md](Ez.Specification/Bindings.md) | `def`, `var`, `ref`, `out`, fresh owners, parameters (`in`) and return bindings, definite assignment, `@unsafe` |
| [Ownership.md](Ez.Specification/Ownership.md) | `copy`, `take`, `free`, and the definition of `free { ... }` scopes with their borrow rules |
| [Memory.md](Ez.Specification/Memory.md) | Heap headers, lost and dead lists, weak-reference generations, allocators, regions (planned) |
| [Construction.md](Ez.Specification/Construction.md) | Constructors, base calls `me(args)`, named initializers, finalizers (`fini`) |
| [Functions.md](Ez.Specification/Functions.md) | Function declarations, aliases, overloads, receivers (`me`) |
| [Expressions.md](Ez.Specification/Expressions.md) | Literals, operators and precedence, operator overloads |
| [Numerics.md](Ez.Specification/Numerics.md) | `@integer` and `@decimal`, literals, aliases, conversions, arithmetic, integer iterators |
| [ControlFlow.md](Ez.Specification/ControlFlow.md) | `if`/`else`, `for`, `break`, `return`, conditions, `match`, inline iterators (`iter`, `yield`) |
| [ECS.md](Ez.Specification/ECS.md) | Entity and aspect storage, `all` loops |
| [Errors.md](Ez.Specification/Errors.md) | `fail`, `fault`, `fatal`, the `!?`, `!!` and `??` operators, fallible `init`, `error` types |
| [CInterop.md](Ez.Specification/CInterop.md) | `@extern` layouts, layout queries, C variadics, C compiler drivers |
| [CallingConventions.md](Ez.Specification/CallingConventions.md) | How the C backend passes values, results, failure status and errors |

## Conventions

- Each file covers one category and can be read on its own. Cross-references are relative links.
- "(planned)" marks a rule the compiler does not enforce or implement yet.
- A blockquote starting with **Review:** marks text that conflicts with another part of the specification or needs a decision. Remove the note when the question is settled.
- Rules are stated once. When two files need the same rule, one states it and the other links to it.

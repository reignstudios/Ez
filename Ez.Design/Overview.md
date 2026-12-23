# Ez Language Design Overview

This file is the index for the design of Ez. It covers two bodies of text:

- The [specification](#specification) in [`Specification/`](Specification/) holds the formal rules, one file per feature category.
- The [documentation](#documentation) in [`Documentation/`](Documentation/) is the user-facing guide, and the source material for the website.

The specification is the authority. When a documentation page and the specification disagree, fix the page.

## Specification (Draft)

| File | Covers |
|---|---|
| [Modules.md](Specification/Modules.md) | Naming rules, comments, modules and packages, which modules a build loads, build output and the cache, `using`, field access, the `init()` entry point |
| [Types.md](Specification/Types.md) | The type categories (`enum`, `union`, `struct`, `object`, `entity`, `memory`, `error`, `aspect`, `piece`, `tuple`, `trait`), `impl` extensions and their visibility, `@autoInit` conversions, inheritance, recursion, type aliases and generic parameters |
| [TypeMarks.md](Specification/TypeMarks.md) | `const` and its conversions, `T?`, `T!`, `T*`, `T[]`, pointer kinds and `p[]`, flexible array members, casts (`Type::value`) and `@autoCast` |
| [Bindings.md](Specification/Bindings.md) | `def`, `var`, `ref`, `out`, assignment (`=` and `x[]`), fresh owners, parameters (`in`) and return bindings, definite assignment, `@unsafe` |
| [Ownership.md](Specification/Ownership.md) | `copy`, `take`, `free`, and the definition of `free { ... }` scopes with their borrow rules |
| [Memory.md](Specification/Memory.md) | Heap headers, lost and dead lists, weak-reference generations, allocators, regions (planned) |
| [Construction.md](Specification/Construction.md) | Constructors, base calls `me(args)`, named initializers, finalizers (`fini`) |
| [Functions.md](Specification/Functions.md) | Function declarations, aliases, overloads, receivers (`me`) |
| [Expressions.md](Specification/Expressions.md) | Literals, operators and precedence, operator overloads, the index operator and setter |
| [Numerics.md](Specification/Numerics.md) | `@integer` and `@decimal`, literals, aliases, conversions, arithmetic, integer iterators |
| [ControlFlow.md](Specification/ControlFlow.md) | `if`/`else`, `for`, `break`, `return`, conditions, `match`, inline iterators (`iter`, `yield`) |
| [ECS.md](Specification/ECS.md) | Entity and aspect storage, `all` loops |
| [Errors.md](Specification/Errors.md) | `fail`, `fault`, `fatal`, the `!?`, `!!` and `??` operators, fallible `init`, `error` types |
| [CInterop.md](Specification/CInterop.md) | `@extern` layouts, layout queries, C variadics, C compiler drivers |
| [CallingConventions.md](Specification/CallingConventions.md) | How the C backend passes values, results, failure status and errors |

### Specification conventions

- Each file covers one category and can be read on its own. Cross-references are relative links.
- "(planned)" marks a rule the compiler does not enforce or implement yet.
- A blockquote starting with **Review:** marks text that conflicts with another part of the specification or needs a decision. Remove the note when the question is settled.
- Rules are stated once. When two files need the same rule, one states it and the other links to it.

## Documentation

| Page | Covers | Specification |
|---|---|---|
| [index.md](Documentation/index.md) | What Ez is and its current status | |
| [GettingStarted.md](Documentation/GettingStarted.md) | Building the compiler, Hello World, Driver commands | [CInterop.md](Specification/CInterop.md) |
| [Basics.md](Documentation/Basics.md) | Naming, variables, functions, conditions, loops, iterators, `match` | [Modules.md](Specification/Modules.md), [Numerics.md](Specification/Numerics.md), [ControlFlow.md](Specification/ControlFlow.md) |
| [Types.md](Documentation/Types.md) | Type categories, structs, objects, field access, inheritance, generics, the index operator, finalizers | [Types.md](Specification/Types.md), [Construction.md](Specification/Construction.md), [Modules.md](Specification/Modules.md) |
| [Ownership.md](Documentation/Ownership.md) | `var`, `ref`, `out`, `in`, `take`, `copy`, optional and weak references, free scopes | [Bindings.md](Specification/Bindings.md), [Ownership.md](Specification/Ownership.md), [TypeMarks.md](Specification/TypeMarks.md) |
| [ECS.md](Documentation/ECS.md) | Aspects, entities, `all` loops | [ECS.md](Specification/ECS.md) |
| [Errors.md](Documentation/Errors.md) | `fail`, `fault`, `fatal`, `!?`, `!!`, `??` | [Errors.md](Specification/Errors.md) |
| [Collections.md](Documentation/Collections.md) | The library collections: `List`, `Some`, `Many`, `Array`, `Cache`, `Stack`, `Chain` | |
| [Text.md](Documentation/Text.md) | Immutable `Text`, `copy` and `in` guidance, joining, the library functions, `TextView`, `TextBuilder`, borrows of text and of list items | [Types.md](Specification/Types.md), [Bindings.md](Specification/Bindings.md) |

### Documentation conventions

- The pages are the source material for the website. Each is a Markdown file with Jekyll front matter (`title`, `description`, `nav_order`) and can be copied or included into the site as it is. No `layout` is set, so the site's defaults decide it.
- The documentation is a seed. It covers the settled parts of the language in a user-facing way and leaves the rest to the specification. Not yet covered: `union`, `memory`, `trait`, `piece` and `tuple` in depth, raw pointers, C interop, modules and packages, and `Text`.
- Code samples use syntax taken from `Ez.Examples` and `Ez.Tests`. Keep them compilable.
- Write for someone new to Ez: short sentences, one idea per section, an example for every feature.

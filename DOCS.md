# Ez Language Documentation

This file is the index. The user-facing documentation lives in [`Ez.Documentation/`](Ez.Documentation/). The formal rules are indexed in [`SPEC.md`](SPEC.md).

| Page | Covers | Specification |
|---|---|---|
| [index.md](Ez.Documentation/index.md) | What Ez is and its current status | |
| [GettingStarted.md](Ez.Documentation/GettingStarted.md) | Building the compiler, Hello World, Driver commands | [CInterop.md](Ez.Specification/CInterop.md) |
| [Basics.md](Ez.Documentation/Basics.md) | Naming, variables, functions, conditions, loops, iterators, `match` | [Modules.md](Ez.Specification/Modules.md), [Numerics.md](Ez.Specification/Numerics.md), [ControlFlow.md](Ez.Specification/ControlFlow.md) |
| [Types.md](Ez.Documentation/Types.md) | Type categories, structs, objects, inheritance, generics, finalizers | [Types.md](Ez.Specification/Types.md), [Construction.md](Ez.Specification/Construction.md) |
| [Ownership.md](Ez.Documentation/Ownership.md) | `var`, `ref`, `out`, `in`, `take`, `copy`, optional and weak references, free scopes | [Bindings.md](Ez.Specification/Bindings.md), [Ownership.md](Ez.Specification/Ownership.md), [TypeMarks.md](Ez.Specification/TypeMarks.md) |
| [ECS.md](Ez.Documentation/ECS.md) | Aspects, entities, `all` loops | [ECS.md](Ez.Specification/ECS.md) |
| [Errors.md](Ez.Documentation/Errors.md) | `fail`, `fault`, `fatal`, `!?`, `!!`, `??` | [Errors.md](Ez.Specification/Errors.md) |

## Conventions

- The pages are the source material for the website. Each is a Markdown file with Jekyll front matter (`title`, `description`, `nav_order`) and can be copied or included into the site as it is. No `layout` is set, so the site's defaults decide it.
- The documentation is a seed. It covers the settled parts of the language in a user-facing way and leaves the rest to the specification. Not yet covered: `union`, `memory`, `trait`, `piece` and `tuple` in depth, raw pointers, C interop, modules and packages, and `Text`.
- The specification is the authority. When a page and the specification disagree, fix the page.
- Code samples use syntax taken from `Ez.Examples` and `Ez.Tests`. Keep them compilable.
- Write for someone new to Ez: short sentences, one idea per section, an example for every feature.

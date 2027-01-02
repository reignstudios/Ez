# Ez Language Design Overview

This file is the index for the design of Ez. It covers two bodies of text:

- The [specification](#specification-draft) in [`Specification/`](Specification/) holds the formal rules, one file per feature category.
- The [documentation](#documentation) in [`Documentation/`](Documentation/) is the user-facing guide, one page per feature, and the source material for the website.

**The specification holds every rule, once. A documentation page explains and links.** A rule exists only if the specification states it, so a rule is written or changed there first, and the page that covers it is updated in the same commit. A page never restates a rule in full and never adds one. When a page and the specification disagree, the page is wrong.

| | Specification | Documentation |
|---|---|---|
| Holds | Every rule, limit and lowering detail | What a feature is for, when to choose it, one compiling example, limits at a glance |
| Authority | Final | None |
| Change order | Edited first | Edited second, in the same commit |
| Front matter | None: plain Markdown | `title`, `description`, `nav_order` |
| Reader | Compiler work, and anyone who needs the exact rule | Someone learning or choosing a feature |

A third folder, [`Terminology/`](Terminology/README.md), holds the terms of `ez guide`: for each keyword, symbol, attribute and concept, where it is explained and where its rules are. **It holds no rule**, only references and one line that says what a term is. `ez guide -check` verifies every reference, and `ez suite` runs it. See [Terminology](#terminology).

## Specification (Draft)

| File | Covers |
|---|---|
| [Modules.md](Specification/Modules.md) | Naming rules, comments, modules and packages, name lookup, which modules a build loads, build output and the cache, configuration files, `using`, globals, a module that takes a trait, module aliases, generic modules, field access, the `init main()` entry point |
| [Types.md](Specification/Types.md) | The type categories (`enum` and `@flags`, `union`, `struct`, `object`, `entity`, `memory`, `error`, `aspect`, `piece`, `tuple`, `trait`), fields declared together and swizzles, nodes, `impl` extensions and their visibility, `@autoInit` conversions, inheritance, recursion, type aliases and generic parameters |
| [TypeMarks.md](Specification/TypeMarks.md) | `const` and its conversions, `T?`, `T!`, `T*`, `T[]`, pointer kinds and `p[]`, flexible array members, casts (`Type::value`) and `@autoCast` |
| [Bindings.md](Specification/Bindings.md) | `def`, `var`, `ref`, `out`, assignment (`=` and `x[]`), fresh owners, parameters (`in`) and return bindings, definite assignment, `@unsafe` |
| [Ownership.md](Specification/Ownership.md) | `copy`, `take`, `free`, the strict rules (`Strict`, `Relax`), and the definition of `free { ... }` scopes with their borrow rules |
| [Memory.md](Specification/Memory.md) | Heap headers, lost and dead lists, weak-reference generations, allocators, regions (set aside) |
| [Construction.md](Specification/Construction.md) | Constructors, base calls `me.base(args)`, calls to another `init` `me(args)`, full setup and field defaults, the compiler-written `init()`, named initializers, finalizers (`fini`) |
| [Functions.md](Specification/Functions.md) | Function declarations, aliases, overloads, receivers (`me`) |
| [Expressions.md](Specification/Expressions.md) | Literals, operators and precedence, operator overloads, the index operator and setter |
| [Numerics.md](Specification/Numerics.md) | `@integer` and `@decimal`, literals, aliases, conversions, `Bool`, arithmetic, built-in functions, integer iterators |
| [ControlFlow.md](Specification/ControlFlow.md) | `if`/`else`, `for`, `break`, `return`, conditions, `match`, inline iterators (`iter`, `yield`) |
| [ECS.md](Specification/ECS.md) | Entity and aspect storage, hosts and nodes, `all` loops, modes |
| [Errors.md](Specification/Errors.md) | `fail`, `fault`, `fatal`, the `!?`, `!!` and `??` operators, fallible `init`, `error` types |
| [CInterop.md](Specification/CInterop.md) | `@C` declarations and layouts, layout queries, C variadics, output, driver commands, `ez guide` and `ez init`, `ez find`, `ez search`, `ez describe` and `ez define`, errors as records, the Ez ISP, build modes, C compiler drivers |
| [CallingConventions.md](Specification/CallingConventions.md) | How the C backend passes values, results, failure status and errors |
| [Shaders.md](Specification/Shaders.md) | Shader modules (`module Name GPU.Shader`), kinds of shader (`trait Name GPU.Shader`), the `vert` and `frag` stages, inputs and outputs, uniforms, what a stage can reach, the GLSL and SPIR-V a build writes |
| [Threads.md](Specification/Threads.md) | `Ez.Threads`: the runtime's state for each thread, `Task`, `Thread<T Task>`, `Tasks<T Task>`; `@shared` variables, the `lock` statement and its three rules; what a thread can reach; what may move to another thread (`@sends`, `@stays`); `all ... by`. What is not built yet is named there |

### Specification conventions

- Each file covers one category and can be read on its own. Cross-references are relative links.
- "(planned)" marks a rule the compiler does not enforce or implement yet.
- A blockquote starting with **Review:** marks text that conflicts with another part of the specification or needs a decision. Remove the note when the question is settled.
- Rules are stated once. When two files need the same rule, one states it and the other links to it.
- The files carry no Jekyll front matter. The website adds it when it copies them to `/Specification/`, taking each title from the file's first heading and the order from the table above.
- Section headings are link targets of the documentation. Do not rename one without updating the links to it.

## Documentation

The documentation is nine folders under [`Documentation/`](Documentation/), one page per feature, and four pages at the top.

| Folder or page | Covers | Specification |
|---|---|---|
| [index.md](Documentation/index.md) | What Ez is, its status, the map of the folders | |
| [GettingStarted.md](Documentation/GettingStarted.md) | Building the compiler, Hello World, where the output goes | [Modules.md](Specification/Modules.md) |
| [KeywordIndex.md](Documentation/KeywordIndex.md) | Every keyword and symbol, linked to its page | |
| [AttributeIndex.md](Documentation/AttributeIndex.md) | Every `@attribute`, where it is written, linked to its page | |
| [Basics/](Documentation/Basics/index.md) | Naming, source text, variables, constants, numbers, `Bool`, functions, conditions, loops, iterators, `match`, operators, casts | [Modules.md](Specification/Modules.md), [Bindings.md](Specification/Bindings.md), [Numerics.md](Specification/Numerics.md), [Functions.md](Specification/Functions.md), [ControlFlow.md](Specification/ControlFlow.md), [Expressions.md](Specification/Expressions.md), [TypeMarks.md](Specification/TypeMarks.md) |
| [Types/](Documentation/Types/index.md) | The eleven categories, members, swizzles, construction, finalizers, inheritance, generics, aliases, extensions, nodes, conversions, operator overloads, indexing | [Types.md](Specification/Types.md), [Construction.md](Specification/Construction.md), [Functions.md](Specification/Functions.md), [Expressions.md](Specification/Expressions.md) |
| [Ownership/](Documentation/Ownership/index.md) | `var`, `ref`, `in` and `out`, assignment, fresh owners, `take`, `copy`, the strict rules, `free`, free scopes, `T?`, `T!`, `const` | [Bindings.md](Specification/Bindings.md), [Ownership.md](Specification/Ownership.md), [TypeMarks.md](Specification/TypeMarks.md), [Memory.md](Specification/Memory.md) |
| [Errors/](Documentation/Errors/index.md) | `fail`, `fault`, `fatal`, `??`, fallible `init`, totality | [Errors.md](Specification/Errors.md) |
| [Modules/](Documentation/Modules/index.md) | Files, packages, `using`, field access, globals, `@needs`, generic modules, shaders, the entry point | [Modules.md](Specification/Modules.md), [Shaders.md](Specification/Shaders.md) |
| [ECS/](Documentation/ECS/index.md) | `all` loops, aspect storage, modes, prefabs, references between entities | [ECS.md](Specification/ECS.md), [Types.md](Specification/Types.md) |
| [Library/](Documentation/Library/index.md) | `Text`, formatting, `TextBuilder`, `TextView`, the collections, `IO`, `Files`, `OS`, `Timer`, `Math`, `RAM`, `Threads` | [Types.md](Specification/Types.md) for `Text`, [Threads.md](Specification/Threads.md); the rest is the reference itself |
| [C-Interop/](Documentation/C-Interop/index.md) | Raw pointers, `@C`, variadics, text and C, `@unsafe`, layout | [TypeMarks.md](Specification/TypeMarks.md), [CInterop.md](Specification/CInterop.md), [Bindings.md](Specification/Bindings.md) |
| [Tooling/](Documentation/Tooling/index.md) | The `ez` driver, `ez guide`, `ez find`, `ez search`, `ez describe` and `ez define`, the ISP, configuration files, the build cache, C compilers | [CInterop.md](Specification/CInterop.md), [Modules.md](Specification/Modules.md) |

### Documentation conventions

- **Page shape.** Every feature page has the same parts: what the feature is, its intent (why it exists and when to choose it), one example that compiles, "limits at a glance" (about five bullets), and links into the specification sections that hold its rules.
- **The library pages are the exception.** The collections, `Math`, `IO`, `Files`, `OS`, `Timer` and `RAM` are library API and not language rules, so their pages are the reference and nothing in the specification duplicates them. `Text` keeps its specification section.
- **Front matter.** Each page has Jekyll front matter: `title`, `description` and a numeric `nav_order`. No `layout` is set, so the site's defaults decide it. `nav_order` is one sequence for the whole site: the top-level pages are below 1000, then each folder has a block of 1000 in the order of the table above (Basics 1000, Types 2000, ...), in steps of 10.
- **Folders.** Each folder has a lowercase `index.md` titled "Overview" that carries the block's first number, introduces the folder and links its pages. Other file names are PascalCase. Folders are one level deep.
- **Links** between pages are relative `.md` links (`../Types/Struct.md`), and links into the specification are relative too (`../../Specification/Types.md#struct`). The website mounts the two folders as `/Docs/` and `/Specification/` and rewrites `.md` to `.html`.
- **Examples.** Syntax comes from `Ez.Tests` and the current `Ez.Examples`. Every `ez` block is a program, or statements that compile when placed in `init main()`. Build and run it before committing: `ez check` is not enough, since it does not run the C compiler. A line that is meant to be an error is written as a comment.
- **Intent** is stated only where it is known. `TODO.md` lists the pages that still need it.
- Write for someone new to Ez: short sentences, one idea per section.

## Terminology

`ez guide <term>` prints the record of a term. The records are in seven files of [`Terminology/`](Terminology/), one for each kind of term; [`Terminology/README.md`](Terminology/README.md) has the format.

- **Find a rule with `ez guide` first.** It names the section and its lines, so the whole file need not be read.
- **A new keyword, attribute or documentation page gets a term** in the same commit. `ez guide -check` reports a keyword of the compiler or an entry of the two index pages that has none.
- **A heading of the specification that is renamed** breaks the references to it. `ez guide -check` names each one, in the terms and in the documentation pages.
- **A wrong reference is fixed where it is found.** A term that leads to a section without the rule, a word that should have found a term, a `Code` file that no longer handles it, or a `GUIDE:` line with the wrong term: correct it in the same commit as the work that met it, and report what was corrected.
- **`Desc` is one line that says what the term is.** A sentence about what a program may or must do is a rule and belongs in the specification.

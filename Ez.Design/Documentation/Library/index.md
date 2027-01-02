---
title: Overview
description: The Ez standard library, from text and collections to output, vector math and raw memory.
nav_order: 7000
---

# Library

The standard library is small. It lives in the module `Ez`, whose names are found without a `using`, and in a few child modules such as `Ez.IO`, `Ez.Files`, `Ez.Math` and `Ez.RAM`.

`Text` has compiler support and a section of the [specification](../../Specification/Types.md#text), so its pages explain and link. The collections, `IO`, `Files`, `OS`, `Timer`, `Math` and `RAM` are ordinary library code: their pages here are the reference.

| Page | What it covers |
|---|---|
| [Text](Text.md) | Immutable text: sharing, passing, joining, searching |
| [Text formatting](TextFormatting.md) | Values between backticks, `r"..."` and `p"..."` |
| [TextBuilder](TextBuilder.md) | The mutable builder |
| [TextView](TextView.md) | A borrowed run of characters |
| [Collections](Collections.md) | The seven collection types and how to choose |
| [List, Some and Many](List.md) | The growable arrays |
| [Array](Array.md) | A set number of items |
| [Cache](Cache.md) | A changing number of items with a hard limit |
| [Stack](Stack.md) | Adding and removing at one end |
| [Chain](Chain.md) | Adding and removing at both ends |
| [IO](IO.md) | `print`, `write` and `printf` |
| [Files](Files.md) | A whole file as a text, what is at a path, the names in a folder |
| [OS](OS.md) | The program's arguments, and running a command |
| [Timer](Timer.md) | A stopwatch: how long something took |
| [Math](Math.md) | Vectors, normals, matrices and quaternions |
| [RAM](RAM.md) | The allocators and the layout constants |
| [Threads](Threads.md) | Running a task on another thread |
| [Shared data and lock](SharedData.md) | `@shared` variables and the `lock` statement |
| [Parallel all loops](ParallelLoops.md) | `all ... by`: the rows of a loop on every core |

The C standard library is declared in the module `C`. See [C interop](../C-Interop/index.md).

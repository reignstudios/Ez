---
title: Overview
description: Calling C from Ez with raw pointers, extern declarations, variadic calls and layout queries.
nav_order: 8000
---

# C interop

Ez compiles to C, and it can use C directly: declare a C function or type with `@extern`, and call it. The C standard library is declared this way in the module `C` (`C.Lib`, `C.IO`, `C.String`, `C.Math` and others).

C does not know about owners, borrows or bounds, so the tools on these pages are the unsafe part of the language. Raw pointers are unchecked, and `@unsafe` switches checks off by name. The usual pattern is to keep them inside one type that has a `fini`, and to give the rest of the program a safe interface.

| Page | What it covers |
|---|---|
| [Pointers](Pointers.md) | `T*` and `T[]`, `p[]`, indexing, `Void` |
| [Extern](Extern.md) | `@extern` functions and types, `using @extern("header.h")` |
| [Variadics](Variadics.md) | Calling C functions that take `...` |
| [Text and C](TextAndC.md) | Passing a `Text` to C and making one from a C string |
| [Unsafe](Unsafe.md) | `@unsafe` on bindings, fields and functions |
| [Layout](Layout.md) | `T.memSize`, `T.memAlignment`, `C.sizeof`, `@extern` layouts |

For the allocators, see [RAM](../Library/RAM.md). For the C compilers Ez can drive, see [C compilers](../Tooling/CCompilers.md).

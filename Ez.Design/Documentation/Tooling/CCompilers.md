---
title: C compilers
description: Building Ez programs with GCC, Clang or MSVC, and choosing the C standard.
nav_order: 9040
---

# C compilers

Ez compiles to C and hands the result to a C compiler, which also links the program. GCC is the default. Clang and MSVC are chosen with an option.

| Option | Compiler | Needs |
|---|---|---|
| `-GCC` | GCC (default) | `gcc` on `PATH` |
| `-Clang` | Clang | `clang` on `PATH` |
| `-MSVC` | Microsoft Visual C | a Visual Studio Developer Command Prompt |

## Intent

C compilers exist for every platform and already optimize well, so going through C gives Ez both without a backend of its own. Supporting three compilers keeps the generated C honest: it has to be standard C, not the dialect of one of them.

## Example

```
ez build Game -Clang -O2
ez build Game -MSVC -C17
ez build Game -GCC -C11 -debug
```

## Limits at a glance

- The chosen compiler must be on `PATH`. It is used for compiling and for linking.
- GCC and Clang use C99 unless told otherwise, and compile with `-pedantic`. MSVC supports C11, its default, and C17.
- Under GCC and Clang a C math function does not set `errno` ([C compiler drivers](../../Specification/CInterop.md#c-compiler-drivers)).
- The C standard can also be set for a program with `Standard` in its [configuration file](Configuration.md).
- Raw options in a configuration file (`IncludeExtras`, `LibraryExtras`) are passed as written, so they must be ones the chosen compiler accepts.
- Layout queries and the calling convention are worked out for Windows x64 only, so far.

## Specification

- [C interop and toolchain: C compiler drivers](../../Specification/CInterop.md#c-compiler-drivers)
- [C interop and toolchain: Build modes](../../Specification/CInterop.md#build-modes)
- [Calling conventions: How values travel](../../Specification/CallingConventions.md#how-values-travel), for the per-target rule

---
title: Overview
description: The ez command-line driver, its configuration files, the build cache and the supported C compilers.
nav_order: 9000
---

# Tooling

Ez has one tool, the `ez` driver. It reads the source, writes C, and has a C compiler turn that into a program.

```
ez run Hello
```

## Intent

One command does the whole job. There is no project file to write before the first build: the folder is the project, the file name is the module, and a small `.ini` file beside a module adds what cannot be worked out, such as a C library to link.

## Pages

| Page | What it covers |
|---|---|
| [Driver](Driver.md) | Every command and option of `ez` |
| [Guide](Guide.md) | `ez guide`: from a term to its documentation and its rules |
| [Find](Find.md) | `ez find`, `ez search`, `ez describe` and `ez define`: from a name to the file and line that define it, and what a type holds |
| [ISP](ISP.md) | `ez-isp`: the server an editor starts for a jump to a definition |
| [Configuration](Configuration.md) | `.ini` files and the `EZLIB` and `EZLIBC` variables |
| [Build cache](BuildCache.md) | What is written to `bin` and `cache`, and what is rebuilt |
| [C compilers](CCompilers.md) | GCC, Clang and MSVC, and the C standard |

The examples on these pages are command lines and configuration files, not Ez code.

## Specification

- [C interop and toolchain: Driver commands](../../Specification/CInterop.md#driver-commands)
- [Modules and naming: Build output](../../Specification/Modules.md#build-output) and [Configuration files](../../Specification/Modules.md#configuration-files)

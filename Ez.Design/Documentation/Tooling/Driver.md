---
title: Driver
description: The commands and options of the ez command-line driver.
nav_order: 9010
---

# Driver

The driver is run as `ez <command> <Module> <options>`. The module is the one that holds the program's [entry point](../Modules/EntryPoint.md).

| Command | What it does |
|---|---|
| `ez build <Module>` | Builds the program |
| `ez run <Module>` | Builds the program and runs it, and reports an exit code that is not 0 |
| `ez test <Module>` | Builds the program, runs it, and reports a failed run |
| `ez check <Module>` | Checks the source. Writes nothing and builds nothing. |
| `ez parse <Module>` | Parses the source without resolving names |
| `ez write <Module>` | Writes the generated C without compiling it |
| `ez help` | Lists every command and option |
| `ez guide <term>` | Prints where a term is explained and specified. See [Guide](Guide.md). |
| `ez init` | Writes an `AGENTS.md` that tells an agent to use `ez guide` |
| `ez find <name>` | Prints where a name is defined in the working folder. See [Find](Find.md). |
| `ez search <name>` | Prints where a name is defined in the program and its libraries. See [Find](Find.md). |
| `ez describe <path>` | Prints a module, type or node and all it holds, as records. See [Find](Find.md). |
| `ez define <File> <line> <column>` | Prints what the name at a position means, as records. See [Find](Find.md). |
| `ez errors <File>` | Prints the errors of the program a file belongs to, as records. See [Find](Find.md). |

## Intent

`build` and `run` are for working on a program: they read only what the program uses, so they stay fast in a folder that holds many programs. `check` is for the whole folder: it reads every file and reports every error, and it touches nothing on disk.

## Example

```
ez run Game
ez build Game -fast -Clang
ez build Game -build out -cache out/tmp
ez check Game
ez build Game -reparse
```

## Options

| Option | Effect |
|---|---|
| `-rebuild` | Recompiles every C module, ignoring the cache |
| `-reparse` | Reads every module of every package, not only those the program reaches |
| `-build PATH` | Puts the executable in `PATH` in place of `bin` |
| `-target NAME` | Builds for a system and an architecture, as in `Linux.X64`. For another machine the C is written and not compiled |
| `-use NAME` | Turns on an option that a [configuration file](Configuration.md) declares |
| `-cache PATH` | Uses `PATH` as the cache folder |
| `-GCC`, `-Clang`, `-MSVC` | Chooses the [C compiler](CCompilers.md) |
| `-C90`, `-C99`, `-C11`, `-C17`, `-C23` | Chooses the C standard |
| `-debug`, `-safe`, `-fast` | Chooses a build mode |
| `-O0`, `-O1`, `-O2`, `-O3`, `-Ofast` | Chooses the C optimization level directly |
| `-single` | Compiles the C modules one at a time |
| `-flowStats` | Prints what the check of weak references costs: its time, and how many functions of generic types are called |
| `-strict`, `-strictText`, `-strictCopy`, `-strictMove` | Turns on all [strict rules](../Ownership/Strict.md), or one, for the modules of the program that set none |
| `-relax`, `-relaxText`, `-relaxCopy`, `-relaxMove` | Turns them off again, for an argument given before it |
| `-allocEz`, `-allocC` | Chooses the allocator for heap instances. `-allocEz` is the default. |

## Limits at a glance

- A build reads only the modules the entry module reaches. An error in a file the program does not use is reported by `check`, `test`, `parse` or `-reparse`.
- `-reparse` reads more and recompiles nothing by itself. `-rebuild` is the option that recompiles.
- Without a module name, the entry point is found only when exactly one top-level module of the folder declares one.
- A build mode is a set of options for the C compiler. Today the default build is not optimized and `-safe` adds no run-time checks; what those should promise is not decided. `-fast` is `-O3` with the small settings that make a program faster and compute the same.
- Use `-rebuild` when in doubt about the cache after changing whether a function can fail.

## Specification

- [C interop and toolchain: Driver commands](../../Specification/CInterop.md#driver-commands)
- [C interop and toolchain: Build modes](../../Specification/CInterop.md#build-modes)
- [Modules and naming: Loading modules](../../Specification/Modules.md#loading-modules), for what `-reparse` changes
- [Error handling: Effects](../../Specification/Errors.md#effects), for when `-rebuild` is needed

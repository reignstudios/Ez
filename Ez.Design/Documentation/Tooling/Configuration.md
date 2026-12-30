---
title: Configuration
description: The .ini files that configure a module, and the environment variables the compiler reads.
nav_order: 9020
---

# Configuration

A `.ini` file beside a source file configures that module. `Main.ini` belongs to `Main.z`.

## Intent

Most programs need no configuration at all. A `.ini` file carries the few things the source cannot say: where another package is, and what a module that wraps a C library needs in order to compile and link. Because the file belongs to a module, a library brings its own settings along. A program that uses the module gets them, and a program that does not is not affected.

## Example

A program that uses a package and puts its output elsewhere:

```
# Main.ini
[Ez]
PackagePaths = ../Engine, ../Physics
BuildPath = ../out
```

A module that wraps a C library:

```
# Sound.ini
[C]
IncludePaths = vendor/include
LibraryPaths = vendor/lib
LibraryNames = soundlib, m
RuntimeFiles = vendor/bin/soundlib.dll
```

A program that is built for more than one system gives what differs in sections for options:

```
# Game.ini
[C]
LibraryNames = SDL3

[C.Linux]
IncludePaths = /usr/include/SDL3

[C.Windows]
IncludePaths = C:/MSYS64/ucrt64/include
LibraryPaths = C:/MSYS64/ucrt64/lib
```

## Keys

| Section | Key | Value |
|---|---|---|
| `[Ez]` | `PackagePaths` | The [package](../Modules/Packages.md) folders the program uses |
| `[Ez]` | `BuildPath` | The build folder, in place of `bin` |
| `[Ez]` | `ProgramName` | The name of the program that is written, in place of the entry module's |
| `[Ez]` | `CachePath` | The cache folder, in place of `cache` in the build folder |
| `[Ez]` | `Options` | The options the program declares, turned on with `-use` |
| `[Ez]` | `EmptyAll` | `Allow` lets an `all` loop of the module match nothing |
| `[Ez]` | `Free` | `true` says the module and the modules in it are always entered inside a [`free { }` scope](../Ownership/FreeScopes.md) |
| `[Ez]` | `Strict` | The [strict rules](../Ownership/Strict.md) the module and the modules in it are held to: `Text`, `Copy`, `Move` or `All` |
| `[Ez]` | `Relax` | The strict rules that are off for the module and the modules in it |
| `[Ez]` | `ExecBeforeBuild` | A command run before the program is read, such as a tool that writes sources: `../Tools/bin/Gen Scene`, written the same for every system. Only a file of the working folder may give it. See [the rules](../../Specification/Modules.md#commands-around-a-build). |
| `[Ez]` | `ExecAfterBuild` | A command run after the program is built |
| `[Defs]` | `MaxPlayers`, any UpperCase name | The value that `$MaxPlayers` stands for in the module's source |
| `[Ez.Linux]` | `Claims` | Files of the module that are read only when the section applies |
| `[C]` | `Standard` | The C standard: `C90`, `C99`, `C11`, `C17` or `C23` |
| `[C]` | `InlineLimit` | How large a function the C compiler may inline |
| `[C]` | `IncludePaths` | Folders to search for C headers |
| `[C]` | `IncludeExtras` | Raw options for the C compiler |
| `[C]` | `LibraryPaths` | Folders to search for libraries |
| `[C]` | `LibraryNames` | Libraries to link, by name |
| `[C]` | `LibraryExtras` | Raw options for the linker |
| `[C]` | `RuntimeFiles` | Files to copy into the build folder, such as a DLL |

Two environment variables tell the compiler where Ez itself is:

| Variable | Points to |
|---|---|
| `EZLIB` | the `Ez.Library` folder, the library package |
| `EZLIBC` | the `Ez.Library.C` folder, which holds the runtime header `Ez.h` |

## Limits at a glance

- A list is separated by commas. A line that starts with `#` is a comment.
- A relative path is resolved from the folder that holds the `.ini` file.
- The `.ini` of a module is read only when the module is loaded. A program does not get the packages named by a module it never uses.
- `-build` and `-cache` on the command line win over `BuildPath` and `CachePath`.
- A section may be for options: `[C.Linux]`, `[C.Windows.X64]`, `[C.MSVC]`, `[Ez.Editor]`. It applies when all of them are on: the system and architecture of the target, the C compiler, and the options turned on with `-use`.
- A key is given once. The same key in two sections that both apply is an error, so nothing is merged or overridden.
- An option of your own is declared with `Options = Editor` in `[Ez]`. A section for a name nothing declares is an error.
- A file per platform needs nothing in the source: `Claims = Window-Linux.z` in `[Ez.Linux]` of `Window.ini` makes that file part of `Window` on Linux only. A claimed file that is not part of the build is not read, so its errors are found with `-target`.
- A value per platform needs no branch in the source: `SmallType = Int8` in `[Defs.Linux]` and `Int16` in `[Defs.Windows]`, then `struct Small = $SmallType`. The value is one literal or one name.
- `Standard` and `InlineLimit` are read from the entry module. `RuntimeFiles` is read from every module of the program. Raw options must suit the C compiler in use.

## Specification

- [Modules and naming: Configuration files](../../Specification/Modules.md#configuration-files)
- [Modules and naming: Options and targets](../../Specification/Modules.md#options-and-targets)
- [Modules and naming: Claimed files](../../Specification/Modules.md#claimed-files)
- [Modules and naming: Values from a configuration file](../../Specification/Modules.md#values-from-a-configuration-file-name)
- [Modules and naming: Packages](../../Specification/Modules.md#packages)
- [C interop and toolchain: Runtime header](../../Specification/CInterop.md#runtime-header)

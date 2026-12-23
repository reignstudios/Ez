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

## Keys

| Section | Key | Value |
|---|---|---|
| `[Ez]` | `PackagePaths` | The [package](../Modules/Packages.md) folders the program uses |
| `[Ez]` | `BuildPath` | The build folder, in place of `bin` |
| `[Ez]` | `CachePath` | The cache folder, in place of `cache` in the build folder |
| `[C]` | `Standard` | The C standard: `C90`, `C99`, `C11`, `C17` or `C23` |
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
- `Standard` and `RuntimeFiles` are read from the entry module. Raw options must suit the C compiler in use.

## Specification

- [Modules and naming: Configuration files](../../Specification/Modules.md#configuration-files)
- [Modules and naming: Packages](../../Specification/Modules.md#packages)
- [C interop and toolchain: Runtime header](../../Specification/CInterop.md#runtime-header)

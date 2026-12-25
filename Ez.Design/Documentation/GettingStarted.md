---
title: Getting started
description: Build the Ez compiler and run your first program.
nav_order: 20
---

# Getting started

## What you need

- The .NET SDK, to build the compiler.
- A C compiler on your `PATH`. GCC is the default; Clang and MSVC are also supported. See [C compilers](Tooling/CCompilers.md).
- Windows x64. This is the platform Ez is developed and tested on.

## Build the compiler

Build `Ez.sln`. The command-line compiler is produced at `Ez.Driver\bin\ez.exe`.

Ez finds its standard library and C runtime header through two environment variables:

| Variable | Points to |
|---|---|
| `EZLIB` | the `Ez.Library` folder |
| `EZLIBC` | the `Ez.Library.C` folder, which holds `Ez.h` |

## Hello, World

Create a file named `Hello.z`:

```ez
init main()
{
	# A simple Ez program.
	IO.print("Hello, World!")
}
```

Then, from the folder that holds the file:

```
ez run Hello
```

The file `Hello.z` is the module `Hello`, and `init main()` is the program's [entry point](Modules/EntryPoint.md). A module name starts with an upper-case letter, and so does the file.

## Where the output goes

Ez writes the executable into a `bin` folder next to your source. The generated C and the object files go into a cache folder of their own for each program:

```
bin/
  Hello.exe
  cache/
    Hello/
      C/
        src/
        obj/
```

A second run with nothing changed writes nothing. Use `-build PATH` and `-cache PATH` to put the folders somewhere else. See [Build cache](Tooling/BuildCache.md).

## The commands you will use

| Command | What it does |
|---|---|
| `ez run Hello` | Build the program and run it |
| `ez build Hello` | Build the program |
| `ez check Hello` | Check every source file in the folder without writing or building anything |

A build reads only the modules your program uses, so an error in a file the program does not reach goes unreported. `ez check`, or the `-reparse` option on a build, reads every file. All commands and options are listed under [Driver](Tooling/Driver.md).

## Where to go next

Start with the [Basics](Basics/index.md), then read [Types](Types/index.md) and [Ownership](Ownership/index.md), which is where Ez differs most from other languages.

---
title: Getting started
description: Build the Ez compiler and run your first program.
nav_order: 2
---

# Getting started

## What you need

- The .NET SDK, to build the compiler.
- A C compiler on your `PATH`. GCC is the default; Clang and MSVC are also supported.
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
init() {
	# A simple Ez program.
	IO.print("Hello, World!")
}
```

Then, from the folder that holds the file:

```
ez run Hello
```

Each `.z` file is a module named after the file. `init()` is the program's entry point. Ez writes the executable into a `bin` folder next to your source, and keeps its generated C and object files in `bin/cache`. Use `-build PATH` and `-cache PATH` to put them somewhere else.

## Commands

| Command | What it does |
|---|---|
| `ez build <Module>` | Build the program |
| `ez run <Module>` | Build the program and run it |
| `ez check <Module>` | Check the program without writing or building anything |
| `ez help` | List every command and option |

A few useful options:

| Option | Effect |
|---|---|
| `-GCC`, `-Clang`, `-MSVC` | Choose the C compiler |
| `-debug`, `-safe`, `-fast` | Choose a build mode |
| `-rebuild` | Ignore the cache and recompile everything |

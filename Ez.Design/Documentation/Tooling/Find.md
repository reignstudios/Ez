---
title: Find
description: ez find prints the file and line of every definition of a name in the working folder, and ez search looks in the libraries too.
nav_order: 9017
---

# Find

`ez find <name>` prints where a name is defined in the working folder: the file and the line of every definition. `ez search <name>` does the same for the whole program, with the library and every other package it loads.

## Intent

A name is often defined far from where it is read: a field in another file of the module, a function in an `impl`, a type two folders away. A search of the text finds every use as well, and the definition is one line among them. `ez find` reads the folder the way the compiler does and answers with the definitions alone. It resolves nothing, so it also works on a program that does not build yet.

`ez search` is for the other question: a program uses a name from the library or from another package, and the file that defines it is wanted. It reads what a build reads and resolves the structure, so it sees the program as the compiler does, and it prints first the definition the program most likely means.

## Example

```
ez find helper
```

```
[Find]
Name = helper
Func = "D:/App/Kit/Tools.z" (line 1) in Kit.Tools
Func = "D:/App/Main.z" (line 22) in Main
```

```
ez find Point sum total   # several names, each with its own block
ez find main              # the entry point, at its `init`
ez find run -run          # `-run` is looked up as a name and is not one
```

```
ez search List add
```

```
[Search]
Name = List
Type = "D:/Ez/Ez.Library/Ez-List.z" (line 3) in Ez

[Search]
Name = add
Func = "D:/Ez/Ez.Library/Ez-List.z" (line 91) in Ez.List
Func = "D:/Ez/Ez.Library/Ez-Cache.z" (line 70) in Ez.Cache
```

## Limits at a glance

- `ez find` reads only the working folder. A name of the library, or of another package, is `Not Found`: use `ez search`.
- `ez search` reads every package the program loads and needs `EZLIB`. It finds no parameter and no local.
- `ez search` orders the definitions of a name by how many files of the program write the name of what holds each. That is a hint taken from the words of the sources.
- `ez search` stops where the compiler stops: a program whose structure does not resolve gets a `Stopped` line, and a name may be missing.
- Every word is a name. Neither command has options.
- A name is one word, matched as it is written: `Point` and `point` are two names. A path such as `Kit.Tools` is not a name.
- Definitions are printed and uses are not. For `ez find` a local and a parameter are definitions too.
- A name with no definition, or a word that is no name, makes the command exit with 1.
- With `ez find`, a module that does not parse is named on a `Skipped` line, and the other modules are still read.

## Specification

- [C interop and toolchain: `ez find`](../../Specification/CInterop.md#ez-find)
- [C interop and toolchain: `ez search`](../../Specification/CInterop.md#ez-search)

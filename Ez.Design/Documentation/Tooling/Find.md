---
title: Find
description: ez find prints the file and line of every definition of a name in the working folder.
nav_order: 9017
---

# Find

`ez find <name>` prints where a name is defined in the working folder: the file and the line of every definition.

## Intent

A name is often defined far from where it is read: a field in another file of the module, a function in an `impl`, a type two folders away. A search of the text finds every use as well, and the definition is one line among them. `ez find` reads the folder the way the compiler does and answers with the definitions alone. It resolves nothing, so it also works on a program that does not build yet.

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

## Limits at a glance

- Only the working folder is read. A name of the library, or of another package, is `Not Found`.
- Every word is a name. `find` has no options.
- A name is one word, matched as it is written: `Point` and `point` are two names. A path such as `Kit.Tools` is not a name.
- Definitions are printed and uses are not. A local and a parameter are definitions too.
- A name with no definition, or a word that is no name, makes the command exit with 1.
- A module that does not parse is named on a `Skipped` line, and the other modules are still read.

## Specification

- [C interop and toolchain: `ez find`](../../Specification/CInterop.md#ez-find)

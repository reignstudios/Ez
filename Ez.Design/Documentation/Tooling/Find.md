---
title: Find
description: ez find and ez search print the file and line of every definition of a name, ez describe prints what a module, type or node holds, and ez define what the name at a position means.
nav_order: 9017
---

# Find

Four commands look a program up without building it. `ez find <name>` prints where a name is defined in the working folder. `ez search <name>` does the same for the whole program, with the library and every other package it loads. `ez describe <path>` prints a module, a type or a node and all it holds, in a form a program reads. `ez define <File> <line> <column>` prints what the name at that place means, in the same form.

## Intent

A name is often defined far from where it is read: a field in another file of the module, a function in an `impl`, a type of a library two folders away. A search of the text finds every use as well, and the definition is one line among them. These commands read the program the way the compiler does, up to its structure, and answer with the definitions alone.

`ez find` is for the code in front of you. `ez search` is for a name the program takes from somewhere else, when the file that defines it is wanted: it prints first the definition the program most likely means. `ez describe` is for a tool. An editor that offers the traits a node can take, or shows the nodes of a scene, asks the compiler what is there and reads the answer line by line. `ez define` is for a tool as well: it is what the [ISP](ISP.md) runs for a jump to a definition. An error comes in the same form with `-records`.

## Example

```
ez search helper List
```

```
[Search]
Name = helper
Func = "D:/App/Kit/Tools.z" (line 1) in Kit.Tools
Func = "D:/App/Main.z" (line 22) in Main

[Search]
Name = List
Type = "D:/Ez/Ez.Library/Ez-List.z" (line 3) in Ez
```

```
ez find Point sum count     # several names, each with its own block; only the working folder
ez find main                # the entry point, at its `init`
ez find run -run            # `-run` is looked up as a name and is not one
ez describe Scene           # the type, its fields, functions and nodes: one record a line
ez describe Scene.panel     # one node and what it holds
ez describe Rain.GUI        # a module of a library
ez define Main.z 24 18      # what the name at line 24, column 18 of Main.z means
ez check Main -records      # nothing but the error, as one record with its file, line and column
ez errors Main.z            # the same record, for the program Main.z belongs to, with no entry module named
```

A record of `ez describe` has eleven fields with a tab between them: kind, name, owner, category, type, type category, base, traits, file, line, column.

```
Type    Scene    Main                entity                          D:/App/Main.z   11  8
Var     spot     Main.Scene          var     Spot    aspect          D:/App/Main.z   14  9
Node    panel    Main.Scene          var                             D:/App/Main.z   16  9
Node    button   Main.Scene.panel    var                 Main.Named  D:/App/Main.z   20  10
```

## Limits at a glance

- All four need `EZLIB` and read what `ez check` reads. They resolve the structure and no statement, and build nothing. `ez define` resolves the statements too.
- For `ez find`, `ez search` and `ez describe` every word is a name or a path, and none is an option. `ez define` has two: `-noSearchFallback` and `-noBuildSteps`.
- A name is one word, matched as it is written: `Point` and `point` are two names. Only `ez describe` takes a path such as `Desk.Scene`.
- `ez find` prints only what the files of the working folder define. A name of the library is `Not Found`: use `ez search`.
- `ez search` leaves out parameters. Only `ez define` finds a local.
- `ez define` answers by name, with every definition of the word, when the name did not resolve.
- Definitions are printed and uses are not.
- `ez search` orders the definitions of a name by how many files of the program write the name of what holds each. That is a hint taken from the words of the sources.
- A node is named by its field, and what it holds has the path of fields as its owner: `Scene.tools.move`.
- A name with no definition, or a word that is no name, makes the command exit with 1.
- A module that does not parse gets a `Skipped` line and the others are still read. A structure that does not resolve gets a `Stopped` line, and a name may be missing.

## Specification

- [C interop and toolchain: `ez find`, `ez search`, `ez describe` and `ez define`](../../Specification/CInterop.md#ez-find-ez-search-ez-describe-and-ez-define)

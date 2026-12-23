---
title: Build cache
description: What a build writes to the bin and cache folders, and what is rebuilt when something changes.
nav_order: 9030
---

# Build cache

A build writes the executable to `bin` in the working folder, and everything it needs to avoid repeating work to `bin/cache`.

## Intent

A second build should cost as little as possible, and a build with nothing changed should cost nothing: it writes no file at all. Programs that share a folder stay independent, so building one never disturbs another.

## Example

```
bin/
  Game.exe
  Editor.exe
  cache/
    tree.ini            what has been parsed, with times and sizes
    Game/
      build.ini         the commands and timestamps of the last build
      C/
        src/*.c         generated C
        obj/*.o         compiled objects
    Editor/
      ...
```

To start over, either pass `-rebuild` or delete the `cache` folder:

```
ez build Game -rebuild
```

## Limits at a glance

- Each entry module has its own cache folder. Two programs in one folder share `bin` and nothing else, not even the compiled library modules.
- `ez check` and `ez parse` never write.
- A source file counts as unchanged when both its time and its size match the record, so a restored older file is seen as changed.
- Nothing is written into a package folder. Records about other packages are kept in the program's own `tree.ini`.
- `-rebuild` recompiles the C. It does not make the build read more files; that is `-reparse`.

## Specification

- [Modules and naming: Build output](../../Specification/Modules.md#build-output)
- [Modules and naming: The module tree](../../Specification/Modules.md#the-module-tree-treeini)
- [Modules and naming: Loading modules](../../Specification/Modules.md#loading-modules)

---
title: Files
description: How the name of a source file or folder decides the module its code belongs to.
nav_order: 5010
---

# Files

The name of a `.z` file, and of the folders it sits in, is the name of its module. There is no `module` line at the top of a file.

## Intent

The module tree can be read straight from the folder tree, and the compiler can find a module by its name without opening any file. A large module can still be split over several files, and one file can still hold several small modules.

## Example

```
Game/
  Main.z              module Main
  Main.ini            configuration of module Main
  World.z             module World
  World-Terrain.z     also module World: the text after `-` is not part of the name
  World.Units.z       module World.Units: a `.` splits the name
  World/
    Map.z             module World.Map: so does a folder
  assets/             not a module name, so never searched
  bin/                build output, never searched
```

Inside a file, `module Name { ... }` declares a child module:

```ez
module Units
{
	struct Soldier { var me.rank Int }
}

init main()
{
	var soldier Units.Soldier
	soldier.rank = 1
	IO.print("Rank `soldier.rank`")
}
```

## Limits at a glance

- Each segment of a file or folder name must be an `UpperCase` word. A `.z` file whose name breaks this is an error.
- All files of one module share one scope, so `World.z` and `World-Terrain.z` see each other's names.
- A folder without a source file below it is not a module, and a folder whose name is not a module name is skipped.
- The order of a module's files does not matter. Declarations can be used before they are written.

## Specification

- [Modules and naming: Naming and modules](../../Specification/Modules.md#naming-and-modules)
- [Modules and naming: Module-level declarations](../../Specification/Modules.md#module-level-declarations), for `module Name { ... }`
- [Modules and naming: Loading modules](../../Specification/Modules.md#loading-modules)

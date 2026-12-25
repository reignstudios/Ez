---
title: Packages
description: Folders of modules, and how a program names the packages it uses.
nav_order: 5020
---

# Packages

A package is a folder of modules. A program is made of the library package, the package of the folder it is built in, and any package it names in a configuration file.

## Intent

A package is how code is shared between programs: a library of your own is a folder, and a program that wants it says where the folder is. Nothing is installed and nothing is registered.

## Example

```
Projects/
  Engine/               a package
    Render.z            module Render
    Audio.z             module Audio
  Game/                 the working folder: the program's own package
    Main.z
    Main.ini
```

`Main.ini` names the package:

```
[Ez]
PackagePaths = ../Engine
```

`Main.z` then uses its modules by name:

```
init main()
{
    Render.start()
}
```

## Limits at a glance

- A package is named in the `.ini` of a module the program loads. A package named only by a module the program never loads is not part of the program.
- A program does not get the packages of a package it uses. It names each one it needs.
- A top-level module name belongs to one package. The same name at the top of two packages is an error.
- Modules of different packages are never siblings, so a program reads the unmarked fields of a package's types and cannot write them. See [Access](Access.md).
- A relative path is resolved from the folder of the `.ini` file.

## Specification

- [Modules and naming: Packages](../../Specification/Modules.md#packages)
- [Modules and naming: Configuration files](../../Specification/Modules.md#configuration-files)
- [Modules and naming: Field and variable access](../../Specification/Modules.md#field-and-variable-access), for packages and access

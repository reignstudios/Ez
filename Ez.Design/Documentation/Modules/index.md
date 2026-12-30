---
title: Overview
description: How Ez code is organized into modules, and how a name is found.
nav_order: 5000
---

# Modules

A module is a named scope for types, functions, constants and globals. Every source file belongs to one, and modules nest: `Ez.Math` is the module `Math` inside the module `Ez`.

## Intent

Modules give names a home, so two parts of a program can use the same name without clashing, and they are the unit of visibility: who may write a field is decided by which module the code is in. They are also what a build loads. A program pays only for the modules it names.

## Example

```ez
module Geometry
{
	struct Point
	{
		var me.x Int
		var me.y Int
		init(x Int, y Int) { me.x = x  me.y = y }
	}

	module Shapes
	{
		# `Point` is found in the enclosing module.
		func width(a Point, b Point) Int { return b.x - a.x }
	}
}

init main()
{
	var a = Geometry.Point(1, 0)
	var b = Geometry.Point(5, 0)
	IO.print("Width: `Geometry.Shapes.width(a, b)`")   # `IO` is found in the library module `Ez`.
}
```

## How a name is found

A name that is not in the current scope is searched for in the module's child modules, then in the enclosing modules and their children, then in the modules named by `using`, then in the top-level modules of every package, and last in the library module `Ez`. That last step is why `IO.print`, `Text` and `List` need no `using`.

## Limits at a glance

- A module name is one `UpperCase` word.
- A top-level module of any package can be named in full (`SDL.Window`) without `using`.
- A name in a child module hides the same name further out, because the nearer one is found first.
- A module that nothing names is not read by a build, so its errors go unreported until `ez check` or `-reparse`.

## Pages

| Page | What it covers |
|---|---|
| [Files](Files.md) | Which module a file or folder name maps to |
| [Packages](Packages.md) | Folders of modules, and how a program names the ones it uses |
| [Using](Using.md) | `using Module`, to drop the module name |
| [Access](Access.md) | Who may read and write a field: `@public`, `@private`, `@hidden` |
| [Globals](Globals.md) | Module-level `var` |
| [Needs](Needs.md) | `@needs`, a global that is destroyed before what it was made from |
| [Generic modules](GenericModules.md) | `module Name<T> { }`, and `module Name = Some.Path` for a second name |
| [Shaders](Shaders.md) | `module Name GPU.Shader { }`, a module whose `vert` and `frag` run on the GPU |
| [Entry point](EntryPoint.md) | `init main()`, where a program starts |

## Specification

- [Modules and naming](../../Specification/Modules.md): [Naming and modules](../../Specification/Modules.md#naming-and-modules), [Name lookup](../../Specification/Modules.md#name-lookup), [Module-level declarations](../../Specification/Modules.md#module-level-declarations)
- [Modules and naming: Loading modules](../../Specification/Modules.md#loading-modules)

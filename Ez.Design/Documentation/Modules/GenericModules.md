---
title: Generic modules
description: A module with type parameters, and a second name for a module.
nav_order: 5055
---

# Generic modules

`module Name<T> { ... }` is a module with type parameters. Naming it with a type for each parameter gives a module of its own: its own globals, functions and types.

## Intent

Some modules are the same thing for several types: a table of loaded meshes and a table of loaded images differ in what they hold and in nothing else. A generic module is written once, and each type it is named with gets its own table. `module Meshes = Resources<Mesh>` gives the result a plain name, and the same form, `module Name = Some.Path`, gives any module a second name.

## Example

```ez
trait Named { func me.name() Text }

struct Mesh
{
	var me.size Int
	init(size Int) { me.size = size }
	impl as Named { func me.name() Text { return "mesh" } }
}

struct Image
{
	var me.width Int
	init(width Int) { me.width = width }
	impl as Named { func me.name() Text { return "image" } }
}

# One table for each type it is named with. The argument must be `Named`.
module Resources<T Named>
{
	var list List<T>

	func add(item T)
	{
		list.add(item)
		IO.print("Added a `item.name()`, which makes `Resources.list.count`.")
	}
}

module Meshes = Resources<Mesh>
module Images = Resources<Image>
module Models = Meshes                # A second name for the same module.

init main()
{
	Meshes.add(Mesh(8))
	Models.add(Mesh(12))              # The same list as `Meshes`.
	Images.add(Image(640))

	Resources<Mesh>.add(Mesh(16))     # Named with its argument: `Meshes` again.
}
```

## Limits at a glance

- The same arguments always name the same module, so `Meshes` and `Resources<Mesh>` share one `list`.
- An argument is a complete type, written without `?`, `!` or pointer marks. A value is not an argument.
- `Resources` without arguments is an error outside its own body. Inside, it is the module being made.
- The body is checked once for each list of arguments, and an error in it says which arguments it was found with. A generic module that nothing names is not checked.
- A constraint (`T Named`) is checked where the module is named, so a wrong argument is reported there.
- It is declared in a file or a module block, not inside a type, and it cannot hold `init main()`.
- An alias is only a name: the access rules are those of the module it names.

## Specification

- [Modules and naming: Generic modules](../../Specification/Modules.md#generic-modules)
- [Modules and naming: Module aliases](../../Specification/Modules.md#module-aliases)
- [Type categories: Type aliases and generic parameters](../../Specification/Types.md#type-aliases-and-generic-parameters), for constraints

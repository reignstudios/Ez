---
title: Naming
description: How capitalization tells a type or module from everything else in Ez.
nav_order: 1010
---

# Naming

Capitalization is part of the language. A name that starts with an upper-case letter is a type or a module. A name that starts with a lower-case letter is everything else: a variable, a field, a parameter, a function, an enum value or a constant.

## Intent

The first letter tells both the reader and the compiler what a name is, without looking it up. `Shapes.Circle` can only be a type inside a module, and `circle.radius` can only be a value and its field.

## Example

```ez
module Shapes
{
	def unitRadius = 1.0

	struct Circle
	{
		var me.radius Num
	}

	func area(circle Circle) Num
	{
		return 3.14159 * circle.radius * circle.radius
	}
}

init main()
{
	var small Shapes.Circle
	small.radius = Shapes.unitRadius
	IO.print("Area: `Shapes.area(small)`")
}
```

## Limits at a glance

- The rule is enforced. A lower-case type or module name, or an upper-case enum value or constant, is an error.
- A module name is one `UpperCase` word of letters, digits and `_`.
- A source file or folder that names a module follows the same rule. See [Files](../Modules/Files.md).
- Words inside a name are joined by case (`unitRadius`, `TextBuilder`), which is the style the library uses.

## Specification

- [Modules and naming: Naming and modules](../../Specification/Modules.md#naming-and-modules)
- [Type categories: `enum`](../../Specification/Types.md#enum), for enum value names

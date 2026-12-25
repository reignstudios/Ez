---
title: Using
description: Making the names of a module available without the module name.
nav_order: 5030
---

# Using

`using Module` makes the names of that module available without writing the module name in front.

## Intent

A qualified name such as `Ez.Math.Vec2D` says exactly where a type comes from, and it gets long. `using` is for the modules a file works with all the time.

## Example

```ez
using Ez.Math

module Tools
{
	func double(value Num) Num { return value * 2 }
}

init main()
{
	var a = Vec2D(1, 2)             # Without `using`: Ez.Math.Vec2D(1, 2).
	var b = Vec2D(3, 4)
	var sum = a + b

	IO.print("Double: `Tools.double(sum.x)`")   # A module is always reachable by name.
}
```

## Limits at a glance

- `using` covers the names of that one module. It does not pass on what that module itself uses, and not the names of its enclosing modules.
- It applies to the module it is written in, not to the modules that use that module.
- `using` also brings the [extensions](../Types/Extensions.md) and [conversions](../Types/Conversions.md) of the module into view.
- `using @extern("header.h")` is a different statement: it includes a C header. See [Extern](../C-Interop/Extern.md).

## Specification

- [Modules and naming: `using`](../../Specification/Modules.md#using)
- [Modules and naming: Name lookup](../../Specification/Modules.md#name-lookup)
- [Type categories: Type extensions](../../Specification/Types.md#type-extensions), for what `using` brings into view

---
title: Extern
description: Declaring C functions, types and headers in Ez with the @C attribute.
nav_order: 8020
---

# Extern

`@C` binds an Ez declaration to something C already defines: a function, a type, or a header to include.

## Intent

Using a C library should take a declaration and nothing more. There is no wrapper to generate and no cost at the call: an `@C` function is called as the C function it names, with C's own calling convention.

The declaration is also where a C name gets an Ez name. A module of `@C` declarations, such as the library's `C.Lib`, gives a C library the same naming and the same module path as any Ez code.

## Example

```ez
using @C("stdlib.h")
using @C("string.h")

struct DivResult @C("div_t", 8, 4)         # A C type with its size and alignment.
struct File @C("FILE")                     # An opaque C type: used behind a pointer only.

func divide(x C.Int, y C.Int) DivResult @C("div")
func length(text const C.Char*) C.Size @C("strlen")
func absolute(value C.Int) C.Int @C("abs")

init main()
{
	var size = length("Hello")                  # 5
	var distance = absolute(-7)                 # 7
	var result = divide(7, 2)
	var stream File* = nil

	IO.print("`size` `distance` `DivResult.memSize` `stream == nil`")
}
```

## Limits at a glance

- An `@C` function has no body. Ez trusts the declaration: a wrong parameter type is found by the C compiler, or not at all.
- An `@C` type declared with a name only is opaque. Use it behind a pointer.
- An `@C` function cannot `fail` or `fault`.
- A C function is taken to write through every pointer parameter that is not `const`. Declare `const` what C only reads, or read-only data cannot be passed to it.
- A module that uses C headers or libraries beyond the standard ones names its include and library paths in its `.ini` file. See [Configuration](../Tooling/Configuration.md).
- The attribute is planned to be renamed to `@C`.

## Specification

- [C interop and toolchain: `@C` declarations](../../Specification/CInterop.md#extern-declarations)
- [C interop and toolchain: Layout queries and `@C` layouts](../../Specification/CInterop.md#layout-queries-and-extern-layouts)
- [Modules and naming: `using`](../../Specification/Modules.md#using), for `using @C("header.h")`
- [Calling conventions](../../Specification/CallingConventions.md)

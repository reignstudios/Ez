---
title: Attribute index
description: Every Ez attribute on one page, with where it is written and a link to the page that explains it.
nav_order: 40
---

# Attribute index

An attribute starts with `@` and is written after the declaration it belongs to: after the type of a field or variable, after the parameter list and result of a function, and after the name of a type.

```ez
struct Meters @autoCast(Feet)
{
	var me.value Num
}

struct Feet
{
	var me.value Num
}

object Tank
{
	var me.level Int @public
	var me.code Int @hidden

	init() { me.level = 0  me.code = 7 }
}

init main()
{
	var tank = Tank()
	tank.level = 3
	IO.print("Level `tank.level`")
}
```

## Access

| Attribute | Written on | Effect |
|---|---|---|
| [`@public`](Modules/Access.md) | a field or a module-level `var` | Anyone may write it. |
| [`@private`](Modules/Access.md) | a field or a module-level `var` | Only the declaring module and its child modules see it. |
| [`@hidden`](Modules/Access.md) | a field or a module-level `var` | Only the declaring module sees it. |
| [`@shared`](Library/SharedData.md) | a module-level `var` | Shared between threads, and used only inside a `lock` of it. |
| [`@sends`](Library/Threads.md) | a type | It may move to another thread although it holds a raw pointer. |
| [`@stays`](Library/Threads.md) | a type | It stays on its thread: a task cannot hold it. |

## Conversions and copies

| Attribute | Written on | Effect |
|---|---|---|
| [`@autoInit`](Types/Conversions.md) | an `init` with one parameter | The constructor is a conversion, called for you where its type is expected. |
| [`@autoCast(Target)`](Basics/Casts.md) | a type | Values of the type convert to `Target` without a cast. |
| [`@autoCopy`](Ownership/Copy.md) | a `piece` or `tuple` that declares `copy` | A value is copied for you where another owner takes it. `Text` is marked. |

## Unsafe code

| Attribute | Written on | Effect |
|---|---|---|
| [`@unsafe`](C-Interop/Unsafe.md) | a local or a field | Turns off the assignment and ownership checks for it, and its automatic cleanup. |
| [`@unsafe`](C-Interop/Unsafe.md) | a `func`, `init`, `fini` or `copy` | Marks its body as unsafe code, which may cast `const` away. |

## Functions

| Attribute | Written on | Effect |
|---|---|---|
| [`@inline`](Basics/Functions.md) | a `func`, operator or `init` with a body | Every call of the function is replaced by its body. |

## C interop

| Attribute | Written on | Effect |
|---|---|---|
| [`@C("name")`](C-Interop/Extern.md) | a `func` without a body | The function is the C function `name`. |
| [`@C("name", size, alignment)`](C-Interop/Layout.md) | a type | The type is the C type `name`. The size and alignment are needed to hold it by value. |
| [`using @C("header.h")`](C-Interop/Extern.md) | a module | Includes a C header for the module's declarations. |
| [`@toParam`](C-Interop/Variadics.md) | a field | The field is what a value of its type passes in a C variadic position. |
| [`@noFormat`](Library/TextFormatting.md) | a function | The function refuses a text literal with values between backticks. |

## Numeric types

These three declare the built-in kinds of number. The library uses them; a program rarely does.

| Attribute | Written on | Effect |
|---|---|---|
| [`@integer(signed)`](Basics/Numbers.md) | a type with an `@C` layout | The type is an integer. `signed` is `true` or `false`. |
| [`@decimal`](Basics/Numbers.md) | a type with an `@C` layout | The type is a floating-point number. |
| [`@boolean`](Basics/Bool.md) | a type with an `@C` layout | The type is a truth value, not a number. |

## Specification

- Access: [Modules and naming: Field and variable access](../Specification/Modules.md#field-and-variable-access)
- `@autoInit`: [Type categories: Conversions](../Specification/Types.md#conversions)
- `@autoCast`: [Type marks and casts: Casts](../Specification/TypeMarks.md#casts)
- `@autoCopy`: [Ownership operations: `copy`, `take` and `free`](../Specification/Ownership.md#copy-take-and-free)
- `@unsafe`: [Bindings: Definite assignment, `@unsafe` and global facts](../Specification/Bindings.md#definite-assignment-unsafe-and-global-facts)
- `@inline`: [Functions: `@inline`](../Specification/Functions.md#inline)
- `@C`: [C interop and toolchain: `@C` declarations](../Specification/CInterop.md#extern-declarations) and [Layout queries and `@C` layouts](../Specification/CInterop.md#layout-queries-and-extern-layouts)
- `@toParam` and `@noFormat`: [Type categories: `Text`](../Specification/Types.md#text) and [C interop and toolchain: C variadic functions](../Specification/CInterop.md#c-variadic-functions)
- `@integer`, `@decimal`, `@boolean`: [Numeric types: Declaring numeric types](../Specification/Numerics.md#declaring-numeric-types) and [`Bool`](../Specification/Numerics.md#bool)

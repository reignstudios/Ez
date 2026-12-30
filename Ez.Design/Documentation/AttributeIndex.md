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
| [`@required`](Types/Steps.md) | a `step` in a function | The body of the step must be written, or the program does not build. A step has this or `@optional`: without a body, nothing happens there. |

## Lifetime

| Attribute | Written on | Effect |
|---|---|---|
| [`@needs(Type)`](Modules/Needs.md) | a type | A value of it must be destroyed before the `Type` it was made from. A global of it goes first when the program ends. |

## Enums

| Attribute | Written on | Effect |
|---|---|---|
| [`@flags`](Types/Flags.md) | an `enum` | Its values are bits, and a variable holds a set of them. |
| [`@mode`](ECS/Modes.md) | an `enum` | A field of it is the mode of a host, and an `all` loop asks for the hosts in a mode. |

## Shaders

| Attribute | Written on | Effect |
|---|---|---|
| [`@GLSL("name")`](Modules/Shaders.md) | a type or a function | What it is in a shader, where the shader language has its own. |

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
- `@required` and `@optional`: [Functions: Steps](../Specification/Functions.md#steps-step)
- `@needs`: [Construction and finalization: `@needs`](../Specification/Construction.md#needs-a-value-made-from-another)
- `@flags`: [Type categories: Flags](../Specification/Types.md#flags-flags)
- `@mode`: [ECS: Modes](../Specification/ECS.md#modes-mode)
- `@GLSL`: [Shaders](../Specification/Shaders.md#types-and-functions-the-shader-language-has)
- `@C`: [C interop and toolchain: `@C` declarations](../Specification/CInterop.md#c-declarations) and [Layout queries and `@C` layouts](../Specification/CInterop.md#layout-queries-and-c-layouts)
- `@toParam` and `@noFormat`: [Type categories: `Text`](../Specification/Types.md#text) and [C interop and toolchain: C variadic functions](../Specification/CInterop.md#c-variadic-functions)
- `@integer`, `@decimal`, `@boolean`: [Numeric types: Declaring numeric types](../Specification/Numerics.md#declaring-numeric-types) and [`Bool`](../Specification/Numerics.md#bool)

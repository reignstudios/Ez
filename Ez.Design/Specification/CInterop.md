# C interop and toolchain

Part of the [Ez language specification](../Overview.md).

Raw pointers and casts are in [TypeMarks.md](TypeMarks.md). `@integer` and `@decimal` are in [Numerics.md](Numerics.md).

## Layout queries and `@extern` layouts

- On Windows x64, `T.memSize` and `T.memAlignment` are Ez compile-time `Count` values. They describe the concrete instance, including inherited storage; an explicit pointer type describes the pointer instead. C's layout operators remain direct C mappings.
- For layout queries, declare foreign layouts with `@extern("name", size, alignment)`. Both arguments must be integer compile-time expressions. Use `using Ez.RAM` to access target layout constants such as `RAM.addrSize` and `RAM.addrAlignment`. A name-only declaration can still be used for opaque types behind pointers.

## C variadic functions

An `@extern` `func` can end its parameter list with `...`, as in `func printf(format const Char*, ...) Int @extern("printf")`. It must be the last parameter and follow at least one named parameter. A call must supply every named parameter and can pass any number of further values, which are not type-checked and are passed as written (C applies its default argument promotions). Variadic arguments cannot take ownership. Functions with an Ez body cannot declare `...`. A new `Text` in a variadic position (a `+` chain, a constructor result) is lent: a temporary holds it, its characters are passed, and it is dropped when the call returns.

`@noFormat` on a function refuses a formatted text literal as any of its arguments ([Types.md](Types.md#text)). The C format functions carry it.

## Output

`Ez.IO` has three functions. `IO.print(message Text)` writes the text and ends the line. `IO.write(message Text)` writes the text exactly. Both write by count and read no format, so a `%` is a character, and both have a `const C.Char*` overload that writes a C string without making a `Text` of it. `IO.printf(format const C.Char*, ...)` is C's `printf`, marked `@noFormat`.

## C compiler drivers

- `-GCC` (default), `-Clang`, and `-MSVC` select the compiler driver used for both compilation and linking. The selected driver must be on `PATH`. For MSVC, use a Visual Studio Developer Command Prompt; MSVC supports `-C11` (default) and `-C17`. Raw `IncludeExtras` and `LibraryExtras` must use options accepted by the selected driver.

## Runtime header

- `EZLIBC` points to the directory containing the C runtime header, `Ez.h`.

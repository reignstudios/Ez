# C interop and toolchain

Part of the [Ez language specification](../Overview.md).

Raw pointers and casts are in [TypeMarks.md](TypeMarks.md). `@integer` and `@decimal` are in [Numerics.md](Numerics.md).

## `@C` declarations

`@C` binds an Ez declaration to something that C already defines. It is written after the declaration, like every attribute. An attribute that is for one backend is named in UpperCase after the backend. `@C` was written `@extern` before, which is now an error that says so.

```Ez
using @C("string.h")

struct Div @C("div_t", 8, 4)
func strlen(str const Char*) Size @C("strlen")
```

- `func name(parameters) Result @C("symbol")` declares a C function. It has no body, and a call to it is a call to `symbol` with C's own calling convention ([CallingConventions.md](CallingConventions.md)).
- `struct Name @C("c type")` names a C type. With a name only the type is opaque: it can be used behind a pointer, and its layout is not known to Ez. With a size and an alignment (below) it can be held by value and queried.
- `@GLSL("name")` is the same kind of attribute for the shader backend: it names what a type or a function is in a shader ([Shaders.md](Shaders.md)). It does not make the declaration a C one.
- `using @C("header.h")` includes a C header in the generated code of the module, for the declarations that need it ([Modules.md](Modules.md)).
- An `@C` function cannot `fail` or `fault` ([Errors.md](Errors.md), "Effects"). It is taken to write every borrowed parameter that is not `const` ([Modules.md](Modules.md), "What counts as a write").
- The library module `C` and its children (`C.Lib`, `C.IO`, `C.String`, `C.Math`, ...) declare the C standard library this way.
- Renaming the attribute to `@C` is planned (`TODO.md`).

## Layout queries and `@C` layouts

- `T.memSize` and `T.memAlignment` are Ez compile-time `Count` values, computed for the target of the build from its profile ([Modules.md](Modules.md), "The target profile"), and confirmed by the C compiler when the C is built. They describe the concrete instance, including inherited storage; an explicit pointer type describes the pointer instead. C's layout operators remain direct C mappings: `C.sizeof(T)`, `C.alignof(T)` and `C.offsetof(T, member)` are evaluated by the C compiler.
- For layout queries, declare foreign layouts with `@C("name", size, alignment)`. Both arguments must be integer compile-time expressions. The target layout constants, such as `RAM.addrSize` and `RAM.addrAlignment`, are in the library module `Ez.RAM` and are read as `RAM.addrSize`; their values come from the target profile. A name-only declaration can still be used for opaque types behind pointers.

## C variadic functions

An `@C` `func` can end its parameter list with `...`, as in `func printf(format const Char*, ...) Int @C("printf")`. It must be the last parameter and follow at least one named parameter. A call must supply every named parameter and can pass any number of further values, which are not type-checked and are passed as written (C applies its default argument promotions). Variadic arguments cannot take ownership. Functions with an Ez body cannot declare `...`. A new `Text` in a variadic position (a `+` chain, a constructor result) is lent: a temporary holds it, its characters are passed, and it is dropped when the call returns.

`@noFormat` on a function refuses a formatted text literal as any of its arguments ([Types.md](Types.md#text)). The C format functions carry it.

## Output

`Ez.IO` has three functions. `IO.print(message Text)` writes the text and ends the line. `IO.write(message Text)` writes the text exactly. Both write by count and read no format, so a `%` is a character, and both have a `const C.Char*` overload that writes a C string without making a `Text` of it. `IO.printf(format const C.Char*, ...)` is C's `printf`, marked `@noFormat`.

## Driver commands

The driver is run as `ez <command> <Module> <options>`. The module is the entry module; without one the entry point is found as described in [Modules.md](Modules.md), "Program entry point".

| Command | Does |
|---|---|
| `build` | Builds the program |
| `run` | Builds the program and runs it |
| `test` | Builds the program, runs it, and reports a failure of the run |
| `check` | Parses and resolves the program. Writes nothing and builds nothing. |
| `parse` | Parses only, without resolving names |
| `write` | Writes the generated code without compiling or linking it |
| `help` | Lists the commands and options |

`check`, `test` and `parse` load every module of every package ([Modules.md](Modules.md), "Loading modules").

| Option | Effect |
|---|---|
| `-rebuild` | Recompiles every C module, ignoring the cache |
| `-reparse` | Loads every module of every package, not only those the entry module reaches |
| `-single` | Compiles the C modules one at a time instead of in parallel |
| `-build PATH` | Places the executable in `PATH` (default `bin`) |
| `-cache PATH` | Uses `PATH` as the cache folder (default `cache`, inside the build folder) |
| `-allocEz`, `-allocC` | Selects the fixed allocator ([Memory.md](Memory.md), "Allocators") |
| `-GCC`, `-Clang`, `-MSVC` | Selects the C compiler driver (below) |
| `-C90`, `-C99`, `-C11`, `-C17`, `-C23` | Selects the C standard (below) |
| `-debug`, `-safe`, `-fast`, `-O0` to `-O3`, `-Ofast` | Selects the build mode (below) |
| `-C`, `-Ez` | Selects the backend: build to C (the default) or to Ez source |

## Build modes

A build mode is a set of options for the C compiler. It changes nothing in what the Ez compiler checks or generates.

| Option | GCC and Clang | MSVC |
|---|---|---|
| (none) | no optimization options | no optimization options |
| `-debug` | `-Og` | `/Od /Z7` |
| `-safe` | `-fno-strict-aliasing` | nothing |
| `-fast` | `-O3`, and an inline limit of 4000 | `-O3` |
| `-O0`, `-O1`, `-O2`, `-O3` | `-s -flto` and the level | `/Od`, `/O1 /GL`, `/O2 /GL`, `/O2 /Ob3 /GL`; the link gets `/LTCG` with `/GL` |
| `-Ofast` | `-s -flto -Ofast` | `/O2 /Ob3 /GL /fp:fast` |

- **`-fast` is the fastest build that computes the same.** It is `-O3` and the small settings that were measured to help and change nothing in what a program computes; it never includes `-Ofast` or another option that changes floating point results. Today it adds one setting: an `InlineLimit` of 4000 ([CallingConventions.md](CallingConventions.md), "Inlining").
	- **A configuration file wins where it gives the setting**: `InlineLimit` in `[C]` of the entry module is used in place of 4000.
	- **A level given beside it wins for the level** and the settings stay: `-fast -Ofast` is `-Ofast` with the inline limit, `-fast -O2` is `-O2` with it. The order of the two does not matter.

> **Review:** `-debug` and `-safe` have no stated promise. The table is what the driver passes today: `-safe` adds no run-time checks, and the default build is not optimized. Decide what the two guarantee.

## C compiler drivers

- `-GCC` (default), `-Clang`, and `-MSVC` select the compiler driver used for both compilation and linking. The selected driver must be on `PATH`. For MSVC, use a Visual Studio Developer Command Prompt; MSVC supports `-C11` (default) and `-C17`. Raw `IncludeExtras` and `LibraryExtras` must use options accepted by the selected driver.
- The C standard is chosen by `-C90`, `-C99`, `-C11`, `-C17` or `-C23`, or by `[C]` `Standard` in the entry module's `.ini` ([Modules.md](Modules.md), "Configuration files"). GCC and Clang default to C99 and compile with `-pedantic`.
- GCC and Clang compile every module and link with `-fno-math-errno`, in every build mode: a C math function (`sqrt`, `pow`) does not set `errno`, which lets the C compiler use the instruction of the processor with no call left for the error case. MSVC has no such option. Every module gets the same setting, since GCC does not inline between modules that differ in it; a module must not turn it back on with `IncludeExtras`.

## Runtime header

- `EZLIBC` points to the directory containing the C runtime header, `Ez.h`.
- `EZLIB` points to the library package, the `Ez.Library` folder.

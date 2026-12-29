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
| `guide`, `init` | Print where a term is documented, and write `AGENTS.md`: see [`ez guide` and `ez init`](#ez-guide-and-ez-init) |
| `find <name>..` | Prints where each name is defined in the working folder: see [`ez find`](#ez-find) |
| `search <name>..` | Prints where each name is defined in the program and every package it loads: see [`ez search`](#ez-search) |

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

## `ez guide` and `ez init`

Two commands take no module and build nothing. They are for a reader of the design, most often an agent, who needs the text about one term.

| Command | Does |
|---|---|
| `guide <term>..` | Prints where each term is explained, specified and handled by the compiler |
| `guide <term>.. -text` | The same, and under each term the text of its sections of the specification |
| `guide` | Lists every term with its kind and its sign |
| `guide -check` | Checks every reference of the terms and exits with 1 when one is wrong |
| `init` | Writes `AGENTS.md` in the working folder |

**Terms.** A term is a record of a file in `Ez.Design/Terminology` (`Keywords.ini`, `Symbols.ini`, `TypeMarks.ini`, `Attributes.ini`, `Concepts.ini`, `Tooling.ini`, `Library.ini`); the name of the file is the kind of its terms. The name of a term is a plain word of letters and digits. A term that is written with a symbol in a program has a word for a name and the symbol as its `Sign`: `weak` for `T!`, `handleFail` for `!?`, `autoCast` for `@autoCast`. A record holds references and one line that says what the term is. It never holds a rule.

**Lookup.** All the words after `guide` are tried together as one term (`ez guide free scope`). When that is no term, each word is looked up alone. A word written with `-` in front that is no option of `guide` is looked up without it, so `ez guide -reparse` finds the term of that driver option. A word matches the name of a term, then a name without regard to case, then one of the other names a record lists (`Also`), then a sign.

**Output.** One block for each term, with one key on each line:

```
[Keyword]
Term = struct
Desc = "Small plain data that is copied."
Docs = "D:/Ez/Ez.Design/Documentation/Types/Struct.md"
Spec = "D:/Ez/Ez.Design/Specification/Types.md#struct" (lines 77-85)
Code = "D:/Ez/Ez.Compiler/Syntax/Keywords/TypeDefine.cs"
See  = object, piece, tuple, copy
```

- The header is the kind of the term. `Sign` is printed when the term has one.
- A path is absolute and written with `/`. `Docs`, `Spec` and `Code` are each printed once for every reference of the record.
- A `Spec` reference names a section by the anchor of its heading. The lines of that section are read from the file when the command runs, so they are never stored and never out of date. A section ends before the next heading of the same level or above.
- `Code` is printed only when the file is on the machine.
- `See` names related terms.
- With `-text`, each section a `Spec` line names follows the block, under a line `--- File.md#anchor (lines a-b) ---`, as it stands in the file. The reader then has the rules and opens nothing.

A word that is no term prints `Invalid Term`, the word as `Term`, and a `Near` line with up to five close names when there are any. The command then exits with 1.

**Where the terms are found.** `Ez.Design` is the folder the environment variable `EZDESIGN` names, or else the folder `Ez.Design` beside the one `EZLIB` names, or else the first `Ez.Design` in a folder above the compiler. `guide` needs neither `EZLIB` nor a program.

**`guide -check`** reports: a `Docs`, `Spec` or `Code` file that is not there; an anchor with no heading; a name that two records have; a `See` that is no term; a linked entry of the keyword index or the attribute index of the documentation with no term, or whose term names another page; a link of a documentation page into the specification that leads to no heading; a keyword of the compiler with no term; a `GUIDE:` line of a compiler error that names no term; and an `AGENTS.md` of the Ez repository whose block is not the one `init` writes. The last three, and `Code`, are checked only where the compiler's source is. A documentation page that no term names is printed as a note.

**`GUIDE:` lines.** An error of the compiler may end with the line `GUIDE: ez guide <term>`, after its message and its context. The term is the one whose rule the program broke.

**`init`** writes `AGENTS.md` with one block, between the lines `<!-- ez:begin -->` and `<!-- ez:end -->`, that tells an agent to use `ez guide` and what a `GUIDE:` line is. A file that is already there is never changed: when it holds the block as `init` writes it, the command says so, and otherwise it prints the block to be added by hand. It exits with 0 in each case.

## `ez find`

`ez find <name>..` prints the file and the line of every definition of each name. It takes no module and builds nothing.

**What is read.** The package of the working folder: every module a source file below the folder gives, whether or not an entry module reaches it. Nothing else is read: not the library, and not a package a configuration file names. The sources are parsed and no name is resolved, so `find` needs no `EZLIB` and a program that does not resolve is still searched. When `EZLIB` is set, a `$Name` in a source is read from the target profile as in a build.

**Names.** Every word after `find` is a name. No word is an option: `ez find run -run` looks up `run`, and `-run` is an invalid name. A name is one word of letters, digits and `_` that starts with a letter. It is matched as it is written, so `Point` and `point` are two names. A path (`Kit.Tools`) is not a name.

**What is found.** Every definition the folder holds under that name, each as one of these kinds:

| Kind | Is |
|---|---|
| `Module` | A module. One made from files is at line 1 of each of its files; a `module Name { }` block is at its name. |
| `Type` | A type of any category, an alias, a trait or a node |
| `Generic` | A type parameter |
| `Func` | A function, an iterator or a named `init`. The entry point is found as `main`, at its `init`. |
| `Var` | A global, a constant, a field, a local, or a path name of a type (`def me.name = me.path`) |
| `Param` | A parameter |
| `Return` | A named return |
| `Value` | A value of an enum |

A definition written in an `impl` is found under the type the `impl` is written for. Code the compiler writes itself is never found. A use of a name is not a definition and is not printed.

**Output.** One block for each name, in the order the names were given. A line of the block has the kind, the file as an absolute path written with `/`, the line counted from 1, and after `in` the path of what holds the definition. The lines are in the order of the files and then of the lines.

```
[Find]
Name = helper
Func = "D:/App/Kit/Tools.z" (line 1) in Kit.Tools
Func = "D:/App/Main.z" (line 22) in Main
```

A name with no definition prints `Not Found` and the name. A word that is no name prints `Invalid Name` and the word. In both cases the other names are still looked up, and the command exits with 1.

**A module that does not parse** is named on a `Skipped` line after the blocks, with its error. The definitions read before the error are kept, and every other module is still read. A `Skipped` line does not change the exit code.

## `ez search`

`ez search <name>..` prints the file and the line of every definition of each name, in the program of the working folder and in every package it loads. It is `ez find` over more: the library and the packages of the configuration files are read too, so a name the program takes from a library is found in the library's file.

**What is read.** What `check` reads: every module of the library, of the package of the working folder, and of each package a configuration file names. `search` needs `EZLIB`. It needs no entry module, so it also works in a folder that holds several programs.

**How far the compiler goes.** The sources are parsed and their structure is resolved, and there the compiler stops: no statement is resolved, and nothing is written or built. So the structure searched is the one a build has: each `impl` is attached to its type.

**Names** are as in `ez find`: every word after `search` is a name, none is an option, and a name is matched as it is written.

**What is found.** The definitions of the structure: a module, a type, a type parameter, a function, a global, a constant, a field, a path name, a value of an enum, and the entry point as `main`. The kinds are those of `ez find`. A parameter and a local are not part of the structure and are not found; `ez find` finds them in the working folder.

**Output.** As `ez find`, under the header `[Search]`. `Not Found` and `Invalid Name` are the same, and so is the exit code.

**Order.** The definitions of one name are printed with the one the program most likely means first. A definition is counted by the files of the working folder that write the name of what holds it: the type for a member, the module for what a module holds, and its own name for a type or a module. The higher count comes first; definitions with the same count are in the order of the files and then of the lines. The count is taken from the words of the sources and not from resolved uses, so it is a hint and not a fact.

**A program that does not resolve.** The compiler stops at its first error. The definitions of the structure it had by then are still searched, and a line `Stopped` with the error follows the blocks: a name may be missing or `Not Found` because of it. A `Stopped` line does not change the exit code.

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

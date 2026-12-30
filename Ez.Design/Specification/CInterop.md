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
| `run` | Builds the program and runs it. When the program exits with a code that is not 0, the driver prints the code on the error stream, says so when the code is one the system gives a crash, and exits with that code. |
| `test` | Builds the program, runs it, and reports a failure of the run |
| `check` | Parses and resolves the program. Writes nothing and builds nothing. |
| `parse` | Parses only, without resolving names |
| `write` | Writes the generated code without compiling or linking it |
| `help` | Lists the commands and options |
| `guide`, `init` | Print where a term is documented, and write `AGENTS.md`: see [`ez guide` and `ez init`](#ez-guide-and-ez-init) |
| `find`, `search`, `describe`, `define` | Print where a name is defined, what a module, type or node holds, and what the name at a position means: see [`ez find`, `ez search`, `ez describe` and `ez define`](#ez-find-ez-search-ez-describe-and-ez-define) |
| `errors <File>` | Prints the errors of the program a file belongs to, as records: see [Errors as records](#errors-as-records--records-and-ez-errors) |

`check`, `test` and `parse` load every module of every package ([Modules.md](Modules.md), "Loading modules").

| Option | Effect |
|---|---|
| `-rebuild` | Recompiles every C module, ignoring the cache |
| `-records` | Prints nothing but the error, as one record ([Errors as records](#errors-as-records--records-and-ez-errors)) |
| `-reparse` | Loads every module of every package, not only those the entry module reaches |
| `-single` | Compiles the C modules one at a time instead of in parallel |
| `-flowStats` | Prints, with the times of the passes, the time of the check of weak references ([Bindings.md](Bindings.md), "What a `free` ends") and the number of functions of generic types that are called. It changes nothing in what is built |
| `-strict`, `-strictText`, `-strictCopy`, `-strictMove` | Turns on all strict rules, or one, for the modules of the program that set none ([Ownership.md](Ownership.md), "Strict rules") |
| `-relax`, `-relaxText`, `-relaxCopy`, `-relaxMove` | Turns them off again, for an argument given before it |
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

## `ez find`, `ez search`, `ez describe` and `ez define`

Four commands look a program up. They take no module and build nothing. All four read the program in the same way and walk it once; they differ in which definitions they print and in what form.

| Command | Prints |
|---|---|
| `find <name>..` | Every definition of each name in the working folder |
| `search <name>..` | Every definition of each name in the program and every package it loads, the one the program most likely means first |
| `describe <path>..` | A module, a type or a node and all it holds, one record a line, for a program to read |
| `define <File> <line> <column>` | What the name at a position of a file means, as records |

**What is read.** What `check` reads: every module of the library, of the package of the working folder, and of each package a configuration file names. The commands need `EZLIB`. They need no entry module, so they also work in a folder that holds several programs.

**How far the compiler goes.** The sources are parsed and their structure is resolved, and there the compiler stops: no statement is resolved, and nothing is written or built. `define` alone goes on and resolves the statements, as `check` does. So the structure is the one a build has: each `impl` is attached to its type, and a node has the fields its traits give it.

**Words.** For `find`, `search` and `describe` every word after the command is a name or a path. No word is an option: `ez find run -run` looks up `run`, and `-run` is an invalid name. A name is one word of letters, digits and `_` that starts with a letter, matched as it is written, so `Point` and `point` are two names. `find` and `search` take names. `describe` takes paths: a name, or names with a `.` between them.

**What is found.** The definitions of the structure, each as one of these kinds:

| Kind | Is |
|---|---|
| `Module` | A module. One made from files is at line 1 of each of its files; a `module Name { }` block is at its name. |
| `Type` | A type of any category, an alias or a trait |
| `Node` | A node, at the field that declares it |
| `Generic` | A type parameter |
| `Func` | A function, an iterator or an `init`. The entry point is found as `main`, at its `init`. An `init` without a name is found as `init` and a `fini` as `fini`, at the keyword. |
| `Var` | A global, a constant, a field, or a path name of a type (`def me.name = me.path`) |
| `Param` | A parameter |
| `Value` | A value of an enum |
| `Step` | A step: the `step name` in a function, and the body written for it. Both are held by the function. |

A local is not part of the structure and is not found; `define` alone gives one. Code the compiler writes itself is never found. A use of a name is not a definition and is not printed.

**The owner** of a definition is the path of what holds it: `Main.Point` for a field of `Point` in `Main`, `Main.total` for a parameter of `total`. A node is named by its field, so the owner of what a node holds is the path of fields that leads to it: `Desk.Scene.tools.move` for the node `move` of the node `tools` of `Scene`. The node above a node is therefore the last name of its owner.

**A module that does not parse** is named on a `Skipped` line with its error, and every other module is still read. **A program that does not resolve** stops the compiler at its first error: what it had by then is still walked, and a `Stopped` line names the error. In both cases a name may be missing because of it. Neither line changes the exit code.

### `find` and `search`

**Output.** One block for each name, in the order the names were given. A line of the block has the kind, the file as an absolute path written with `/`, the line counted from 1, and after `in` the owner.

```
[Find]
Name = helper
Func = "D:/App/Kit/Tools.z" (line 1) in Kit.Tools
Func = "D:/App/Main.z" (line 22) in Main
```

`search` prints the header `[Search]`. A name with no definition prints `Not Found` and the name. A word that is no name prints `Invalid Name` and the word. In both cases the other names are still looked up, and the command exits with 1. `Skipped` and `Stopped` lines follow the blocks.

**`find`** prints the definitions in the files of the working folder, in the order of the files and then of the lines.

**`search`** prints the definitions of every package, parameters excepted, with the one the program most likely means first. A definition is counted by the files of the working folder that write the name of what holds it: the type for a member, the module for what a module holds, and its own name for a type or a module. The higher count comes first; definitions with the same count are in the order of the files and then of the lines. The count is taken from the words of the sources and not from resolved uses, so it is a hint and not a fact.

A field that a trait declares is one definition, in the trait, however many types take the trait: `find` and `search` print it once.

### `describe`

`describe <path>..` prints the record of what each path means, and after it the record of everything that holds: for a module its types, functions and globals, for a type its fields, functions and nodes, for a node the same, and so on down. A path matches every definition whose owner and name end with it, so `Scene` means each `Scene` of the program and `Desk.Scene` the one in `Desk`. A node is described by its path (`Scene.tools.move`).

**Output.** One record on each line, and nothing else. The fields of a record are separated by one tab, and there are always eleven:

| Field | Holds |
|---|---|
| 1. Kind | A kind of the table above |
| 2. Name | The name |
| 3. Owner | The path of what holds it, empty at the top |
| 4. Category | The keyword of the declaration: `module`, `struct`, `entity`, `trait`, `func`, `init`, `var`, `def`, `in`, `step` |
| 5. Type | The type as it is written: of a field or a parameter, what a function returns, what an alias stands for, or the path a path name leads to. For the `step name` in a function: `@required` or `@optional`. |
| 6. Type category | The keyword of that type when it resolved: `aspect`, `piece`, `struct`; `generic` for a type parameter |
| 7. Base | What a type is declared from |
| 8. Traits | The traits a type or a node implements, each by its path, with a space between two |
| 9. File | An absolute path written with `/` |
| 10. Line | Counted from 1 |
| 11. Column | Counted from 1 |

A field that does not apply is empty. A later version may add fields after the eleventh, and never between them. The records of one path are in the order of the structure: a type, then what it holds, with the steps last. A field that a trait declares is printed for the trait and again for each type and node that takes it, each time at its place in the trait.

Other kinds report what is not a definition. Each has its text as the name:

| Kind | Name | Place |
|---|---|---|
| `NotFound` | A path or a word that means nothing | None |
| `Invalid` | A word that is no path, or what is wrong with the arguments | None |
| `Skipped` | The error of a module that did not parse | The file, line and column the error names, when it names one |
| `Stopped` | The error that stopped the compiler | The same |
| `Fallback` | The word that `define` looked up by name | None |
| `Error` | The error of a command run with `-records` | The same as `Skipped` |

After `NotFound` or `Invalid` the other paths are still described, and the command exits with 1.

### `define`

`define <File> <line> <column>` prints the record of what the name at that position of the file means: where a jump to its definition goes. The line and the column are counted from 1, a tab is one column, and the position may be anywhere in the name. The records have the form of `describe`.

- **The program** is the one of the working folder. When the folder holds several, the one the file belongs to is resolved.
- **A use** gives the definition it resolved to: a local, a parameter, a field after a `.`, a type, a module, a name inside a text. A local has the function as its owner.
- **A call** gives the one function of that name the call means.
- **A type called to make a value** (`Point()`) gives the `init` that runs, or the type when the compiler wrote that `init`.
- **A module made from files** gives one record for each of its files.
- **A definition** gives itself.
- **`ExecBeforeBuild`** of the working folder runs first, as for a build, and what it prints is dropped. When it fails, a `Stopped` record says so and the lookup goes on.

**When the name did not resolve**, because an error stopped the compiler before it or the name is in code that is resolved once for each type that takes it (a field a trait declares), the word is looked up by name as `search` does. A `Fallback` record with the word comes first, then every definition of that word.

Where no name is, or no definition is found, the command prints `NotFound` and exits with 1.

`define` has two options, which may stand anywhere after the command:

| Option | Does |
|---|---|
| `-noSearchFallback` | A name that did not resolve is not looked up by name: `NotFound` |
| `-noBuildSteps` | `ExecBeforeBuild` is not run |

### Errors as records: `-records` and `ez errors`

`-records` after `check`, `build`, `run` or `test` makes the command print nothing of its own. When it fails, it prints one record of the kind `Error` in the form above: the message on one line as the name, and the file, line and column the message names. The exit code is unchanged. What a program run by `run` or `test` prints is not held back.

`ez errors <File>` prints the errors of the program the file belongs to, each as a record of the kind `Error`, and nothing for a program without one. It reads and resolves what `define` does, needs no entry module, and builds nothing. `ExecBeforeBuild` runs first unless `-noBuildSteps` is given. It exits with 1 when it printed an error. The compiler stops at its first error, so there is one, and one more for each module that did not parse.

## The Ez ISP

`ez-isp` is the server an editor starts to ask about Ez sources. It speaks the Language Server Protocol over its standard input and output, and holds no compiler: each question is one run of `ez`, whose records it turns into the answer. What it writes to standard error is a log for the editor to show.

```
ez-isp [-ez <path>] [-noSearchFallback] [-noBuildSteps] [-noErrors]
```

| Option | Does |
|---|---|
| `-ez <path>` | Runs this driver. Without it: `ez` on the `PATH`. |
| `-noSearchFallback`, `-noBuildSteps` | Passed on to `ez define`, and the second to `ez errors` |
| `-noErrors` | A saved file is not checked |

The driver needs `EZLIB`, which the server takes from the editor that started it.

**What it answers:**

| Message | Answer |
|---|---|
| `initialize` | It gives definitions, wants no text of open files, and wants to be told of a save |
| `textDocument/didSave` | It runs `ez errors` for the file and sends `textDocument/publishDiagnostics` for the file each error is in, which may be another one. An error shown before is taken away. An error that names no place is only logged. |
| `textDocument/definition` | The places `ez define` gives for that position: none, one, or several after a `Fallback` |
| `shutdown`, `exit` | It ends, with 0 after a `shutdown` and with 1 without one |
| Any other request | The error "method not found" |
| Any other notification | Nothing |

- **Saved files only.** The server reads no text from the editor. An answer is about the files as they are on disk, and nothing runs while a file is typed.
- **The working folder of `ez`** is the folder of the program the file belongs to: the highest folder reached from the file through folders that hold `.z` files. A configuration file does not mark it, since a module may have one of its own.
- **A run of `ez` that takes more than 30 seconds** is stopped, and the answer is empty.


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

- **With GCC the link also gets `-flto-partition=one`** where a module gets `-flto`: the program is optimized as one part. GCC would split a large program and compile the parts at once, but only through `make`; without it the parts are compiled one after another, with a warning.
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

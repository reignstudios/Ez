# Modules and naming

Part of the [Ez language specification](../Overview.md).

## Naming and modules

- **UpperCase** identifiers denote types and modules.
- **lowerCase** identifiers denote variables, fields, parameters, functions, enum values, and value constants.
- Each `.z` source file belongs to the module its name maps to (the rules follow). A folder of source files is the module that holds them as child modules.
- **A module name is an UpperCase word**: an upper-case letter followed by letters, digits and `_`. This holds for a module named by a file, by a folder, and by `module Name { ... }`. A `.z` file whose name breaks the rule is an error.
- **A file or folder name maps to a module path.** A `.` and a folder separator both split the name into segments, and each segment names one module: `Ez/Math.z` and `Ez.Math.z` are both module `Ez.Math`.
- **The text after the first `-` in a segment is not part of the module name.** `Ez-List.z` and `Ez-Text.z` are both part of module `Ez`, next to `Ez.z`. This is how a large module is split over several files, and how generated code is added to a module. The text after the `-` is free-form. All files of a module share one scope.
- Each `.ini` config file which corresponds to an adjacent `.z` file provides additional configuration for the source (and its namespace). See "Configuration files".
- A folder whose name is not a module name is never searched for modules. `bin` and `cache`, which hold build output by default, are two such folders.
- A top-level module in a loaded package can be referenced by its qualified name (such as `SDL.Window`) without a `using` statement. `using` makes the target module's own names available unqualified; it does not re-export the target's imports or enclosing scopes.

## Packages

- A **package** is a folder of modules. A program has the library package, the package of the working folder, and the packages its `.ini` files name in `[Ez]` `PackagePaths`.
- A package is registered once, however many `.ini` files name it.
- The `.ini` of a module is read when the module is loaded ("Loading modules" below). A package that is named only in the `.ini` of a module the program does not load is not part of the program. A program that uses a package names it in the `.ini` of a module it loads; it does not get the packages of a package it merely lists.
- **A top-level module name belongs to one package.** The same top-level name in two packages of a program is an error that names both folders. A module of the program can still share its name with a module *inside* a library module (a top-level `IO` beside the library's `Ez.IO`); lookup then finds the nearer one first.

## Name lookup

A name that is not found in the current scope is looked up in this order:

1. the child modules of the current module;
2. the enclosing modules and their children;
3. the modules named by `using`;
4. the top-level modules of every package;
5. the library module `Ez`.

The last step is why `IO.print` and `List` need no `using`: `Ez.IO` is a child of `Ez`, and `List` is declared in `Ez`.

## Loading modules

A build reads only what the entry module can reach. The intent is that a program pays for the modules it uses, and that the programs of one folder do not depend on each other.

- The build starts from the entry module and the library modules the compiler itself relies on (`Ez`, `Ez.RAM`, `C`, `C.Lib`, `C.Math`).
- **A module is loaded whole.** All its files are read, because they share one scope, and its `.ini` files are read with them.
- **The modules that enclose a loaded module are loaded too**, because lookup reads their declarations. Their other child modules are not.
- **A child of a loaded module is loaded once its name is written.** That is: when an UpperCase word with the child's name appears anywhere in the source of a loaded module. The top-level modules of a package are the children of the package.
- The rule is wider than name lookup on purpose. A type that shares its name with a module loads that module. This costs time and never changes meaning: a module that nothing uses is not built into the program.
- A module can only be named by an UpperCase word, which is why the word is enough. Lookup itself is unchanged ("Name lookup" above).
- **A module that nothing names is not read.** Its errors are not reported, it adds nothing to the generated code, and the packages its `.ini` names are not loaded.
- `-reparse` loads every module of every package instead, and so reports the errors of every file. `ez check`, `ez test` and `ez parse` always do this: they cover the whole folder. `-reparse` does not recompile anything by itself; that is `-rebuild`.
- A folder name without a source file below it is not a module. A folder of assets named `Shaders` does not hide a type named `Shaders`.
- The order of a module's files, and of the modules in their parent, is by name. It does not depend on what was loaded first or on the file system.

## Build output

- The executable is built into a `bin` folder in the working directory, or the `[Ez]` `BuildPath`. The build cache is the `cache` folder inside the build folder, or the `[Ez]` `CachePath`.
- **Each entry module has its own folder in the cache**, named after the module. It holds `build.ini` and one folder per backend; the `C` backend keeps its generated sources in `src` and its objects in `obj`.

	```
	bin/
	  A.exe
	  B.exe
	  cache/
	    tree.ini
	    A/
	      build.ini
	      C/
	        src/*.c
	        obj/*.o
	    B/
	      ...
	```

- So two programs in one folder share `bin` and nothing else. The generated code of a library module depends on the program (which specializations of a generic type it uses), which is why it is not shared.
- `build.ini` records the compile and link commands and the object timestamps, with one pair of sections per backend (`[C last]`, `[C modules]`).
- **A build with nothing changed writes nothing**: no cache file, no generated source, no object, no executable. `ez check` and `ez parse` never write.

### The module tree (`tree.ini`)

`cache/tree.ini` is the build's record of the source files it has parsed, for the packages of every program in the working folder. It is a view of the module tree with timestamps, kept so that an unchanged branch can be trusted without reading its files.

```
format=1

[package D:\Projects\Game]
stamp=<newest time below>

[folder D:\Projects\Game\World]
stamp=<newest time of the source and .ini files in it and below it>

[file D:\Projects\Game\World\Map.z]
time=<modified time>
size=<bytes>
module=World.Map
embedded=<the `module Name { }` blocks it declares, with nesting: A, A.B>
entry=<yes when the file declares init main()>
config=<time and size of the .ini beside it, if any>
```

- **A file is unchanged when its time and size both equal the record.** "Newer" is not the test: a restored older file counts as changed.
- **A record exists for a file that was parsed.** A file that no build has reached has none, and `-reparse` records every file. A record is dropped when its file changed or is gone.
- **Stamps are raised by the compiler.** Editing a file changes neither the time of its folder nor of the folders above, so a folder's `stamp` is computed as the newest time of the files in it and of the stamps below it. A changed stamp means "something in this branch changed".
- What still has to be looked at is the folders: each folder on the path of a loaded module is listed once per build, which gives the names, times and sizes of its files. A file is opened only when its module is loaded, and folders off those paths are not touched.
- Today the records answer one question without opening a file: which top-level module declares the entry point, when the build is given no module name. The stamps are what a later cache of parsed or resolved modules is keyed on.
- The file is written in a fixed order and only when its content changes. A missing file, an unknown format number or a line that does not parse means the file is ignored and made again.
- The entries of other packages, the library included, are stored here by absolute path. Nothing is written into a package folder.

## Configuration files

A `.ini` file beside a `.z` file of the same module configures that module. It is read when the module is loaded.

- A line `[Section]` starts a section, `Key = value` sets a key, and a line that starts with `#` is a comment. Keys are not case-sensitive. A list is separated by commas.
- A relative path is resolved from the folder that holds the `.ini` file.
- A key is given once in a section. A second line for the same key is an error.

### Options and targets

- **An option** is an UpperCase word that is on or off for a build. The options that are on come from three places:
	- **The target**: one system (`Windows`, `Linux`, `MacOS`) and one architecture (`X64`, `X86`, `ARM64`, `ARM32`, `RV64`, `RV32`). The target is the machine the driver runs on, or the one named with `-target`, as in `-target Linux.X64`.
	- **The C compiler**: `GCC`, `Clang` or `MSVC`, whichever the build uses.
	- **The program**: a name declared with `Options = Demo, Editor` in `[Ez]` of a configuration file, and turned on with `-use Demo` on the command line. `Options` is given in `[Ez]` itself, not in a section for options. A declared name cannot be one of the names above.
- **A section whose name has a space is not read.** `[Node panel.start]` belongs to a tool that keeps its data in the file of the module: the compiler skips the section and its keys, and a dot in such a name is not an option.
- **A section for options.** A section header may name options after the section name, with a `.` before each: `[C.Linux]`, `[C.Linux.X64]`, `[Ez.Demo]`. The section applies when all its options are on. Their order does not matter. `[C]` has no options and always applies.
	- A key is read from the section that applies and holds it. Every section in the table below can be written for options.
	- **A key in two sections that both apply is an error** that names both. Nothing is merged and neither wins: `LibraryNames` in `[C]` and in `[C.Linux]` collide on Linux, so a key that differs for one target is given for each target and not in `[C]`.
	- An option in a header that is neither a target or compiler option nor declared in a configuration file of the program is an error. A misspelled option is then reported, and is not a section that never applies.
	- `-use` of a name that no loaded configuration file declares is an error.
- **A target that is not this machine.** With `-target` for another system or architecture, the sections for that target apply and the C is written, and the driver stops before the C compiler.

### Claimed files

- Every file `Name.z` and `Name-Anything.z` of a folder is part of the module `Name`. A configuration file of the module may **claim** some of them for options: `Claims = Window-Linux.z` in `[Ez.Linux]` of `Window.ini`.
- **A claimed file is part of the module only when a section that claims it applies.** In any other build it is not read at all, so nothing in it is checked. A file that nothing claims is always part of the module.
- A file may be claimed by several sections, as in `[Ez.Linux]` and `[Ez.MacOS]` for one file, and is part of the module when at least one of them applies. Two claimed files may both be part of one build.
- A claim is the file name of one of the module's own source files. A name that is not one is an error in every build, whether or not the section applies.
- `Claims` in `[Ez]` without options is an error, since it would claim nothing.
- The `.ini` beside a claimed file that is not part of the build is not read either.

### Values from a configuration file: `$Name`

- `$Name` in the source stands for the value of `Name` in `[Defs]` of a configuration file, as if the value were written there. `Name` is an UpperCase word.
- **The value is one literal** (a number, which may be negative, a text without values in backticks, a character, `true` or `false`) **or one name**, which may be a path (`Int8`, `Ez.Math.Vec2.zero`). An expression, generic arguments or a mark is an error where the `$Name` is read.
- What the value names is looked up by the ordinary rules from where the `$Name` is written, and an error in it is reported at that line.
- **Lookup.** The name is looked up in `[Defs]`, and its sections for options (`[Defs.Linux]`), of the configuration files of the module the source file belongs to. When none of them gives it, it is looked up in the target profile. A name with no value for the build is an error that says where it was looked for: nothing stands for a missing value.
- A name given in two sections that both apply, or in two configuration files of one module, is an error.
- `$Name` is not read inside a comment or the characters of a text. Between the backticks of a text it is read as anywhere else.
- A key in `[Defs]` that is not an UpperCase word is an error.
- `$if`, `$else` and `$end` are reserved, and `$"..."` is reserved for IDs; each is an error today.

### The target profile

- Each target has a profile: the file `targets/<System>.<Architecture>.ini` in the library package, as in `targets/Linux.X64.ini`. A target without a profile cannot be built for.
- `[Layout]` gives the size and alignment, in bytes, of an address and of the C types `short`, `int`, `long`, `long long`, `float`, `double`, `long double` and `wchar_t`, as `LongSize` and `LongAlignment`. These are the values of `Ez.RAM.longSize` and the like, from which the `C` module declares its types ([CInterop.md](CInterop.md)), and every layout the compiler computes starts from them.
- `[ABI]` `Returns` names how a `struct` is returned ([CallingConventions.md](CallingConventions.md), "How values travel").
- `[Build]` `ExecutableSuffix` is what follows the program's name (`.exe`).
- A profile is a configuration file, so a section may be for options: `[Layout.MSVC]` holds what differs under that compiler.
- **The C checks the layouts.** For every type it writes, the C backend has the C compiler confirm the size the compiler computed, and under C11 or later the alignment too. A profile that does not describe the machine fails when the C is compiled, with the name of the type, and not when the program runs.

```ini
[Ez]
Options = Editor

[C]
LibraryNames = SDL3

[C.Linux]
IncludePaths = "/usr/include/SDL3/"

[C.Windows.X64]
IncludePaths = "C:\MSYS64\ucrt64\include"
LibraryPaths = "C:\MSYS64\ucrt64\lib"

[Ez.Editor]
BuildPath = bin-editor
```

| Section | Key | Value |
|---|---|---|
| `[Ez]` | `PackagePaths` | A list of package folders the program uses ("Packages") |
| `[Ez]` | `BuildPath` | The build folder, in place of `bin`. `-build PATH` on the command line wins. |
| `[Ez]` | `ProgramName` | The name of the program that is written, in place of the name of the entry module: `ProgramName = Rain` in `Editor.ini` builds `Rain.exe` on Windows and `Rain` elsewhere. It is a file name without a folder, and the system's ending is added to it. Only the entry module's file is asked. The module keeps its name in the code. |
| `[Ez]` | `CachePath` | The cache folder, in place of `cache` inside the build folder. `-cache PATH` wins. |
| `[Ez]` | `Options` | A list of the options the program declares ("Options and targets") |
| `[Defs]` | any UpperCase name | The value `$Name` stands for in the source of the module ("Values from a configuration file") |
| `[Ez.Option]` | `Claims` | A list of the module's files that are part of it only in a build where the section applies ("Claimed files") |
| `[Ez]` | `EmptyAll` | `Allow` or `Error`: whether an `all` loop of the module may match nothing ([ECS.md](ECS.md), "ECS iteration"). `Error` when it is not given. It holds for the module and the modules in it, and a module in it may say otherwise. It does not reach the modules that use this one. |
| `[Ez]` | `Free` | `true` or `false`: whether the module is always entered inside a `free { }` scope ([Ownership.md](Ownership.md), "A module that is always inside a free scope"). `false` when it is not given. It holds for the module and the modules in it, and a module in it may say otherwise. It does not reach the modules that use this one. |
| `[Ez]` | `Strict` | A list of the strict rules that are on for the module: `Text`, `Copy`, `Move` or `All` ([Ownership.md](Ownership.md), "Strict rules"). It holds for the module and the modules in it, and a module in it may say otherwise. It does not reach the modules that use this one. |
| `[Ez]` | `Relax` | A list of the strict rules that are off for the module, with the same names and the same reach |
| `[Ez]` | `ExecBeforeBuild` | A command the driver runs before it reads the program ("Commands around a build") |
| `[Ez]` | `ExecAfterBuild` | A command the driver runs after it has built the program ("Commands around a build") |
| `[C]` | `Standard` | The C standard for the build: `C90`, `C99`, `C11`, `C17` or `C23`. Read from the entry module, and used when no `-C..` option is given. |
| `[C]` | `InlineLimit` | A whole number above 0: the size up to which the C compiler inlines a function. Read from the entry module, and given to every module ([CallingConventions.md](CallingConventions.md), "Inlining"). |
| `[C]` | `IncludePaths` | A list of folders searched for C headers when this module is compiled |
| `[C]` | `IncludeExtras` | A list of raw compiler options added when this module is compiled |
| `[C]` | `LibraryPaths` | A list of folders searched for libraries at link time |
| `[C]` | `LibraryNames` | A list of libraries to link, by name (`m` links `libm`) |
| `[C]` | `LibraryExtras` | A list of raw linker options |
| `[C]` | `RuntimeFiles` | A list of files copied into the build folder, such as a DLL the program loads. Read from every module of the program, so a package names what the library it links needs. |

The link keys (`LibraryPaths`, `LibraryNames`, `LibraryExtras`) are read from every module the program uses a function or variable of. A module that only declares C with `@C` is one of them: it has nothing to compile, and still says what to link.

The environment variable `EZLIB` names the library package folder (`Ez.Library`), and `EZLIBC` the folder of the C runtime header ([CInterop.md](CInterop.md)).

### Commands around a build

A configuration file in the working folder may name a command for the driver to run, so that a tool which writes sources (a generator) is part of `ez build` and `ez run`:

```ini
[Ez]
ExecBeforeBuild = "../Tools/bin/Gen" Scene
ExecAfterBuild = echo built
```

- **`ExecBeforeBuild`** runs before any source is read, for every command that reads the program: `build`, `run`, `test`, `check`, `parse` and `write`. A file it writes is part of that build.
- **`ExecAfterBuild`** runs after the program is built, and before it is run by `run` or `test`. A command that builds nothing (`check`) does not run it.
- The value is one command, given whole to the shell of the system (`cmd /c` on Windows, `/bin/sh -c` elsewhere), in the working folder. A section with a system (`[Ez.Windows]`) gives a command for that system only.
- **A command that starts with the path of a program** (its first word has a `/` or a `\` in it, in quotes or not) is written once for every system: with `/`, and without the ending a system adds (`../Tools/bin/Gen`, which is `Gen.exe` on Windows). The path is from the working folder. The program must be there: when it is not, the build stops with an error that says so, since the usual reason is a tool of the project that was not built yet. A first word without a slash (`echo`, `python`) is left to the shell to find.
- Every `.ini` file of the working folder that has the key is asked, in the order of their names, whether or not the program uses the module it belongs to. So a folder that holds several programs runs the commands of all of them.
- **Only the working folder is asked.** The configuration file of a package, or of a module in a folder below, cannot make the driver run a command.
- The command runs on every such build: the driver does not ask whether anything changed. A generator should leave a file alone when it would write the same text, so that a build with nothing changed writes nothing.
- A command that cannot be started, or that ends with a code other than 0, stops the build with an error that names the key, the file and the command.

## Source text

- A comment starts with `#` and runs to the end of the line.
- Statements are separated by line breaks or simply by whitespace; there is no statement terminator. Blocks are delimited by `{` and `}`.
- `nil`, `true` and `false` are the built-in literals for "no value" and the two `Bool` values.

## `using`

- `using Module` makes the names of `Module` available unqualified in the current module, as in `using Ez.Math`. It does not re-export them.
- The module is named from a top-level module of a package (`using Ez.Math`), or by a name found from where the `using` is written: a nested module, a module alias, or a generic module with its arguments (`using Resources<Mesh>`). See "Module aliases" and "Generic modules".
- `using @C("header.h")` includes a C header for the module's `@C` declarations ([CInterop.md](CInterop.md)).

## Module-level declarations

A module can contain type declarations, `impl` blocks, functions (`func`), iterators (`iter`), globals (`var name Type = value`), constants (`def name = value`), nested modules (`module Name { ... }`), shader modules (`module Name GPU.Shader { ... }`), module aliases (`module Name = Some.Path`), generic modules (`module Name<T> { ... }`), and one entry point.

- **Nested modules.** `module Name { ... }` declares a child module inside a file. It follows the rules of a child module named by a file or folder.
- **Globals.** A module-level `var` is a global: `var total Int = 0`, or `var root Node?` without a value.
	- The initializer must be a compile-time value ([Bindings.md](Bindings.md), `def`) and must be total ([Errors.md](Errors.md)). A constructor call is not accepted yet (`TODO.md`).
	- A global declared without a value is assigned by code before it is read, usually from the entry point. An optional (`T?`) global starts as `nil`.
	- A global is read and written from another module through its module name (`Settings.volume`), under the access rules below.
	- The position of a global in its module does not matter: a function, an `init` or a type's function may use a global that is declared further down or in another file of the module.
	- Owning globals are finalized at normal program termination ([Construction.md](Construction.md), "Finalizers").

## A module that takes a trait

- A module written with a body may name one trait after its name: `module Unlit GPU.Shader { ... }`. The trait says what kind of module it is. The one kind there is, is a shader: a trait under `Ez.GPU.Shader` ([Shaders.md](Shaders.md)). Any other trait is an error.
- A module takes no attribute.

## Module aliases

- `module Name = Some.Path` gives a module a second name, as in `module Assets = Rain.Resources.Assets`.
- **The alias and the module are one module.** `Name.count` and `Some.Path.count` are one global, and the access rules ("Field and variable access") are those of the module, whichever name is written.
- The right side names a module by any path a module can be named by. The module may be declared further down or in another file, and it may be an alias itself. Aliases that name each other in a circle are an error.
- An alias is declared where a nested module is declared, and is found by lookup like one.

## Generic modules

```ez
module Resources<T Loadable>
{
	var list List<T>
	func add(item T) { list.add(item) }
}

module Meshes = Resources<Mesh>
module Images = Resources<Image>
```

- **Declaration.** `module Name<T, U> { ... }` declares a generic module: a module with type parameters. It is declared where a nested module is declared, in a file or in a module block, not inside a type. A module made of files cannot be generic.
- **Naming it.** A generic module becomes a module when it is given one type for each parameter: `Resources<Mesh>`.
	- It is named this way wherever a module is named: in front of a `.` in an expression or a type (`Resources<Mesh>.add(mesh)`, `var entry Resources<Mesh>.Entry`), after `using`, and on the right of a module alias, which is the usual form.
	- `Resources` without arguments is an error outside its own body.
- **One module for each list of arguments.** Each distinct list makes one module, with its own globals, functions and types. `Meshes.list` and `Images.list` above are two lists.
	- The same arguments always name the same module, wherever and however often they are written. Two aliases with the same arguments are two names of one module and share its globals.
	- An alias of a type counts as the type it names: `Resources<Int>` and `Resources<Int32>` are one module.
- **Arguments** are complete types, written without marks (`?`, `!`, pointer marks): a type name, by its path where needed, with its own arguments when it is generic (`Resources<List<Mesh>>`).
	- A value is not an argument, and a parameter is not a value (`TODO.md`).
	- The type parameter of an enclosing generic type or function is not a complete type, so it cannot be an argument.
- **Inside the body** a parameter stands for its argument, with everything that type has.
	- The module's own name without arguments is the module being made: `Resources.list` inside `Resources<Mesh>` is `Meshes.list`.
	- With arguments it names the module those arguments make, which may be another one (`Resources<Other>`).
- **Contents.** The body holds what a module holds, except the entry point: globals, constants, functions, types with their `impl` blocks, traits, nested modules, other generic modules, and `entity` and `aspect` types.
	- A type declared inside belongs to the module it is made in: `Resources<Mesh>.Entry` and `Resources<Image>.Entry` are two types.
	- An `entity` or `aspect` declared inside has its own storage in each module, and an `all` loop over such an aspect visits that module's alone ([ECS.md](ECS.md), "ECS iteration"). An aspect declared outside is one aspect in all of them.
	- Globals follow the rules of globals ("Module-level declarations") in each module.
- **Constraints.** A parameter may be followed by what its argument must be, written as on a generic type ([Types.md](Types.md), "Type aliases and generic parameters"): `module Resources<T Loadable>`. The argument is checked against it where the module is named with its arguments, so a wrong argument is reported there and not inside the body.
- **Checking.** The body is checked once for each list of arguments it is named with, as if it were written out with those types in place of the parameters.
	- An error inside the body is reported with the arguments it was found with (`This is inside Resources<Mesh> ...`).
	- A use of the argument that its type does not allow is an error for that list of arguments only. A constraint is what makes it an error of the caller.
	- A generic module that nothing names with arguments is not checked, beyond its braces being balanced.
	- The cost of a generic module is one module for each distinct list of arguments, in checking and in the code that is built. Naming it again with the same arguments costs nothing.
- **Naming itself.** A generic module may name itself with other arguments. One that does so with a larger argument each time (`Deep<Wrap<T>>` inside `Deep<T>`) would never end, and is an error.
- **Loading.** A generic module is part of the module it is declared in and is loaded with it ("Loading modules"). A module made from it is part of the program when something names it.

## Field and variable access

A field is read-only outside the module family that declares it. The same rule applies to a module-level `var`. Three attributes refine it.

| Field is marked | Declaring module | Child modules | Sibling modules | Everyone else |
|---|---|---|---|---|
| (nothing) | write | write | write | read |
| `@private` | write | write | none | none |
| `@hidden` | write | none | none | none |
| `@public` | write | write | write | write |

- "Write" includes reading. "None" means the name cannot be used at all: the error says the field exists but is not visible.
- **Child modules** are the modules nested in the declaring module, at any depth: a child sees what its parents see.
- **Sibling modules** share the declaring module's parent, and a module nested in a sibling counts as one. A module *above* the declaring module is "everyone else": it reads the field and changes it through the type's functions.
- **Packages.** Modules from different packages are never siblings. A program's module and the library module `Ez` are both at the top level, but in different packages, so a program reads the unmarked fields of a library type (`list.count`) and writes only the `@public` ones. Inside one package the sibling rule applies at every level, the top level included.
- **`struct`, `union` and `aspect` fields are `@public` by default.** A `struct` or `union` is plain data, and an `aspect` is a component that the whole program shares. A field of one can still be marked `@private` or `@hidden`.
- A declaration takes at most one of the three attributes. They are written after the type: `var me.balance Int @private`, `var total Int @public = 0`. They do not apply to a local or a `def`.
- A type's own functions are in its declaring module. An `impl` written in another module has the access of that module, not of the type: it may read an unmarked field and may not assign it. What it adds is found only where that module is in view: inside it, after `using` it, or through a path that names it ([Types.md](Types.md), "Type extensions").
- A generic type is checked where it is written, not where it is specialized.
- A type exposes a hidden field by choice, through a function. That function has its own visibility.

### What counts as a write

- An assignment or a compound assignment to the field.
- `take` or `free` of the field.
- An assignment to a member of an inline field: `a.position.x = 1` writes `a.position`. This follows inline storage (`struct`, `union`, `piece`, `tuple`) to any depth and through an index operator of an inline collection.
- A mutating call on an inline field: `world.enemies.add(e)` changes `world.enemies`. So `@public` means the same thing for an `Int` field and a `List` field.
- Passing the field to a function that changes its parameter: a `ref` parameter, or a `piece` or `tuple` parameter, that the function assigns into or calls a mutating function on. A function without a body (a C function) is taken to write every borrowed parameter that is not `const`.
- Taking the address of the field into a pointer that is not `const`: `var p Int* = a.count`, or passing the field where a `T*` parameter is expected. A `const T*` reads.
- A `ref` local bound to a field that cannot be written is itself read-only: `ref c = a.position` followed by `c.x = 1` is the same error. So is a loop variable that an inline collection yields by reference.
- A write through what a function returned by reference: when a function returns a borrow of an inline value that is, or is a part of, a field or module-level `var`, a write through that result writes that field. `drawing.pathOf().steps = 3` writes `Drawing.path` when `pathOf` returns `me.path`, and so does a write through `ref path = drawing.pathOf()`. Which fields a function's result may be a part of is followed through the functions it returns from. A function without a body is not followed, and neither is an index operator: an index operator of an inline collection writes the collection, as above.

A field that holds a heap type is different: `a.child.value = 1` reads `a.child` and writes `value`, which is governed by the module that declares `value`. The same holds for an element reached through a pointer (`a.items[0] = 1` reads `items`); declare the pointer `const` to protect what it points at ([TypeMarks.md](TypeMarks.md)).

### Compiler-made code

The rules apply to what a user writes. Code the compiler makes is not checked: the generated copy and cleanup functions, a lowered operation, an inlined iterator body. Such code never hands a hidden value to user code.

## Program entry point

A module can declare one program entry point with `init main() { ... }`. It takes no parameters and returns no value. What the program was started with is read anywhere with `OS.arguments()`: the C `main` the compiler writes stores its two parameters before anything else runs. `main` is the only name an entry point can have, and an `init` at module level without it is an error. Without an explicit target, Ez selects the entry point only when exactly one top-level module in the working folder declares one. To find it, the top-level modules of the working folder are parsed, so a syntax error in one of them is reported even when the program does not use that module; naming the entry module (`ez build Main`) avoids this. `func main()` is an ordinary function.

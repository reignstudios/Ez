# Modules and naming

Part of the [Ez language specification](../Overview.md).

## Naming and modules

- **UpperCase** identifiers denote types and modules.
- **lowerCase** identifiers denote variables, fields, parameters, functions, enum values, and value constants.
- Each `.z` source file defines a module matching its file name; sibling files in a directory share a package/namespace hierarchy.
- **A module name is an UpperCase word**: an upper-case letter followed by letters, digits and `_`. This holds for a module named by a file, by a folder, and by `module Name { ... }`. A `.z` file whose name breaks the rule is an error.
- **A file or folder name maps to a module path.** A `.` and a folder separator both split the name into segments, and each segment names one module: `Ez/Math.z` and `Ez.Math.z` are both module `Ez.Math`.
- **The text after the first `-` in a segment is not part of the module name.** `Ez-List.z` and `Ez-Text.z` are both part of module `Ez`, next to `Ez.z`. This is how a large module is split over several files, and how generated code is added to a module. The text after the `-` is free-form. All files of a module share one scope.
- Each `.ini` config file which corresponds to an adjacent `.z` file provides additional configuration for the source (and its namespace).
- Folders named `bin` or `cache` (lowercase) hold build output and are never searched for modules.
- The executable is built into a `bin` folder in the working directory, or the `[Ez]` `BuildPath`. The build cache is the `cache` folder inside the build folder, or the `[Ez]` `CachePath`.
- Relative paths in `[Ez]` `PackagePaths` are resolved from the directory containing the `.ini` file.
- A top-level module in a loaded package can be referenced by its qualified name (such as `SDL.Window`) without a `using` statement. `using` makes the target module's own names available unqualified; it does not re-export the target's imports or enclosing scopes.

## Source text

- A comment starts with `#` and runs to the end of the line.
- Statements are separated by line breaks or simply by whitespace; there is no statement terminator. Blocks are delimited by `{` and `}`.
- `nil`, `true` and `false` are the built-in literals for "no value" and the two `Bool` values.

## `using`

- `using Module` makes the names of `Module` available unqualified in the current module, as in `using Ez.Math`. It does not re-export them.
- `using @extern("header.h")` includes a C header for the module's `@extern` declarations ([CInterop.md](CInterop.md)).

## Module-level declarations

A module can contain type declarations, `impl` blocks, functions (`func`), iterators (`iter`), globals (`var name Type = value`), constants (`def name = value`), nested modules (`module Name { ... }`), and one entry point.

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

A field that holds a heap type is different: `a.child.value = 1` reads `a.child` and writes `value`, which is governed by the module that declares `value`. The same holds for an element reached through a pointer (`a.items[0] = 1` reads `items`); declare the pointer `const` to protect what it points at ([TypeMarks.md](TypeMarks.md)).

### Compiler-made code

The rules apply to what a user writes. Code the compiler makes is not checked: the generated copy and cleanup functions, a lowered operation, an inlined iterator body. Such code never hands a hidden value to user code.

Not covered yet: a function can return a borrow of an inline field, and the caller can then write through that borrow.

## Program entry point

A module can declare one program entry point with `init() { ... }`. It takes no parameters and returns no value. Without an explicit target, Ez selects the entry point only when exactly one top-level module in the project declares one. `func main()` is an ordinary function.

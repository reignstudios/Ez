# Modules and naming

Part of the [Ez language specification](../Overview.md).

## Naming and modules

- **UpperCase** identifiers denote types and modules.
- **lowerCase** identifiers denote variables, fields, parameters, functions, enum values, and value constants.
- Each `.z` source file defines a module matching its file name; sibling files in a directory share a package/namespace hierarchy.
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

## Field and variable access (planned)

- Fields are externally read-only by default: code in modules above the defining module can read fields but cannot assign them. Fields remain mutable within the defining module.
- Write access from sibling and child modules is still to be decided. The planned `@hidden`, `@private`, and `@public` attributes will refine access control.
- The compiler does not yet enforce these rules. Library APIs can rely on the intended model when designing types whose constructors establish invariants.

## Program entry point

A module can declare one program entry point with `init() { ... }`. It takes no parameters and returns no value. Without an explicit target, Ez selects the entry point only when exactly one top-level module in the project declares one. `func main()` is an ordinary function.

# Modules and naming

Part of the [Ez language specification](../SPEC.md).

## Naming and modules

- **UpperCase** identifiers denote types and modules.
- **lowerCase** identifiers denote variables, fields, parameters, functions, enum values, and value constants.
- Each `.ez` source file defines a module matching its file name; sibling files in a directory share a package/namespace hierarchy.
- Each `.ini` config file which corresponds to an adjacent `.ez` file provides additional configuration for the source (and its namespace).
- Relative paths in `[Ez]` `PackagePaths` are resolved from the directory containing the `.ini` file.
- A top-level module in a loaded package can be referenced by its qualified name (such as `SDL.Window`) without a `use` statement. `use` makes the target module's own names available unqualified; it does not re-export the target's imports or enclosing scopes.

## Field and variable access (planned)

- Fields are externally read-only by default: code in modules above the defining module can read fields but cannot assign them. Fields remain mutable within the defining module.
- Write access from sibling and child modules is still to be decided. The planned `@hidden`, `@private`, and `@public` attributes will refine access control.
- The compiler does not yet enforce these rules. Library APIs can rely on the intended model when designing types whose constructors establish invariants.

## Program entry point

A module can declare one program entry point with `init() { ... }`. It takes no parameters and returns no value. Without an explicit target, Ez selects the entry point only when exactly one top-level module in the project declares one. `func main()` is an ordinary function.

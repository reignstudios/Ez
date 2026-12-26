# PLAN_G (built 2026-12-26)

Step G of `PLAN_ALL.md`: generic modules. **Built with approach A**, after the answers at the end. The rules are in `Ez.Design/Specification/Modules.md` ("Module aliases", "Generic modules"), the page is `Documentation/Modules/GenericModules.md`, and what is left is in `TODO.md` ("Left from step G"). The text below is the plan as it was agreed, kept for its reasons.

**How it is built.** The parser keeps the body of `module Name<T> { }` as source and notes every `Name<Args>` it reads, with the scope it was read in. After parsing and before anything is attached or resolved, `ModuleBinding.bindWritten` makes one ordinary module for each distinct list of arguments (`Ez.Compiler/Generics/ModuleBinding.cs`): the body is parsed again as that module, and a lookup of `T` in it answers with the argument. The written name then stands for that module and is not looked up again, so no later pass knows about generic modules. Nothing is resolved per use: the cost is one module per distinct list of arguments.

## What is asked for

```ez
module Resources<T>
{
	var list List<RefCount<T>>

	func bind(name Text) T { ... }
	func free(item T) { ... }
}

module Meshes = Resources<Mesh>
module Images = Resources<Image>
```

`Meshes.list` and `Images.list` are two lists. Each binding has its own globals and its own functions. Rain's resource tables are this shape.

**Decided:**

- **G.1** Two aliases with the same arguments are one module with two names and share their globals, as type aliases do.
- **G.2** Use without an alias is allowed: `Resources<Mesh>.bind(name)`.
- **G.3** Blocks only. A file-level module cannot be generic.
- **G.4** Constraints are the static form of `trait`: `module Resources<T Loadable>`.

## What the compiler does today (checked 2026-12-25)

| Tried | Result |
|---|---|
| `module Store { var count Int  func add(n Int)  struct Item { } }` inside a file | Works: globals, functions and types of a module block are reached as `Store.count`, `Store.add(2)`, `Store.Item()`. |
| `module Store<T> { ... }` | Parse error: "Expected module definition". |
| `module S = Store` | Parses, then fails in resolve: "KeyDefine has no Scope". So a plain module alias does not exist either. |
| `struct Box<T> { var count Int }` (a type-level global in a generic type) | Compiles to C that does not build: `GDBox_count` undeclared. One name for all specializations, never declared. Known from `PLAN_ALL.md`. |
| `struct Box<T Named>` | Constraints on a type parameter parse and resolve (step 2). |

So a module block is already a full module, and what is missing is the parameter list, the alias, and one copy of the contents per binding.

## Two ways to build it

**A. One real module per binding (proposed).** A generic module block is kept as source. Each distinct argument list makes one ordinary module from it, as if the block had been written out with `T` replaced: `Resources<Mesh>` becomes a hidden module whose `T` is an alias of `Mesh`. The parser can already parse a body later from a copy of itself (it does so for `impl` blocks), so this is a second use of an existing mechanism.

- Everything a module block can hold works with no further change, because after this point it is an ordinary module: globals with their initializers and their cleanup at exit, functions, types, `impl` blocks, and also `entity` and `aspect` types with their storage tables.
- It avoids the known bug family (type-level globals and nested types of generic types), since nothing in the module is generic any more.
- The cost: the contents are checked once per binding, not once in general. An error in the block is reported for a binding (`in Resources<Mesh>`), and a block that no one binds is only parsed, not checked. Constraints (`T Loadable`) are checked where the binding is written, so the common mistake, a wrong argument, is still reported at the binding and not deep inside.
- Each binding is compiled, so ten bindings are ten copies of the code. That is what a generic type costs today as well.

**B. Checked once, specialized at lowering.** The way generic types work: the body is resolved once with `T` unknown, and `UsedGenerics` gives each use its arguments when C is written. Errors are reported once and in general terms. But every kind of declaration inside the module would have to learn to be specialized: globals (storage, initializers, cleanup), nested types, `impl` blocks, entity and aspect storage. The two bugs in the table above are exactly this work, not yet done for types.

**Why A.** A module can hold anything, and B must teach every kind of thing to be generic, one by one, with the ECS storage last and hardest. A makes the question go away. What B gives that A does not, checking the block once in general, can be added to A later as an extra check of the block with `T` as an unknown constrained type, without changing how it is built.

## Rules proposed for A

1. **Declaration.** `module Name<T, U Trait> { ... }` at module level or inside a module block. Parameters are types; a parameter may have a trait constraint. Not inside a type.
2. **Binding.** `Name<Args>` wherever a module name can be written: `Resources<Mesh>.bind(n)`, `using Resources<Mesh>`, and in the alias. Arguments are complete types. The same arguments always name the same module (G.1).
3. **Alias.** `module Meshes = Resources<Mesh>`. The plain form `module M = Some.Long.Path` comes with it. An alias is only a name: `Meshes.list` and `Resources<Mesh>.list` are one global.
4. **Inside the block** `T` is the argument type, with everything it has. `Name` without arguments inside its own block means the current binding, as `Me` does in a type.
5. **Types declared inside** belong to the binding: `Resources<Mesh>.Entry` and `Resources<Image>.Entry` are two types. An `entity` or `aspect` declared inside has its own storage per binding, and an `all` loop inside the block visits only that binding's.
6. **Globals** are initialized once per binding and cleaned up at exit, in the order of the bindings' first use in the source. A binding that is never written does not exist.
7. **No entry point.** A generic module cannot hold `init main()`.
8. **A generic module is not a module** until bound: `Resources.list` without arguments is an error outside the block.
9. **Loading.** A generic module lives in a file module and is loaded with it, so the rules for which modules a build loads do not change. The hidden modules are made after all files are parsed and before names are resolved; a binding whose argument is itself a binding (`Resources<Pool<Mesh>.Slot>`) is made in a second round, until none are left.

## Order of work

1. The plain alias `module M = Path`, since it fails today and the bound alias needs it.
2. `module Name<T> { }` and `module A = Name<Args>`: one hidden module per distinct argument list, constraints checked at the alias.
3. Use without an alias: `Name<Args>.member` in expressions, types and `using`.
4. Tests for each kind of content (global with initializer and cleanup, function, type, `impl`, entity and aspect with an `all` loop), two bindings side by side, two aliases of one binding, and the errors (unbound use, wrong argument count, constraint not met, a generic file module).
5. Specification (`Modules.md`, `Aliases` rules), one documentation page, and a small Rain trial: one resource table written as a generic module.

Steps 1 and 2 are the feature for Rain's purposes. Step 3 is the part I am least sure of in size, because a binding can then appear anywhere a name can.

## Answers (2026-12-26)

- **Q1.** Approach A. Errors inside the body are reported for the arguments they were found with; that is acceptable until the general check exists.
- **Q2.** `entity` and `aspect` inside a generic module are allowed, each module with its own storage. Tested.
- **Q3.** No value parameters for now.
- **Q4.** No module `init()` for setup. Not on the list unless a pattern asks for it.
- **Q5.** `using Resources<Mesh>` follows the ordinary rule for `using`.

## Questions

- **Q1. Approach A or B?** I propose A. The price is that errors inside the block are reported per binding until the general check is added.
- **Q2. `entity` and `aspect` inside a generic module.** With A they work and each binding gets its own storage. Is that wanted, or should a generic module be limited to globals, functions and plain types for now? I would allow it and test it, since forbidding it is extra work.
- **Q3. Value parameters**, as in `module Grid<T, 8>`. Generic types take them (`Cache<T, 8>`). With A it is a constant inside the block. I would leave it out of the first version unless Rain needs it.
- **Q4. Module setup.** You noted that a bare module-level `init()` might become "module setup". A generic module is the first place it would matter: code that runs once per binding before first use. Global initializers cover the simple cases. I propose no `init()` in modules in this step, and to see whether the Rain trial misses it.
- **Q5. `using` a binding.** `using Resources<Mesh>` brings `list` and `bind` into scope without a prefix. Two such `using` lines would collide on every name, which is the ordinary rule for `using` and gives an error at the use. Fine as it is?

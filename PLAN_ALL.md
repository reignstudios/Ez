# The Ez roadmap

Where the work stands and what comes next. Rules that are built live in `Ez.Design/Specification/`; open items and bugs live in `TODO.md`. This file holds the order of work, and the designs that are agreed but not built yet.

## Where things stand (2026-12-27)

**The planned first-class language features are built.** What follows is building the Ez library and Rain with them, on the backends that work, and fixing what that turns up. Rain is in its broad-strokes phase, and that is where the focus stays.

Built, with the specification file that holds the rules:

| Step | What | Rules |
|---|---|---|
| 1a | Every field is set up at every exit of an `init`; `init main()` | `Construction.md` |
| 1b | Rain `object` to `piece` where it converts as it is | |
| A | No destruction through a base type | `Ownership.md` |
| 2 | `trait`: constraint form, table form, default bodies, fields | `Types.md` |
| 3 | Free and call "any entity" through a trait of `Entity` | `Types.md`, `ECS.md` |
| 4 | `aspect` in `object` and `piece` (prefabs), `up` parameters | `ECS.md` |
| G | Generic modules | `Modules.md` |
| B | Shaders written in Ez, printed as GLSL | `Shaders.md` |
| 5 | Threads: `Task`, `Thread`, `Tasks`, `@shared`, `lock`, `send`, `all ... by` | `Threads.md` |
| | `continue`, `match` with `else`, the `Vec3` and `Mat4` names | `ControlFlow.md` |

Set aside by Philip: regions (2026-12-26), not a planned feature.

## Next up

In this order unless Philip says otherwise.

1. **Clean up the significant holes in `TODO.md`** (Philip, 2026-12-27): the safety holes, and the programs that pass `ez check` and fail in the C compiler. Where a generic case turns into a hunt over edge cases, it gets an error from resolve and a `TODO.md` entry in place of a fix.
2. **The optimisation step**, with a threaded ray tracing benchmark against Rust, C++ and C# as its goal post (`TODO.md`, "For the optimisation step after step 5").
3. **Rain**, the main line of work from here.
4. **Platforms** (`PLAN_P.md`): the first pass on Linux and macOS when the test machines are free. The probe, the suite and `Ez.Examples`, without Rain's Animation, Astroids and Physics, and without Rain at all on macOS until there is a Metal backend. `PLAN_P.md` is to become the instructions for probing a platform, kept beside the probe itself.
5. **Shader languages**: HLSL (`@HLSL(...)`) and Metal, each a second printer beside GLSL. What is left of the shader step is in `TODO.md`, "Left from step B".
6. **The language server**, as a regular side item (below). It needs access to the VS Code project (`D:\Projects\Ez-VSCode`) as well as the compiler.

## Future goals

Not now (Philip, 2026-12-27): the new features need testing on the working backends far more than either of these is needed.

- **The port of the compiler from C# to Ez.** Notes kept for it:

	- **No downcast.** See the last gotcha of step 2. The port needs an answer to "is this node a `FuncDefine`".
	- **No map type.** The library has `List`, `Many`, `Some`, `Array`, `Cache`, `Chain` and `Stack`, and no dictionary. The compiler uses them throughout. A map needs hashing and equality on a type parameter, which is the static form of `trait`.
	- **Exceptions.** The compiler reports errors by throwing. In Ez that is `fault`, which fits, but L2's "continue after an error" should be designed so it ports.
- **An LLVM backend**, and with it JIT support. Probably after the port, to keep linking simple while the port is under way. The C backend stays.

## The language server


**Decided.** The editor work is a side quest that can start sooner than its place in the agenda: it was held back by error handling and the `Text` design, and both are now in place. Error highlighting comes first, since it needs only structured output from `ez check`.

**Checked.** The editor project is a separate folder (`D:\Projects\Ez-VSCode`) with a TextMate grammar only. On the compiler side:

- The first error throws `Compiler.Error` and ends the run. There is no error recovery and no second diagnostic.
- An error is a formatted string with "(line N in 'file')" inside it. Tokens do carry an index, an end and a line, so a real range is available; it is just not reported.
- `Compiler` keeps its state in static fields (about 40 of them), so a process holds one compilation.
- Injection passes add generated nodes to the tree (marked as compiler generated), and `ez check` resolves every module of every package (`-reparse`). A small program checks in about 0.2 seconds.

**Pushback 1: error highlighting does not need any of this agenda.** A machine-readable diagnostic line from `ez check` (file, line, column, end, message) and a VS Code problem matcher or a twenty-line extension command gives red squiggles on save. It is one small compiler change and helps the test suite as well (a `Fail` test could assert *which* error it got; today any failure passes). I would do this now, as "L1", independent of everything else.

**Decided: a C# server, in stages, with a minimal feature set as the goal.** Small tools like this are also candidates for the first programs ported to Ez, ahead of the compiler itself.

**Proposed shape: a thin server over compiler commands.** The compiler answers questions as command-line commands with structured output (`ez check` with diagnostics as data, later "where is the definition of the name at file:line:column"), and the server only translates between the editor protocol and those commands. This keeps the server small, sidesteps the compiler's static state (one process per question; a check takes about 0.2 seconds), and makes the server a realistic early Ez program: it needs text, JSON, standard input and output, and starting a process, but not the compiler's front end and not threads.

**Decided: thin server first; the compiler becomes a library later.** The thin server is the early version. The static state in the compiler still has to go: the compiler must work as a library for the server's later stages and for Rain's planned editor, where Ez is the project-management core that writes and reads configuration files, module partials (`-gen.z` files next to a module) and `impl` blocks. That requirement belongs to the prefab design (step 4) and is noted here so stage L3 is planned with it.

**Pushback 2 (answered above): the dependency on threading.** If the server is built on the C# compiler, it uses .NET threads and does not need step 5. If it is to be written in Ez, it needs the Ez compiler front end, so it comes after the port, not before it. Either way "LSP after threading" does not follow. Which did you mean? My suggestion: a C# server now, in stages, written in the same plain style as the compiler so it ports with it.

**Stages, each useful alone.**

| Stage | Gives | Needs from the compiler |
|---|---|---|
| L1 | Errors in the editor, on save | Structured diagnostic output |
| L2 | Several errors per run | Recovery at declaration level: report, skip the declaration, continue |
| L3 | Jump to definition, hover | A map from source token to resolved define, kept after resolve. No static state per compilation. |
| L4 | Find references, rename | The reverse map; generated nodes mapped back to source tokens |
| L5 | Completion | A parser that survives a half-written line |

**Question 6.1:** is "recheck everything on save" acceptable at first (it is the cheap design, and the timings allow it), or is as-you-type required?

**Gotcha.** "A more final specification" matters less to the server than it seems: L1 to L4 follow whatever the compiler resolves. What does matter is not doing L3 before the static state is gone, since that work is the same as making the compiler re-entrant, which the port wants anyway.

## Rain: `$ID`, script files, and the compiler as a library

From the prefab design (step 4), agreed and not built. The prefab rules that are built are in `ECS.md`.

### 10. `$ID`

**Changed 2026-12-26** (`PLAN_P.md`, section 4): the form is `$"ABC123"`, looked up in `[IDs]`, so that `$Name` can be a `[Defs]` value. Read `$ID"..."` below as `$"..."`.

**Decided: an ID is a stable name for a module or a declaration**, as proposed below.

**The need** (clarified): the editor moves and renames files freely. A resource is a pair of files, a `.z` and an `.ini` that holds its ID. Generated code must keep referring to it wherever it is moved. What the resource holds can be a text value, an object constructor, or anything else.

**The design.** In Ez a module *is* a file or folder, so moving a file renames the module, and that is the whole problem. An ID gives the module a name that does not move:

```ez
# Assets/Weapons/Sword.ini      [Ez] ID = "7f3a..."
# Assets/Weapons/Sword.z
def meshPath = "sword.mesh"
func make() out Item { ... }

# Game-Player-gen.z (generated)
var blade = $ID"7f3a...".make()         # Resolves to the module, wherever it is now.
var path  = $ID"7f3a...".meshPath
```

- `$ID"..."` stands where a name stands and is looked up in the ID table in place of scope lookup. After that it is an ordinary module or declaration, with ordinary members, types and errors.
- A "stored text value" is a `def` in the resource module; a "stored constructor" is an `init` or a function there. Nothing needs to be substituted as an expression, so there is no macro system and none of its questions (what type, what scope, parsed when).
- `@ID("...")` on a declaration gives the same stable name to a single type, function, field or node, for the cases where the unit is smaller than a file. IDs on fields and nodes are also what saving and loading need to survive a rename.
- **IDs belong in generated files.** Human-written code uses names; the editor's files use IDs. A rename or move in the project then breaks nothing the editor wrote.
- **Lookup needs an index.** A build loads modules by the words it reads. An ID is not a word, so the module cache must record which file declares which ID, and the `.ini` files must be read before resolve.
- **Duplicates** (a copied resource) are an error naming both files, and the editor's job to repair.

**Script files: a file as the body of a declaration** (Philip's pattern; agreed as a direction, to be designed at the Rain steps). The aim is a script that sits beside its assets, as a Godot script does, and can be moved with them:

```
SomeProject/
  App/                  core source, an ordinary module tree
  App.ini
  MyObjects/
    SomeThing/
      Thing.glb         model and textures
      Thing.ini         [Ez] ID = "ABC123", and Rain's details about the asset
      Thing.z           the script
```

```ez
# Thing.z: the members of a type, with `me` at the top level of the file.
var me.data Int
init(data Int) { me.data = data }
func me.example() { ... }

# Generated by Rain, somewhere in the App modules:
object Thing { $ID"ABC123" }      # Or `impl Thing { $ID"ABC123" }`. Spelling open (`$INC"..."`?).
```

This is the one case that "an ID names a declaration" does not cover, because the file has no declaration to name: the type's name, category and base are given where it is included. It still does not need expression injection. The suggested shape:

- **A body file is its own kind of source file**, and its `.ini` says so (for example `[Ez] Kind = Body`). It is parsed alone as a list of type members, so the parser, the error messages and a language server know what `me` means without finding the include first. Such a file is never a module, wherever it lies, so no folder-level "ignore the `.z` files here" setting is needed for it.
- **It is included only as the members of a type** (`object`, `entity`, `piece`, `impl` and so on), not at statement or expression level. That keeps it out of macro territory.
- **Names inside resolve in the module of the include site**, as if written there. The file moves freely; what it can see does not change.
- **One include per body file**, at first. A body included into two types would be a mix-in, which is a real feature with its own questions and is not planned here.
- Errors report the line in `Thing.z`. A category mismatch (the file uses an aspect field, the include site is a `struct`) is an ordinary error at the member.

**Options raised by Philip, to weigh at the Rain steps:**

- **A file extension in place of the `.ini` setting.** `.ez` could come back as the mark of a body file: the compiler never loads one as a module and treats it as the definition of something declared elsewhere.
- **Not only types.** The same inclusion should probably work for every category that has a body, `module MyThing { $ID"ABC123" }` included. The file is then "the body of a declaration", and what kind of body it is must be known somewhere.
- **If the configuration states the kind, it should state which kind** (`[Ez] Kind = module`, `Kind = object`, ...), not only "body". Stating it in the file's own configuration has the property that a body cannot be included twice; a pure inclusion could be, which may be a benefit in rare cases.

To settle then: extension or configuration, the spelling of the include, which categories, whether the configuration or the generated line names the kind and the base type, and how user code names the result (by the generated name, with the ID as the stable handle).

**Module inheritance, its purpose here.** For the calls alone (a module with `setup`, `cleanup`, `update`, and a generated main that calls them) the editor can check the convention through the compiler library, and a wrong signature is an ordinary compile error in the generated file. What module inheritance adds is shared, pre-defined *state*: a base module's globals and functions copied into each module that derives from it. It is a simple tool whose output is direct and low level, and it makes editing a module feel like editing a prefab, one level up. It stays deferred in `PLAN_ALL.md`, with this as its motivating use.

### 11. The compiler as a library for the editor

- **The editor should write only files it owns** (`-gen.z` and `.ini`). The Ez backend prints a tree, and a printed tree loses the comments and layout of a human-written file. Reading human files is fine. Rewriting them (a rename across the project) needs a parser that keeps comments and spacing, which is a different and larger tool.
- The compiler must be re-entrant and report errors as data, not by throwing (already noted for the language server in `PLAN_ALL.md`).
- **The Ez backend becomes a product feature,** as the draft says, so it needs its own tests: print, parse again, compare.
- **Serialization without reflection.** Since the editor generates code, it can write each prefab type's save and load functions as plain Ez in the generated file. The language then needs no run-time reflection and no compile-time loop over fields for this.

### 12. Skeletons

**Decided (direction): bones are kept apart from the prefab's nodes.** How bone data is stored is open, and depends on the best way to move it to the GPU; if animation ends up computed on the GPU, a CPU copy kept in step with it would be wasted work. So:

- A prefab's nodes are about two things: where a transform lives, and lifetime.
- Skeleton data is an opaque, modular aspect. Its data may live elsewhere entirely (off the CPU), and it mainly answers commands from the animation system.
- Where the prefab cares about a bone (a hand that holds a sword), the link is a node that follows one bone, in the manner of Godot's `BoneAttachment3D`: the skeleton reports that one transform back to the node.

## Designed or named, not built

Each also has an entry in `TODO.md`.

- **Function values** (function pointers). Philip's off-the-cuff shape: a named function type (`func Delegate(x Int) Int`) and a binding of it (`var f Delegate`). Not small: it needs a type form, what a value may capture (nothing at first, or a function plus a `me`?), how effects (`fail`, `fault`) are part of the type (`TODO.md` says effectful functions cannot be used through function values until effects are declared), and the "may free" assumption of step A. A function value is close to a trait with one function, so **proposed place:** designed inside the step 2 document, implemented after the static form of traits.
- **A named initializer with and without arguments under one name**: `init left = Vec3D(-1, 0, 0)` and `init left(length Num) { ... }`, so that `Vec3D.left` and `Vec3D.left(8)` both read well. Not allowed today as far as is known; to check for holes when built (a name followed by `(` is the call, a bare name is the value; a future function value must not make `Vec3D.left` ambiguous). An API convenience, to place with the Rain work.
- **`@may(fail)` and `@may(fault)`** on trait functions and C functions; **`is`** (`if node is FuncDefine`); **`@needs(Aspect)`**; the **`$Name`** lookup and the reserved **`$if`** preprocessor (`PLAN_P.md`); **channels** between threads; a **trait kept out of the table**; a `@shared` variable of more than plain data.

## Found along the way

- **`ref x = someWeakRef` infers `T!`, not `T`.** **Checked**: after `if !me.item { return 0 }`, `ref x = me.item` followed by `x.n` fails with "Check this `weak` reference against `nil` before dereferencing it", so `x` carries the `!` (and a `genID` on the stack). `ref x Item = me.item` with the type written works. Rain has the same case marked as a bug (`Rain-Mesh.z`, `MeshInstance3D.drawTo`). Intended: the inferred type is the bare `T`, a plain borrow, and binding it requires the weak reference to be checked first; `ref x! = ...` is the later opt-in for a weak local. Fix with step 1b, since Rain works around it.

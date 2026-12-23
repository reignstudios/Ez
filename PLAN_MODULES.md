# Plan: lazy module loading

Status: **implemented** on 2026-12-23 (phases 1 to 5). The rules are now in `Ez.Design/Specification/Modules.md` ("Packages", "Loading modules", "Build output"), and the section 9 items are in `TODO.md`. This file is kept for review and can be removed. The text below is the plan as written; where the implementation differs, it is listed here.

Differences from the plan:

- **No `isLoaded` flag** (phase 2, steps 4 and 5). A module that is not in the set has no `Module` object at all, so the passes need no test. To find the entry module without a name, the top-level modules are parsed into a module that is never added to the package and then dropped. A name that fails to resolve while a module of that name exists unloaded is reported as an internal error (`ModuleLoader.failIfUnloaded`).
- **`-reparse` uses the same loader** with "load every module", not the old `addPackage` walk. Both modes keep modules and files in name order, so the order no longer depends on what was loaded first.
- **`C.Lib` and `C.Math` are in the initial set** beside `Ez`, `Ez.RAM` and `C`, because the compiler injects code that names them.
- **A folder whose name is not a module name is never searched**, under `-reparse` too. This generalizes the `bin` and `cache` rule. A `.z` file with such a name in a searched folder is an error.
- **A folder without a source file below it is not a module**, so a folder of assets does not hide a type of the same name.
- **A program file named like a module inside a library module** (`IO.z` beside `Ez.IO`) is not an error: only a top-level name in two packages is (decision 8 as written). Lookup finds the program's module first, as before.
- **`ez parse` implies `-reparse`** as `check` and `test` do, since it has no entry module to start from.
- **`ez check` and `ez parse` do not write `tree.ini`**: they write nothing.
- **`tree.ini` has no `listed` time for folders.** A folder's own modified time changes when `bin` is created in it, which would make the second build of a new folder write the file again. Nothing read the value.
- **Tests are scripts** in `Ez.Tests/Project` (`Run-Project.bat <Name>`), because `ez test` implies `-reparse` and so cannot show what a lazy build loads.
- **`Skinning.ini` now names the Assimp package itself.** It used to get it through `Rain.ini`, and `Skinning.z` does not load `Rain`.

Measured (one machine, one run): `ez write Reassign` in `Ez.Tests/Pass/Lifetime` (32 programs) takes 0.036s to parse and 0.117s to resolve, against 0.054s and 0.209s with `-reparse`. `tree.ini` makes no measurable difference yet.

## 0. Goal

Build only what the entry point reaches.

1. Start from the entry module, load a module the first time something can name it, and run every pass (parse, resolve, validate, emit) over that set only.
2. Sibling programs in one folder stop parsing and resolving each other. A package is not parsed in full for every program that uses it.
3. A cached module directory (`tree.ini`) gives an at-a-glance view of the module tree with timestamps, so unchanged branches are trusted without reading their files.
4. Name lookup stays as it is: children, siblings, then up, with no `using` needed for adjacent modules.
5. A second `ez run` with no file changed writes nothing: no cache file, no C file, no object.

Not a goal here: caching parsed or resolved modules between runs. Section 9 says what that would need; `tree.ini` is laid out so it can grow into it.

## 1. Today

### 1.1 Loading

- `Compiler.addPackage` (`Ez.Compiler/Compiler.cs`) walks the whole package folder (`collectEzFiles`, skipping `bin` and `cache`), reads every `.z` file with `File.ReadAllText`, and builds the module tree from file names (`loadSourceFiles`).
- A file name maps to a module path: `.` and folder separators split segments, and the text after the first `-` in a segment is dropped. `Ez/Math-Vec3D.z` and `Ez/Math.z` are both module `Ez.Math`; `A.B.z` at the root is module `A.B`.
- `Compiler.parse` parses every module of every package. `Driver/Program.cs` then runs `injectPreResolve`, `resolveStructure`, `injectPostResolve`, `injectAllSetup`, `resolveStatements` (which ends in `validateSpecializations`) over every package.
- `loadConfigFiles` reads the `.ini` beside every `.z` file. `Module.addConfig` calls `Compiler.addPackage` for each `[Ez] PackagePaths` entry, so a program loads the packages of every sibling too.
- Only emission is selective: `selectBuildModules` follows `usedVarDefines` and `usedFuncDefines` outward from the entry module.

### 1.2 Name lookup

`CodeScope.findNameDefine` (`Ez.Compiler/Syntax/Definitions.cs`) searches, in order: child modules of the scope, generic parameters, types, functions, variables, parameters, the scopes named by `using`, the base type, then the enclosing scope with the same steps. At the package root it falls back to the `Ez` module. `Name.resolveStructure` then tries `Compiler.findPackageModule`, which returns the first top-level module with that name across all packages, in load order.

So a module can reach, by an UpperCase word:

1. its own declarations and child modules;
2. the declarations and child modules of each enclosing module (this is "siblings, then up");
3. the names of a module it is `using`;
4. the top-level modules of every loaded package;
5. the declarations and child modules of `Ez`;
6. after a `.`, the children of whatever the left side named.

### 1.3 Cost

`ez check` in `Ez.Tests/Pass/Lifetime` (32 programs in one folder): 0.04s parse, 0.17s resolve, of which 0.12s is `resolveStatements`. The same passes for a folder with one tiny program: 0.03s parse, 0.12s resolve. Resolving unreachable modules costs more than parsing them, so the cut must apply to every pass. `gcc` still dominates a full build (about 0.7s for a two-module program).

### 1.4 Leaks between siblings

- Building `A.z` next to a `B.z` that uses `Some<Num>` puts the `Some<Num>` functions into A's `Ez.c` (checked in a scratch folder). Specializations are recorded on the generic's `TypeDefine` (`usedGenerics`) while every module is resolved, and are emitted into the module that declares the generic.
- `FuncDefine.isUsedByOtherModules` (decides `static`) and the `AllAction` counter are set the same way.
- An error in any `.z` file in the folder fails every build in the folder.
- The C warnings fixed in `aa5220c` had this cause.

### 1.5 Cache

- `bin/cache/C/src/*.c`, `bin/cache/C/obj/*.o`, `bin/cache/C/build.ini`. All programs in a folder share them.
- `BuildPlan` (`Ez.Compiler/Building/BuildPlan.cs`) reads `build.ini` and `save` rewrites it whole on every build. It holds the compile and link commands and the object timestamps.
- `Builder_C` writes a `.c` file only when its bytes changed, and otherwise raises its time when the source is newer.

## 2. Decisions (Philip, 2026-12-22)

1. **Module names are UpperCase words.** The compiler will enforce it. The reachable set is found by scanning UpperCase words (phase 2).
2. **The `-` rule for module files stays exactly as it is.** `Ez-List.z` is part of module `Ez`. It is how a large module is split and how generated code is added. UpperCase enforcement applies to the module name, which is the text before the `-`.
3. **`tree.ini`** lives directly in the `cache` folder, one level above the per-entry folders, and holds timestamps that the compiler raises up the tree itself.
4. **Clean repeat runs.** `tree.ini` and `build.ini` are rewritten only when their content changes.
5. **`impl` carries the visibility of the module it is written in.** An `impl` in the type's own module is seen wherever the type is. An `impl` in another module `X` is seen inside `X` and its child modules (children see what their parents see), in modules that say `using X`, and in an expression that travels through `X` by a named path (`Foo.Bar.thing.extension()` sees the extensions written in `Foo.Bar` and in `Foo`). Seeing `X` by name as a sibling, without going through it, is not enough. No `impl` record is kept in `tree.ini`.
6. **Per-entry cache folders.** There is one `bin` folder, in the folder `ez` is run from. Inside it is `cache`. Inside `cache` are `tree.ini` and one folder per entry module. An entry folder holds `build.ini` and one folder per backend (`C` now, later `GLSL`, `HLSL`, `LLVM`, `WASM` and others), and the backend folder holds its own `src` and `obj`.
7. **`-reparse`** forces "parse everything", as `-rebuild` forces recompiling. `check` and `test` imply `-reparse`. They do not imply `-rebuild`.
8. **A top-level module name found in two packages is an error** for now. Supporting it needs package names, or root modules in place of package folders with project-level aliasing; that design is deferred (noted in `TODO.md`).

## 3. Design

### 3.1 The reachable set

The passes stay global phases. The set of modules is settled before the first resolve pass.

```
set = { Ez, Ez.RAM, C, entry module, enclosing modules of each }
work = set
while work is not empty:
    take module M from work
    read M's .ini files; add their packages (top-level names only)
    parse all files of M
    for each UpperCase word W in M's tokens:
        for each candidate module named W (3.2):
            add it and its enclosing modules to set and work
    for each module N already in set, and each UpperCase word W seen so far in any parsed module:
        if N has a child module named W: add it
```

The last step covers `A.B` and names reached through `using A`: once `A` is in the set, any word that names a child of `A` pulls that child in, whichever module wrote the word. It is done by keeping one global set of seen words and, per module in the set, the list of its child names not yet loaded.

This over-includes (a type that shares a name with an unrelated module loads that module). That costs time, never correctness: a loaded module that nothing uses is resolved and then dropped by `selectBuildModules`.

### 3.2 Candidate modules for a word

For a word `W` in module `M`:

1. a child of `M` named `W`;
2. a child named `W` of any enclosing module of `M` (this includes siblings);
3. a top-level module named `W` in any loaded package;
4. a child of `Ez` named `W`;
5. a child named `W` of any module in the set (3.1, last step).

Embedded modules (`module X { ... }`) are children of the module whose file they are written in. They are already parsed when their parent is, so they only need to be marked as in the set. `parseModuleKeyword` already rejects an embedded module that clashes with a file module.

### 3.3 Finding the files of a module

No package-wide walk. The files of module `P1.P2...Pn` in a package rooted at `R` are, for each split point `k` from 0 to n-1:

- folder `R/P1/.../Pk`, files named `Pk+1.Pk+2...Pn.z` and `Pk+1...Pn-*.z`.

The `-` suffix can also sit on an inner segment (`A-x.B.z` is module `A.B` today, because every segment is cut at its first `-`). Keep that behaviour: match each segment of a file name after cutting it at `-`.

A module's children are found the same way: list the folders on its path and collect the next segment of every file and sub-folder name that continues the path. Folders named `bin` and `cache` are skipped as today.

So loading `A.B` lists at most n folders. A module is always loaded whole (all its files), because the files share one scope: `using`, overloads and `impl` blocks in one file affect the others.

### 3.4 Enclosing modules

Lookup reads the declarations of every enclosing module, so each one is loaded whole. Its other children are not: they join only when a word names them.

### 3.5 `impl` visibility

Today `ImplBlock.attach` adds the members to the target type's own scope, so they are found from anywhere. New rule (decision 5):

- An `impl` in the type's module: unchanged. Members go into the type's scope and are seen wherever the type is.
- An `impl` in another module `X`: the members are found through the type in three cases.
	1. The lookup starts inside `X` or a module nested in `X` at any depth. Children see their parents' content as the parent does.
	2. The starting scope, or a scope enclosing it, has `using X`. As in case 1, `using Foo.Bar` also brings in the extensions written in `Foo`, because `Bar` sees them.
	3. The receiver is written as a named path through `X`: in `Foo.Bar.thing.extension()` the extensions written in `Foo.Bar` and in `Foo` are visible for that call. A direct path works as `using Foo.Bar` would for that one expression.
- Naming `X` elsewhere in the module does not expose them, and a path does not carry over to a later statement: after `ref t = Foo.Bar.thing`, the call `t.extension()` needs case 1 or 2.

For case 3 the call needs to know the modules its receiver path went through. `DotOperator` resolution already walks the path left to right; record the last module it passed (and with it that module's enclosing modules) on the receiver node, and hand it to the member lookup as an extra visible module.

Implementation: keep cross-module members out of the type scope's normal lookup lists. Store them on the type in a side list with their `extensionScope`. `findNameDefine` and `findMeFuncDefine` receive the scope the lookup started from and accept a side-list member only when one of the three cases holds. `using` does not re-export, so only the `using` lines of the starting scope and its enclosing scopes count. Emission (`Builder_C-Definition.cs`, `Builder_C-TypeDefine.cs`) already skips members with an `extensionScope` when writing the type's own module.

Effect on the reachable set: none beyond the word scan. An extension can only be used from inside `X` or its children (which load `X` as an enclosing module), after `using X`, or through a path that names `X`. The last two write the word `X`, so `X` is in the set whenever its extensions can be seen.

### 3.6 `tree.ini`

One file, `cache/tree.ini`, covering every package the folder's programs have loaded. Sketch:

```
[package D:\Projects\Ez\Ez.Library]
stamp=<newest time below>

[folder D:\Projects\Ez\Ez.Library\Ez]
listed=<folder modified time when last listed>
stamp=<newest time of the files and folders below>

[file D:\Projects\Ez\Ez.Library\Ez-List.z]
time=<modified time>
size=<bytes>
module=Ez
embedded=<names of `module X { }` blocks, with nesting>
entry=<yes when the file declares init()>
config=<time and size of the .ini beside it, if any>
```

Rules:

- **Raised stamps.** A folder's own modified time changes only when a file is added, removed or renamed directly in it. Editing a file changes neither its folder's time nor any folder above (checked on NTFS). So the compiler computes `stamp` itself: the newest `time` of the files in the folder and of the `stamp` of its sub-folders. That is the "this branch changed" signal.
- **What still has to be looked at.** Raising needs the file times, and those come from the file system. For every folder on the path of a module in the reachable set: one listing call returns names, times and sizes of its entries. No file is opened unless its `time` or `size` differs from `tree.ini`. Folders off those paths are not touched at all.
- **Equality, not "newer".** A file is unchanged when `time` and `size` both match. A restored older file must count as changed.
- **What the entries save.** `entry` lets the entry module be chosen without parsing the other top-level files. `embedded` lets 3.2 be answered for a file that is not in the set. `stamp` is what a later interface cache keys on (section 9).
- **Rewrite only on change** (decision 4). Build the new content in memory in a fixed order (packages, folders, files, each sorted by path with an ordinal comparison) and compare with the bytes on disk before writing. Write through a temporary file and a move, as `BuildPlan.save` does.
- **Scope.** Entries are added as files are met; a file that was never reached has no entry. `-reparse` fills in everything.
- **Other packages.** The library is used by every program. Its entries are stored in the `tree.ini` of the folder being built, keyed by absolute path. Nothing is written into the library folder. The cost is one copy per working folder.
- **Stale or damaged file.** Any parse problem in `tree.ini`, or a compiler version mismatch (first line holds a format number), means "ignore it and rebuild it".

### 3.7 Cache layout

```
<folder ez is run from>/
  bin/
    A.exe
    cache/
      tree.ini
      A/
        build.ini
        C/
          src/*.c
          obj/*.o
      B/
        build.ini
        C/ ...
```

- One `bin` per working folder, as today. `[Ez] BuildPath` and `CachePath` still move `bin` and `cache`; the entry folders and `tree.ini` follow `cache`.
- The entry folder is named after the entry module. For a nested entry module I use its full path with the dots kept (`Game.Main`), so it stays one folder directly inside `cache`.
- `build.ini` sits beside the backend folders, not inside `C` as today. It will be shared by every backend of that entry, so its keys are grouped per backend: the sections become `[C last]` and `[C modules]`, and another backend adds its own pair. `BuildPlan` takes the backend name.
- A backend folder owns its layout. `Builder_C.setupPaths` keeps creating `src` and `obj`.
- `build.ini` is rewritten only when its content changes: `BuildPlan.save` builds the text, compares with the file, and skips the write when equal.
- Old `bin/cache/C` folders are left alone. They are not read.

### 3.8 Packages and `.ini`

- A module's `.ini` files are read when the module joins the set, before its words are scanned, so the top-level names of its packages are candidates for its own words.
- A package is registered once per absolute path. Registering lists only its root folder.
- Top-level name found in more than one package: an error (decision 8). Today the first loaded package wins silently in `findPackageModule`. The check is made when a package is registered: its root listing gives its top-level module names, and each is compared with the names of the packages already registered. The error names both folders. Under `-reparse` the same check runs for every package. One case to settle while implementing: the working package and the library both have a root, and a program folder may hold a file named like a library module (`IO.z`); that is the same error, reported the same way.
- `[C]` settings (`IncludePaths`, `LibraryNames`, and so on) are gathered in `Builder_C_CC` from the modules being built. Check during phase 2 that they come only from modules in the build plan.

### 3.9 Driver flags

- `-reparse`: load and parse every module of every package, as today, and run the passes over all of them. Also rebuilds every `tree.ini` entry. This is the old code path, kept as the reference behaviour.
- `-rebuild`: unchanged (recompile all C modules of this entry).
- `check` and `test` imply `-reparse`. They do not imply `-rebuild`: the C cache is still used, so the test suite does not recompile unchanged modules.
- Help text and `Ez.Design/Documentation` are updated with both.

Consequence to keep in mind: without `-reparse`, a file nothing reaches is never checked. `ez check` covers the folder because it implies `-reparse`.

## 4. Phase 1: UpperCase module names

1. `Parser.parseModuleKeyword`: the name token must be `Token.Kind.UpperCaseWord`; error otherwise. Restore the commented check.
2. `Compiler.loadSourceFiles`: after cutting a segment at `-`, the remaining name must start with an upper-case letter and be a valid word. Error names the file. The text after `-` is free-form (decision 2).
3. `newNameSourceToken`: remove the "detect lower-case/upper-case" note once 2 is in.
4. Tests: `Fail/ModuleLowerCase` (embedded `module foo { }`), and a fail test with a lower-case file name. Check that no existing file in `Ez.Library`, `Ez.Tests`, `Ez.Examples`, `Ez.Projects` breaks the rule before enforcing; list any that do and ask before renaming.
5. Spec: `Modules.md` states the rule and the `-` rule explicitly.

Check: full suite.

## 5. Phase 2: the reachable set, without `tree.ini`

This phase gives the isolation and most of the speed. It lists folders directly each run.

1. Split `addPackage` into "register package" (root folder listing, no file reads) and "load module" (find files per 3.3, read them, create the `Module` and its `SourceFile`s, read its `.ini`).
2. Lexer support: a cheap way to get the UpperCase words of a module. The parser already tokenizes everything, so collect them during the parse into a per-module set (`Module.upperWords`). No second pass.
3. New `Compiler.loadReachable(entry)` implementing 3.1, replacing the `addPackage` + `parse` pair in `Program.run` unless `-reparse` is given. Order inside the loop: load, read `.ini`, parse, scan.
4. Entry module without a name: load and parse the top-level modules of the working package only, pick the one with `init()`, and keep the "multiple entry modules" error. The others stay parsed but are not put in the set (their words are not scanned). They must also be left out of the resolve passes: give `Module` an `isLoaded` flag that the pass drivers test, since `CodeScope.modules` holds every created module.
5. Pass drivers (`injectPreResolve`, `resolveStructure`, `injectPostResolve`, `injectAllSetup`, `resolveStatements`, `validateSpecializations`, `ImplBlock.attachAll`) skip modules that are not in the set. A name that resolves to a module outside the set is a compiler bug in the scan: make it a hard internal error that names the word and both modules, so a missed candidate rule is found at once.
6. `setupLibraryPackage`: `Ez`, `Ez.RAM` and `C` are in the initial set, so its lookups are unchanged. Check every other `Compiler.*Module` or `findModule` use for a module assumed to be present.
7. `-reparse` runs the old path.
8. Compare: for every test and example, the reachable build and the `-reparse` build must both pass, and the reachable build's emitted functions must be a subset of the other's. Add a temporary driver switch or script for this comparison; remove it when the phase is done.

Tests (`Ez.Tests/Pass/Modules`, each in its own sub-folder where siblings matter):
- a sibling with a syntax error does not break the build, and does break it with `-reparse` (fail test);
- a sibling that uses another specialization of a library generic: the built program's C does not contain it;
- a module reached only as `A.B.C`; one reached only through `using A` then `B`; one reached as a sibling; one reached through an enclosing module's sibling; an embedded module; a module split over `X.z`, `X-a.z` and `X.Y.z`;
- a package named only in the `.ini` of a module that is not reached is not loaded;
- two packages with the same top-level module name are rejected (fail test).

Check: full suite, Rain `Hello`, and the timing of `Pass/Lifetime` before and after.

## 6. Phase 3: per-entry cache folders and clean repeat runs

1. `Compiler.setupMainPackage` and `setupLanguageCachePath`: the backend path becomes `cache/<Entry>/<Backend>`.
2. `BuildPlan`: reads and writes `cache/<Entry>/build.ini` with per-backend sections, and `save` compares before writing.
3. Audit a second run for writes: `.c` files (already compared), `build.ini`, the executable, anything `Builder_C` touches with `SetLastWriteTimeUtc`. Add a test script that runs `ez build` twice and fails when any file under `bin` has a new modified time after the second run.
4. `Ez.Tests` runners and `.gitignore`: nothing should need to change, since the folders stay under `bin`. Confirm.
5. Spec: `Modules.md` cache layout sentence.

This phase must land together with phase 2 or before it. After phase 2, sibling programs produce different `Ez.c` files and would overwrite each other in a shared folder.

## 7. Phase 4: `impl` visibility

**Done** with the text work (`ExtensionAccess` in `Ez.Compiler/Syntax/ImplBlock.cs`, `Pass/Modules/ImplVisibility.z`, `Fail/ImplNotVisible`, `Fail/ImplNamedOnly`, `Fail/ImplPathNotCarried`). The steps are kept for reference.

1. Implement 3.5.
2. Tests: extension seen with `using`; not seen without it from an unrelated module (fail test); not seen from a sibling that only names the module (fail test); seen through a named path (`Foo.Bar.thing.extension()`), including an extension written in `Foo`; not seen on a local that was bound from such a path (fail test); `using Foo.Bar` exposes an extension written in `Foo`; seen from inside the extending module and its children; same-module `impl` seen everywhere. Update `Pass/Modules/ImplExtensions.z` and `ImplSource.z` if they rely on the old rule.
3. Spec: `Types.md` "Type extensions", and the documentation page that mirrors it.

Independent of the other phases. It can go first; it removes the one case where loading fewer modules would change which names resolve.

## 8. Phase 5: `tree.ini`

1. Reader and writer (3.6), with the format number and the compare-before-write rule.
2. `loadReachable` uses it: a folder is listed once per run; a file whose `time` and `size` match is not opened unless its module is in the set. `entry` and `embedded` answer the questions that phase 2 answered by parsing top-level files.
3. Raised stamps are recomputed for every folder listed in the run and for its parents.
4. `-reparse` rebuilds all entries.
5. Tests: edit a file and see only its entries and parent stamps change; add a file to a split module (`X-new.z`) and see it picked up; delete a file; restore an older copy; delete `tree.ini`; corrupt `tree.ini`.

Measure before and after. If phase 2 already lists only a handful of folders, this phase's gain is small until section 9 exists; it is still the place the stamps come from.

## 9. Later: prototypes from lowering, and skipping unchanged modules

- **Prototypes from what is called.** A module's "Used Functions" list comes from `usedFuncDefines`, filled during resolve and widened by the iterator helper import in `selectBuildModules`. Have lowering record the callees and globals each function refers to, per specialization, and declare exactly those. This removes the "iteratorHelpers" import and the `usesType` filter added in `aa5220c`. It is independent of phases 1 to 5.
- **Skipping resolve and emission for unchanged modules.** This is the large saving at scale. It needs, per module, a stamp of its own files, the stamps of the modules it depends on, and the set of specializations requested from it. `tree.ini`'s raised stamps supply the first two. The third is why per-entry caches come first.
- **Where specializations are emitted.** Emitting a specialization into the module that uses it would make a library module's C the same for every program, and so shareable between entries. Not needed for this plan.

## 10. Open questions

None at the moment. Answered on 2026-12-22 and folded into sections 2 and 3: `check` and `test` imply `-reparse` only; a cross-module `impl` needs `using`; backend folders stay; a top-level name in two packages is an error; the cache layout is as in 3.7.

One default I chose without an answer: a nested entry module's cache folder is named with its full dotted path (`cache/Game.Main/`).

## 11. Order

1. Phase 4 (`impl` visibility) and phase 1 (UpperCase) in either order; both are small and independent.
2. Phase 3 (per-entry cache, clean repeat runs).
3. Phase 2 (reachable set).
4. Phase 5 (`tree.ini`).
5. Section 9 items as separate work.

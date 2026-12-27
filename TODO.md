# Ez development agenda

Open items only: a finished item is removed. Every entry was checked against the compiler, the library or the specification on 2026-12-24; "still fails" entries were reproduced with a probe program on that day.

## Planned in the plan files

The agenda and its decisions are in `PLAN_ALL.md` (steps 1a to 6) and `PLAN_PREFAB.md` (step 4). These items wait for their step and are not described twice. Each individual plan starts from its entries here, and the commit that finishes a step removes them (`PLAN_ALL.md`, "`TODO.md` and the plans").

- [ ] **Left from step 1a** (done otherwise). A `memory` type cannot delegate with `me(args)` yet. `tuple`, `memory`, `error` and `union` types get no compiler-written `init()`.
- [ ] **After step 1a** (`PLAN_ALL.md`, "Small language features to place"). A local of a `struct`, `union` or `tuple` type is not checked for "assigned before use": `var c Counter` then `c.n` reads garbage. A `piece` is checked since 2026-12-26 (`var list List<Thing>` then `list.add(...)` is an error). The check must say when a struct filled field by field, or by a C call, counts as assigned; the library's math types are filled that way in places (`Math-Norm3D.z`), so a rule by "has a written `init`" breaks them. A field cannot be given a value where it is declared (an error since 2026-12-26, it wrote bad C before): a default written on the field, used by every `init` that leaves the field out, is a possible feature, most useful on node fields.
- [ ] **After step 2** (`PLAN_ALL.md`, "Decided after step 2"). Effect declarations with `@may(fail)`, `@may(fault)` on trait functions and `@extern` functions; until then a function that may `fail` or `fault` cannot be used through them. Function values: a function cannot be used as a value today (`var f = add` fails). `is` on a trait binding, with narrowing (`if node is FuncDefine { node.resolve() }`), for the compiler port. Future consideration, not planned: a default body in a trait function (an error today).
- [ ] **Left from step 2** (done otherwise). `Stack`, `Chain` and `Cache` have no `contains`; a type is not compared by its fields when it has a base, a fixed array, or a field whose type declares its own `==` (the lowering compares fields in place and cannot call a function there yet), and a `tuple` never is; there is no hashing trait and no ordering (`<` cannot be declared); `indexOf` gives `count` for "not found" because there is no optional number. An `impl` of a generic type is same-module and functions only, and a generic type cannot implement a trait or be given to a binding of one. A binding of a trait of `Entity` does not convert to `Entity`. A `struct` of numbers does not count as `Zeroable`, and `Numeric` does not limit what a body may do with a `T` (arithmetic on an unconstrained `T` still reaches the C compiler). The instance an owning global of trait type holds is not finalized at program exit. A member that a trait does not have reports "Can't find name token" without naming the trait. A call whose arguments fit no function of that name reports the same.
- [ ] **Left from step 3** (built, see `PLAN_ALL.md`). The frees a loop is checked against are the written `free` statements, calls, and the `fini` of a freed entity; an entity freed by the `fini` of a dropped `object` is not followed. A table of an `all` loop is shared only inside its module, and a loop over `Entity` has a row for every entity type that is loaded, which pulls their modules into the build. After `free owner` the rest of the pass must be in an `else`, since `continue` does not parse yet. Outside a loop, a borrow of an entity is not checked after `free` (`ref s = Ship()`, `free s`, `s.hit()` compiles). An `all` loop inside a function that an entity `init` calls still sees whatever is set up so far. A trait of `Object` as the owner waits for step 4.
- [ ] **Left from step 4** (compiler part built, see `PLAN_ALL.md`). The drop of an `object` or `piece` with aspects is checked against loops by type: a local that is moved away before its block ends still counts as dropped there. A node is not converted to a trait binding outside an `all` loop (`ask(player.arm)`). A loop cannot bind an object host as its owner (a trait of `Object`). Aspect requirements (`aspect Motion3D @needs(Place3D)`) come when a Rain type needs them. The `init` of a `piece` with aspects cannot fail. An `init` that can fail cannot build a node field that has no default (`me.moon.mesh = MeshInstance3D(mesh)`): the node cannot be given back half-built. A host cannot be generic, and aspect `init` is not covered for generic aspects. The name of a node's hidden type (`Player_body`) is reachable as `Player.Player_body`; nothing useful can be done with it, but it should not resolve. A parameter `limb in Limb` of a pinned piece reports the unhandled `in` before the clearer "stays where it is" error. The `Aspect[]` special case (`TypeName.isAspectArray`) could become a general `isFlatArray` flag on `TypeDefine` with a `@FlatArray` attribute; no use outside `aspect` yet.
- [ ] **Found by the Rain trials** (`Examples/Planets`, `Examples/Fleet`). Two programs cannot share a folder: building one loads the other's file too, so `Fleet` has its own folder. **A `free` is narrowed by type** (built 2026-12-25, rule in `Bindings.md`, "What a `free` ends"). Left over: a drop inside a generic type (`List<Item>.clear()`) counts as destroying anything, where the receiver's type arguments could be applied at each call as the `all` loop drop check does; a checked field path still loses its check at any `free`; the loop analysis itself (`AllLoopAnalysis.freedTypes`) does not yet narrow an owner by the loop's aspects.
- [ ] **Left from default trait bodies** (built 2026-12-25; rule in `Types.md`, "`trait`"). A default body is checked in each type that takes it and sees the names of that type's module, not of the trait's. Fields in a trait are built too (2026-12-26): a node declared `as` a trait gets its fields, which is the reusable node shape. Open, from Philip: **an `init` in a trait**, so that `Craft.launch` in `Fleet.z` is what it really is. It waits on a design for constructing a node with arguments: today the host assigns a node's fields and a node's own `init` takes none, and the same design would lift the limit on the first assignment of a field with no default. Built with the Fleet additions (2026-12-26): a trait without `up` in an `all` loop binds the visited node itself (`craft MotherShip.Craft`), and `Basis3D.alongY` in the math library. Also open: a default body in a node cannot reach the host; a trait declared inside a type (`MotherShip.Craft`) works, but nothing yet says who may take it; a function cannot construct an aspect or do the first assignment of a node field that has no default, so the host's `init` still assigns each fighter's mesh in `Fleet.z`.
- [ ] **Left from step G** (built 2026-12-25; rules in `Modules.md`, "Generic modules"). A generic module takes types only: no value parameter (`module Grid<T, def size Int>`). Its body is checked once for each list of arguments and not in general, so an error is reported for the arguments it was found with, and a generic module that nothing names is not checked at all; the general check is an extra pass over the body with the parameters as unknown constrained types. A name with arguments that the first pass cannot place (it stands after something that is not a path of UpperCase names) is refused with "cannot be named with its arguments in this place". The made module is called `Resources_Mesh` in the built C and in the cache. `impl T as SomeTrait` inside the body follows the rule for where an `impl` may be written, so it works for few arguments.
- [ ] **Step 5, threading.** These are plain globals and must become thread-local or otherwise isolated: `Ez__free_depth`, `Ez__lost_chain` and `Ez__lost_pool` in `Ez.h`, each heap type's `_lost`, `_lost_depth` and `_dead`, and the `entity`/`aspect` storage and counts.
- [ ] **Found while designing step 5** (2026-12-27, `PLAN_5.md`). A compiler bug: a generic `tuple` with `ref me.value T`, used with an `object` as `T`, passes `ez check` and its C does not compile (the field is written as a pointer to a pointer). `impl as Trait` inside a generic type is refused ("`impl` requires an undecorated, non-generic type"). A constructor does not find its type argument from its arguments (`Lock(count)` for `tuple Lock<T>`, `Thread(Counter(3))`). A rule to add: a borrow read from a `tuple` that has a `fini` ends with that tuple (not assigned to a `ref` declared outside its scope, not returned, not used after the tuple is freed or moved); no tuple anywhere has both a borrow and a `fini` today, and a borrow copied out of such a guard and used after it compiles.
- [ ] **For the optimisation step after step 5** (Philip, 2026-12-27; a threaded ray tracing benchmark with Rust, C++ and C# versions is its goal post). A switch for one shared fixed heap with a lock at each allocation, to measure against the per-thread heaps, beside other switches for A/B comparison. Rename the driver option `-allocC` to `-malloc`, which says at once what it does. `const` in an `all` header (`all place Place3D, orbit const Orbit`) as a written promise that the body does not write the aspect; the compiler finds it by itself until then.
- [ ] **Step P, platforms** (`PLAN_P.md`; items 1 to 3 built 2026-12-25). Left: claimed files, `$Name`, `ez test` for every system with the emit form, and the first other platform. The profiles other than Windows x64 are not measured. `Registers16` does not look at field classes. The examples' `.ini` files still give Windows paths in `[C]`. Fixed-size library numbers (`Int64`, `Float64`) declare their alignment as their size, which is wrong inside a struct on 32-bit x86; the layout asserts will say so there.
- [ ] **Left from step B** (shader backend built 2026-12-26; rules in `Shaders.md`, notes in `PLAN_B.md`). Not built: HLSL (`@HLSL(...)`), and LLVM, which is last. A parameter of a shader kind (`load(s LitShader)`); a shader module as a value outside an argument; a work group other than 64; storage textures; arrays in a uniform (bone matrices); the binding slot of a uniform is its order among those the stage reads, which the program matches by hand. Nothing checks that the body of a `@GLSL` function means what the built-in does. `N2D`, `N3D`, `Quat` and `Basis3D` are not mapped. A direct call of a `C.Math` function in a stage still works through a table in the printer; Philip may make it an error later. Still open from `@C`: an empty `@C` on a function selects the C calling convention while keeping Ez's name mangling; an empty `@C` on a field, local or global lowers to the Ez name as the exact symbol.
- [ ] **`Ez.GPU` and `Rain.GPU` collide** (Philip, 2026-12-26). A program with `using Rain` reads `GPU` as `Rain.GPU`, so a shader there is written `module Ship Ez.GPU.Shader` and not the intended `GPU.Shader` (`Examples/Astroids/Game/Shaders.z`). Needs a rename or a move of one or both, perhaps under a `Graphics` module (`Graphics.GPU`); Philip is thinking about which. Not urgent.
- [ ] **Rain steps.** `$ID` as a stable name for a module or declaration, and script files (a file as a type body, included by ID): `PLAN_PREFAB.md`, section 10.
- [ ] **Step 6, tools.** `Compiler.Error` is thrown at the first error and the compiler keeps its state in static fields; both block use as a library by a language server and by Rain's editor. The `Ez` backend (`Builder_Ez.cs`) needs tests of its own (print, parse again, compare).

## Issues

Pointers and `const`:

- [ ] A `T*` <- `T[]` mix inside a generic type is now caught when the type is specialized, but the message is "Cannot assign `Int` to `Int` in generic specialization": it does not name the pointer kinds.
- [ ] `Lowering.coerce` still ends with a silent `return value` for pointer mismatches; the pointer-kind check lives in the resolve pass only.
- [ ] `const` applies to the whole type, so a `const` at an inner pointer level (C `T *const *`) cannot be written. See `Ez.Projects/libs/SDL3/FIXME.md`.

Values and ownership:

- [ ] `free` on a borrowed parameter of an `object` type is accepted: `func drop(thing Thing) { free thing }` compiles, and the caller's owner destroys the instance again (found in step 2; a borrowed binding of a trait is rejected). The check in `FreeAction` covers locals only.
- [ ] A value of an unrelated type given to a `struct` or `object` reaches the C compiler: `var p Pair = 5` and `var t Thing = Other(3)` both pass `ez check` and fail in C with "incompatible types". `piece` and `tuple` targets are checked at resolution.
- [ ] Reassigned owning fields: elide the drop when the field was taken in an earlier statement. `var s = SplitTrio(me.root, x) ... me.root = merge(...)` and `var p = SplitPair(node.right, value); node.right = p.lower` in `CUB1.z` still test. Needs a per-path "field is nil" fact that calls and writes through other references invalidate.
- [ ] An `object` cannot own a `memory` field with a flexible array: the generated `_copy` is rejected with "Cannot copy a flexible array instance without its tail size" even when nothing copies the object. Either skip generating `_copy` for such types or reject only an actual `copy`. Worked around in Rain by keeping `Block<T>` values as locals.
- [ ] An implied `take` of a field passed to a call clears the field even when the result is assigned straight back: `lower.right = merge(lower.right, upper)` emits `ez_t0 = _lower->_right; _lower->_right = 0; _lower->_right = merge(ez_t0, _upper);` (`Ez.Examples/CUB/CUB1.z`). The up-front clear is a pointless memory write and should go when the assignment target is the taken field. Design notes for the fix (deferred, not a blocker):
	- A callee that may `fail`/`fault` does not need the clear as a precondition: assign `nil` to the field on the failure branch only, before cleanup runs. The success path writes the result directly.
	- A callee reaching the owner another way (another argument, a global, a weak reference) is what `free { ... }` is for: it gives heap stability within the scope, so a `free` of the previous binding does not kill the instance until after the scope. The analysis should rely on that rather than keep the clear for this case; check what holds outside a `free` scope before eliding there.
	- The lowering is in `Lowering.lowerValue` (`TakeAction` case, `isNullingField`); the assignment side is `lowerAssignment`/`tryLowerReplace`.
- [ ] A `ref` of a heap type can be re-aimed at a local of an inner scope, and is then read after that local is destroyed. The check exists for inline types only.
- [ ] `const`: a `const` struct that holds a plain pointer hands that pointer out when copied; a function called on a `const` value can return a borrow that is not `const`; variadic arguments are not checked. See `TypeMarks.md`.
- [ ] The element-borrow check (`ref t = list[i]` then `list.add(x)`) does not see growth inside a function that is passed the collection, nor a `ref` from `first()`, `last()`, a loop variable or a field. Branches are walked in order, not merged. A `TextView` is not checked at all.
- [ ] A function that stores a raw pointer to the characters of a lent text into something that outlives the call is not caught.
- [ ] The element-borrow check (`ref t = list[i]` then `list.add(x)`) does not see a `ref` from `first()`, `last()`, a loop variable or a field, nor growth of a collection that a function reaches through a global or a stored reference. Branches are walked in order, not merged. A `TextView` is not checked at all.
- [ ] `r[] = value` on a `ref` to a `piece`, in a generic body where the type is a parameter, does not drop the old value.
- [ ] A fallible `init` of a `tuple` shares the `piece` path but has no test of its own.
- [ ] The moved-`ref` check is per function and not flow-sensitive: a `ref` re-aimed at something valid after the move is still rejected.
- [ ] A generic field (`var me.item Item`) is not finalized at program exit through a global.
- [ ] `copy` of a type that owns raw memory (a pointer field released by a `fini`, such as every library collection) is rejected (`Fail/CopyRawOwner`, `Fail/CopyRawOwnerField`). A `piece` or `tuple` can now declare `copy() { ... }` (`Ownership.md`); the library collections do not have one yet. A generic `copy item` of such a type argument is not checked yet.

Globals and generated C:

- [ ] A global whose initializer is a constructor call (`var shared Pair = Pair(1, 2)`) is rejected with "Cannot lower global initializer (initializer is not constant)".
- [ ] A type-level global in a generic type fails in C (`'<Type>_hits' undeclared`).
- [ ] A generic type nested in a generic type (`piece Stack<Item> { object Link<Item> { ... } }`) is emitted once per specialization of the outer type, so two outer specializations redefine the same C functions. `StackLink` and `ChainLink` are declared at module level until this is fixed.
- [ ] The by-value wrapper `T(args)` is still emitted for inline types, although calls no longer use it.
- [ ] Text literals are collected per C file, so the same literal used in two modules is stored twice. Merge them at link time or in one shared file.

Diagnostics and resolution:

- [ ] An unqualified call to an inherited member function inside a derived `entity` (`func me.total() Int { return legCount() + 1 }`, with `legCount` declared in the base) passes `ez check` and fails in lowering: "Cannot lower function (receiver mismatch)". `me.legCount()` works.
- [ ] A member function named `count` in an `entity` collides with the compiler's own `count` of the type: a call fails with "Func is unexpected name define - VarDefine". The injected storage names (`count`, `capacity`, `list`) should not be reachable as user names.
- [ ] Confusing diagnostic: calling a function with the wrong number (or types) of arguments reports `Failed to resolve Name: Can't find name token` on the function name, as if it did not exist (seen with `C.Math.powf(n)`, which takes two arguments). When a name exists but no overload matches, report the mismatch and list the candidates. Done for one case only: a temporary passed to a borrowing parameter of an inline type, or used as a receiver (`Fail/TemporaryPieceArgument`, `Fail/TemporaryReceiver`).
- [ ] `IO.printf("%s\n", Text(2.5))` is rejected with "Can't find name token - `printf`", while `IO.printf("%s\n", a + b)` compiles: an explicit constructor call in a variadic position is not matched.
- [ ] `Text(65)` with a literal selects `init(value Char)` and gives `"A"`, while `Text(n)` with an `Int` variable and `var t Text = 65` give `"65"`. Constructors are ranked by how closely numeric arguments fit, but a literal seems to take the first one declared. (Ordinary functions can no longer be overloaded by numeric type alone, so this concerns constructors only.)
- [ ] `using Shapes` does not resolve a child module declared in the same file with `module Shapes { }`; the full path is needed.
- [ ] Improve Ez diagnostics for casts currently rejected by the C compiler.
- [ ] Revisit generic call binding.

Smaller gaps:

- [ ] A new text is not a receiver (`(a + b).count`, `Text("42").toInt()`, `line.slice(0, 2).isEmpty()`); it asks for a `var` first.
- [ ] The compiler-held temporary is hard-wired to `Text` (`BinaryOperator.isFreshText`). Generalize with a type attribute (the plan's `@autovar`) when a second type needs it.
- [ ] `x[]` on a call result (`list.at(i)[] = v`) is a syntax error; bind the result to a `ref` first.
- [ ] The `me` rule for an `@unsafe` `init` (section 10 of the removed assignments plan) is not built. Nothing uses it.
- [ ] `@autoCopy` trusts that the type's `copy` is constant-time. Nothing checks it.
- [ ] `Text.toNum()` can be off by one unit in the last place for long decimals. `toUpper`/`toLower` are ASCII only.
- [ ] The append shortcut of `Text` grows by doubling and has not been benchmarked.
- [ ] The unary negative operator overload still declares and returns its type explicitly (`func me - () V3D<T> { return V3D<T>(-me.x, -me.y, -me.z) }` in `Ez.Library/Ez/Math-Vec3D.z`, and the other vector and normal types), while the binary operators use the injected return form. Align it once `me`-as-reference in `struct` has settled.

## Modules and builds

**Checked** on `Ez.Examples/ECS`: a build with nothing changed takes 0.26 seconds and compiles and links nothing; after a source change only the changed C is recompiled. What still runs on every build is parse, resolve and emission of every module the program reaches.

- [ ] Skip resolve and emission for unchanged modules. Needs, per module, a stamp of its own files, the stamps of the modules it depends on (both from `tree.ini`), and the set of specializations requested from it (which is why the cache is per entry module).
- [ ] Emit a specialization into the module that uses it. Today it is emitted in the generic's module, so `Ez` depends on every loaded package that specializes one of its types, a program that uses part of a package links the whole package, and a library module's C differs per program and cannot be shared between entry modules. A build loads only the modules the entry module reaches (since 2026-12-23), which hides most of this; `-reparse`, and so `ez test` and `ez check`, still resolves every module of every package.
- [ ] Prototypes from what is called: a module's "Used Functions" list comes from `usedFuncDefines`, filled during resolve and widened by the iterator helper import in `selectBuildModules` (see `Compiler.cs`, "iteratorHelpers": a module that calls an iterator of another module declares every function the iterator's module uses on a type this module also uses). Have lowering record the callees and globals each function refers to, per specialization, and declare exactly those.
- [ ] The word rule loads more than is used: any word that names a child of a loaded module loads that child (`C.Math` loads `Ez.Math` too). A word after a `.` could be limited to the children of what the left side can name.
- [ ] `ez test` loads every module (`-reparse`), so the test suite runs the lazy path only in `Ez.Tests/Project`. Under `-reparse` an `all` loop still pulls every module in the package that declares an entity into the build.
- [ ] The cache is kept out of the module search by its name alone: `cache` and `bin` are not module names, so they are never searched. A cache moved with `-cache` or `[Ez] CachePath` to a folder with an UpperCase name inside a package would be searched, and the `Ez` backend writes `.z` files there. A dedicated name (such as `ezcache`) or a marker file would make this exact.
- [ ] A top-level module name found in two packages is an error for now. Supporting it needs package names, or root modules in place of package folders with project-level aliasing.

## Optimizations

Minor improvements that are not bugs: generated code size, compile times, `-O0` build performance.

- [ ] Skip the `_free`/`_kill` destructors of a `piece` or `tuple` that has nothing to destroy (no `fini`, and no owning field, in the type or its bases). They are emitted empty today and still called at scope exit and on reassignment. Needs a per-type "needs destruction" fact that follows inline fields transitively and is decided per specialization for generic types; `freeFuncDefine == null` is already the "nothing to drop" test in `Lowering` (`lowerCleanup`, `tryLowerReplace`, `lowerBaseDestroy`), but `FreeAction`, `TakeAction` and `injectFreeMemberCalls` also assume the destructors exist.

- [ ] `free { }` scopes are drained entirely at run time (`Ez__lost_register`/`Ez__lost_drain` in `Ez.h`). A static analysis could elide a scope that provably loses nothing, or call `_kill` directly where a drop provably cannot occur inside a scope. The removed `FreeScopeAnalysis` (git history) computed the types a scope can lose.
- [ ] `in`/`out` of large `tuple`/`piece` values as an owning-reference move, behind an internal option (possibly a per-type attribute) for A/B benchmarks.
- [ ] Phase 6 tuning, each measured on Rain first: small non-mutating struct receivers by value; large non-mutated struct parameters by `const` pointer; `restrict` on destinations; tagged pointers for nullable `[Sentinel]` results; folding single-use temporaries in the C printer; per-specialization effects for generic functions.

## Deferred

- [ ] **`rgba` for colors.** Swizzles are built on `var me.x|y|z|w T` (2026-12-26), so a `Vec4` used as a color has no `.rgb`. Philip's first thought is a distinct `Color` type that declares `r|g|b|a`, rather than second names for the same fields. Not a blocker; to be designed when more options are on the table.
- [ ] Support forwarding dependent type arguments (`T` and `LayoutPair<T>`) to another generic function. Start with an ordinary Ez example, bind through the existing specialization path, and decide how overload resolution and diagnostics should work when a call depends on the concrete type. Generated allocations already pass concrete size and alignment to `Ez.RAM`, so this does not block allocator work.
- [ ] Move the fixed allocator's bump and page-chain logic into Ez, keeping platform page mapping and unmapping behind the runtime boundary.
- [ ] `memory` base `init`: settle how zeroing is chosen before implementing anything. Options: two base `init` overloads, one over `malloc` and one over `calloc` (needs no compile-time branching, which the compiler does not have yet for `def` parameters); a `def zero Bool` parameter (`me(size, zero)`); or always `calloc` unless the type is marked `@unsafe` (or similar). Rain's `Block<Item>` zeroes with a `memset` after `me(size)` today.
- [ ] Use semantic analysis to prevent conditions that would allow two pending errors of the same kind (decision 2 of the error-handling design).
- [ ] Explicit `out t T` parameters, using the hidden-destination machinery.
- [ ] Re-raising a caught error; `!!` handlers that produce a value.
- [ ] Source file and line in errors.
- [ ] Chaining errors ("caused by") through `next`.

## Text

- [ ] Revisit the format of a `Num` converted to `Text`. It is `%g` today (six significant digits, `1e+06`), kept for now. The likely better choice is the shortest form that reads back to the same number (`0.1`, `1000000`, `3.14159265`), which needs a shortest-round-trip routine in the library; fixed decimals are the other option.
- [ ] Number formats inside the marks of a formatted text literal (digits after the point, width, padding), such as `` `price:.2` ``. Decide together with the `Num` format above.
- [ ] `IO.print`/`IO.write` without the buffer: when a function takes a compile-time argument list (`func print(def messages ...)`), pass a formatted text literal as its pieces and write each one in a compile-time loop, so nothing is allocated. The parser already keeps the pieces as a flat chain marked `isFormattedText`.
- [ ] `@noFormat` is on a whole function today, so `IO.printf("%s\n", "Hi `name`")` is refused although only the format matters. Once parameters can carry attributes (they do not parse today), move it to the format parameter.
- [ ] A text literal between the backticks of another (`"a `pick("x")` b"`) is an error. A stack of parser contexts would allow it.

## Library

- [ ] `removeAt` picks its behavior by type (`List` in order, `Some`/`Many`/`Cache` by swap) and every array type also has the explicit `removeInOrder` and `removeBySwap`. Collapse `List`/`Some`/`Many` into one type with a `def intent` parameter once generics support default arguments.
- [ ] `dyn` binding (sketch): `func foo() dyn T` lets each use pick the binding, so `var x = foo()` and `ref y = foo()` compile two versions. Candidates: `[]` (returns `ref Item` so `list[i].x = 1` and `list[i] += 1` work, although a by-value read is cheaper for a small value type) and `each()` (yields `ref Item` for the same reason). One corner already works this way without a keyword: `in`/`out` on a generic `Item` pass by value when the type argument is not an owner (`DataDefine.movesOwner`, `getEffectiveKeyKind`).
- [ ] Consuming `take`, design notes: a `ref` borrow of the instance taken earlier in a `free { }` scope outlives it (memory-safe, the storage is pooled, but it no longer names the instance it borrowed). Two ways to close that: a `@temp` attribute on the `var` local that states its lifetime intent, or allowing the form only on a `var` binding of a `@hidden` type (planned for member definitions), so no outside `ref` can exist. Also open: it is limited to `object` types without a `fini`, and it is untested when the consumed type belongs to another module (the take refers to the type's pool root global directly; it is declared `extern`, so it should link).
- [ ] `TextView == TextView` compiles and compared equal for equal characters in a probe; what it compares is untested and unspecified.
- [ ] `Ez.Library/Ez-TestBuilder.z` holds `TextBuilder`; the file name looks like a typo.
- [ ] `Ez.Math`: `Mat4x4.rotate` has two overloads with empty bodies; `Mat4x4.transform(Vec3D)` ignores the position, so it transforms a direction and not a point; `Ray2D` and `Ray3D` are empty; the constants (pi and others) are commented out.

## Documentation and specification

Decisions to make. Each has a `> **Review:**` note in the specification that says what the compiler does today:

- [ ] Field types: may an `error` be a field, and should a `struct` be able to hold a `Text`? Today a `struct` and a `union` hold only `enum`, `union` and `struct` fields and raw pointers (`Types.md`, last note).
- [ ] `union`: it is unsafe everywhere by intent, but nothing enforces that: a union is declared and its fields are read without `@unsafe`. Decide whether using one should require `@unsafe` until the `kind` field exists (`Types.md`, "`union`").
- [ ] Operators: are they meant for `struct` only? They can be declared on an `object` and a `piece` today (`Expressions.md`, "Operator overloads").
- [ ] Operators without a return type (`func me + (n T) { ... }`): for which categories, what `a += n` means for an operator that declares a return type, and whether unary minus gets the form (`Expressions.md`).
- [ ] `match`: the default case, and whether an `enum` match must cover every value. Today there is neither (`ControlFlow.md`, "`match`").
- [ ] `enum`: explicit values (`north = 1` is a syntax error today) and the underlying integer type (`Types.md`, "`enum`").
- [ ] Build modes: what `-debug`, `-safe` and `-fast` each promise. Today `-fast` is `-O3`, `-safe` only adds `-fno-strict-aliasing`, and the default build is not optimized (`CInterop.md`, "Build modes").
- [ ] `Errors.md` and `CallingConventions.md` open with a note that they were written from the removed plans and have not been reviewed.

Documentation intent to supply. These pages state no intent, or only part of one, because no file gives it:

- [ ] `Types/Entity`: when should code that is not a game use an `entity` over an `object`?
- [ ] `Tooling/Driver`: what the build modes are for (see the decision above).
- [ ] `Basics/Numbers`: why `Int` is 32-bit and `Integer` 64-bit, and what `Index`, `Byte` and `Unit` are each for. The page explains `Count` only.
- [ ] `Library/List`: how few is "a few" for `Some`. The page gives no number.

Other:

- [ ] The website's keyword page coloured each keyword by kind (`{:.key}`). `KeywordIndex.md` is plain Markdown so that it also reads on GitHub, and the colours are gone.

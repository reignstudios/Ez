# Ez development agenda

## Next

Error handling (`Ez.Design/Specification/Errors.md`):

- [x] Phase 3: `fatal`, `fail`, `!?`, failure forms.
- [x] Phase 4: `error` types, `fault`, `!!`.
- [ ] Phase 3 (`init`): fallible `init` with field tracking (section 5).
	- [x] Inline types: `piece`, `tuple` (`tuple` shares the path but has no test of its own yet).
	- [x] Heap type `object` (and `error`), without a user base type.
	- [x] `tuple` and stale weak reference after a failed `object` `init` (`Pass/Lifetime/FailInitMore.z`).
	- [x] Heap type `memory` (`Pass/Lifetime/FailInitMemory.z`).
	- [x] `entity`: slot removed with the swap-remove, count restored (`Pass/Lifetime/FailInitEntity.z`).
	- [x] A derived `entity` whose base `init` fails, both directions (`Pass/Lifetime/FailInitEntityBase.z`).
	- [x] Base call `me(args)` failure in both directions, for `object` (`Pass/Lifetime/FailInitBase.z`).
- [x] Phase 5: `??` chains (`Pass/Lifetime/NilHandler.z`, `Fail/NilHandlerBool`).
- [x] Phase 5: conditions on optional and weak values (`if x`, `!x`, `and`/`or`) (`Pass/Lifetime/ValidConditions.z`).

Next steps:

- [x] Phase 5: Rain migration. Order: `Shader` (`init` fails instead of returning with `gpuShader = nil`), then pipeline and mesh creation, then `Context` (`setup() Bool` becomes a fallible `init` or a `setup()` that fails), then the examples (`if x == nil { ...; C.Lib.exit(n) }` becomes `!? { ... }` or `!! fatal ...`). Wrap raw C resources that are freed by hand on early returns in a `memory`/`object` type with `fini` (decision 8). Verify teardown on a forced failure of each.
- [x] Allow `aspect` types to declare `init` constructors (`Pass/Lifetime/AspectInit.z`, `Fail/AspectInit`). Implemented as: the aspect's `__init` receives the address of its slot, so no value-returning constructor is emitted; this stays valid if aspect fields later become index-based properties over the SoA arrays. Not yet covered: construction inside a `piece` that holds aspects, an aspect field inherited from a base entity, and generic aspects. Original note: they follow the value-type calling conventions of `tuple`/`piece`: `[Default]`, `[Result]` or `[OutParam]`, never `[Sentinel]`, built directly in the ECS SoA slot. Aspects stay illegal as owning locals and parameters, so `me.field = T()` inside an entity `init` is the only construction site. A fallible aspect `init` then fails the enclosing entity `init`, and the row is never published.
- [x] A fallible `init` on a type with a generic base (`Pass/Lifetime/FailInitGenericBase.z`). This also fixed a derived type calling the `fini` of a generic base, and reading a field inherited from one, which failed in lowering even without `fail`.
- [x] `??` on an optional borrow of an inline value (`Pass/Lifetime/NilHandlerInline.z`). The choice is made between the two borrows, so `ref x = a ?? b` binds the original; both sides must be addressable for a `ref` binding.

- [x] Rain: `RenderStep` `init` fails instead of returning half-built; `hasTarget()` reports a missing swapchain texture (minimized window). `Player.refreshGamepad` holds the id list in an `SDLBlock`.
- [ ] Rain: `Skinning.z` still frees its Assimp scene by hand. It cannot use an owner type yet because of the module-dependency issue below.
- [ ] Rain: lower the resource owners in `Rain-Resource.z` (and `Shader`) from `object` to `piece` where their uses permit. No longer blocked: `fini` is now allowed on `piece`, `tuple` and `aspect` (`Pass/Lifetime/InlineFinalizers.z`). They are usually owned sections of another structure; `object` is only needed for weak references. Sharing will come from an internal ref-count written in the resource code itself (explicit `bind`/`unbind`, managed by engine code such as `MeshInstance3D`), not from a language feature.

Issues:

- [ ] Pointer kinds (`*` vs `[]`) are not checked when either side is still a generic parameter, and the specialization-time assignment check (`TypeDefine.validateSpecialization`) does not compare kinds. A `T*` <- `T[]` mix inside a generic type can compile.
- [ ] `Lowering.coerce` still ends with a silent `return value` for pointer mismatches; the pointer-kind check lives in the resolve pass only.
- [ ] No syntax yet for storing a value through an instance pointer (`p = 7` is an error; an empty `p[]` was floated).
- [ ] Conversions do not check `const`: a `const T*` can be assigned to a plain `T*`, dropping the protection (the C compiler only warns).
- [ ] `const` applies to the whole type, so a `const` at an inner pointer level (C `T *const *`) cannot be written. See `Ez.Projects/libs/SDL3/FIXME.md`.

- [ ] It's currently possible to assign a `struct` (and possibly other types) to a numeric literal, resulting in C compiler errors. This should be caught at resolve.
- [ ] Declaring any `object` in a program pulls in the `Ez` module, whose generated C carries every specialization of a library generic in the package set (for example `Some<RenderPipe>` from `Rain-Render.z`), which then pulls in `Rain` and `SDL`. `Rain/Examples/Animation/Skinning.z` links only Assimp, so adding an `object` to it fails at link time with undefined `SDL_*` references. Specializations should only be emitted for modules the entry point reaches.
- [ ] `var x = T(args) !? return` followed by a statement on the next line fails with "Failed to get Name define's scope: TypeDefine is null" on the next use of `x`; `!? { return }` and `!? return false` work. The bare `return` probably takes the next line as its value.
- [x] Assigning to an optional owning field or global drops the owner it held (`Pass/Lifetime/ReassignField.z`), matching locals (`Pass/Lifetime/Reassign.z`). The new value is complete first, then the target is tested against `nil` and dropped.
- [ ] Reassigned owning fields, remaining work:
	- [x] `a.b = f(a.b)` drops nothing: the implied take left the field `nil` (`TakeAction.takesTarget`). Only for a plain function call whose other arguments are owners or numeric values, so nothing passed can lead back to the target.
	- [x] Non-optional owning heap fields (`var me.pipeline GraphicsPipe`) drop the old owner, without a test.
	- [x] Every `init` tracks its own fields, so a second assignment to the same field drops the first.
	- [ ] Elide the drop when the field was taken in an earlier statement: `var s = SplitTrio(me.root, x) ... me.root = merge(...)` and `var p = SplitPair(node.right, value); node.right = p.lower` in `CUB1.z` still test. Needs a per-path "field is nil" fact that calls and writes through other references invalidate.
	- [x] A `piece` field, and a field of a generic type bound to an owner, drop the old value (`Pass/Lifetime/ReassignPieceField.z`).
	- [ ] A `tuple` held in a field still stores without a drop.
	- [ ] A method called from an `init` before the field's first assignment sees raw storage: an optional field is tested, a non-optional one is dropped outright. Assign the field first (`RenderPipe.init` assigns `me.depth = nil`); the compiler does not check this.
- [ ] An `object` cannot own a `memory` field with a flexible array: the generated `_copy` is rejected with "Cannot copy a flexible array instance without its tail size" even when nothing copies the object. Either skip generating `_copy` for such types or reject only an actual `copy`. Worked around in Rain by keeping `Block<T>` values as locals.

- [ ] An implied `take` of a field passed to a call clears the field even when the result is assigned straight back: `lower.right = merge(lower.right, upper)` emits `ez_t0 = _lower->_right; _lower->_right = 0; _lower->_right = merge(ez_t0, _upper);` (`Ez.Examples/CUB/CUB1.z`). The up-front clear is a pointless memory write and should go when the assignment target is the taken field. Design notes for the fix (deferred, not a blocker):
	- A callee that may `fail`/`fault` does not need the clear as a precondition: assign `nil` to the field on the failure branch only, before cleanup runs. The success path writes the result directly.
	- A callee reaching the owner another way (another argument, a global, a weak reference) is what `free { ... }` is for: it gives heap stability within the scope, so a `free` of the previous binding does not kill the instance until after the scope. The analysis should rely on that rather than keep the clear for this case; check what holds outside a `free` scope before eliding there.
	- The lowering is in `Lowering.lowerValue` (`TakeAction` case, `isNullingField`); the assignment side is `lowerAssignment`/`tryLowerReplace`.

- [ ] The unary negative operator overload still declares and returns its type explicitly (`func me - () V3D<T> { return V3D<T>(-me.x, -me.y, -me.z) }` in `Ez.Library/Ez/Math-Vec3D.z` line 102, and the other vector/normal types), while the binary operators (`func me - (n T) { me.x -= n ... }`) use the injected return form. Align it once `me`-as-reference in `struct` has settled.
- [ ] A module global declared after a type whose `init` uses it is emitted too late in the generated C (`'<Module>_seen' undeclared`); seen while writing `FailInitMore.z`, not yet investigated.
- [ ] An `all` loop pulls every module in the package that declares an entity into the build (its `setup` is a dependency), so unrelated test modules in one folder are compiled together. Seen when `FailInitEntity.z` made every `Pass/Lifetime` test reference `ez_exit_FailInitEntity`.
- [ ] Confusing diagnostic: calling a function with the wrong number (or types) of arguments reports `Failed to resolve Name: Can't find name token` on the function name, as if it did not exist (seen with `C.Math.powf(n)`, which takes two arguments). When a name exists but no overload matches, report the mismatch and list the candidates. Done for one case only: a temporary passed to a borrowing parameter of an inline type, or used as a receiver (`Fail/TemporaryPieceArgument`, `Fail/TemporaryReceiver`).
- [ ] Improve Ez diagnostics for casts currently rejected by the C compiler.
- [ ] Revisit generic call binding.

## Optimizations

Minor improvements that are not bugs: generated code size, compile times, `-O0` build performance.

- [ ] Skip the `_free`/`_kill` destructors of a `piece` or `tuple` that has nothing to destroy (no `fini`, and no owning field, in the type or its bases). They are emitted empty today and still called at scope exit and on reassignment. Needs a per-type "needs destruction" fact that follows inline fields transitively and is decided per specialization for generic types; `freeFuncDefine == null` is already the "nothing to drop" test in `Lowering` (`lowerCleanup`, `tryLowerReplace`, `lowerBaseDestroy`), but `FreeAction`, `TakeAction` and `injectFreeMemberCalls` also assume the destructors exist.

- [ ] `free { }` scopes are drained entirely at run time (`Ez__lost_register`/`Ez__lost_drain` in `Ez.h`). A static analysis could elide a scope that provably loses nothing, or call `_kill` directly where a drop provably cannot occur inside a scope. The removed `FreeScopeAnalysis` (git history) computed the types a scope can lose.

## Deferred

- [ ] Support forwarding dependent type arguments (`T` and `LayoutPair<T>`) to another generic function. Start with an ordinary Ez example, bind through the existing specialization path, and decide how overload resolution and diagnostics should work when a call depends on the concrete type. Generated allocations already pass concrete size and alignment to `Ez.RAM`, so this does not block allocator work.
- [ ] Move the fixed allocator's bump and page-chain logic into Ez, keeping platform page mapping and unmapping behind the runtime boundary.
- [ ] Make "lazy parsing" where `build.ini` holds module timestamps for entire project structure (`.z` files) and parses only files reached for from entry.

## Future

- [ ] Thread-local runtime state. These are plain globals today and must become thread-local (or otherwise isolated) once Ez's threading model is settled: `Ez__free_depth`, `Ez__lost_chain` and `Ez__lost_pool` in `Ez.h`, and each heap type's `_lost`, `_lost_depth` and `_dead` (`free { }` machinery), and the `entity`/`aspect` ECS storage and counts.
- [ ] `free { }` escape checks are local to the function: a borrow can still leave a scope through a callee (a `ref` field of an outer tuple written by a called function, or a borrowed call result stored by the callee). Needs per-function summaries.
- [ ] Replace the `Aspect[]` special case (`TypeName.isAspectArray`: the elements of the array are the values themselves, not references) with a general `isFlatArray` flag on `TypeDefine`. `aspect` types set it automatically; a `@FlatArray` attribute enables it on any other type. No use case outside `aspect` yet.

- [ ] `memory` base `init`: settle how zeroing is chosen before implementing anything. Options: two base `init` overloads, one over `malloc` and one over `calloc` (needs no compile-time branching, which the compiler does not have yet for `def` parameters); a `def zero Bool` parameter (`me(size, zero)`); or always `calloc` unless the type is marked `@unsafe` (or similar). Rain's `Block<Item>` zeroes with a `memset` after `me(size)` today.

## Carried over from the plan files

Open items that were left in `PLAN_FINAL.md` and `PLAN_FINAL_2_CALLING.md`. The design they belong to now lives in `Ez.Design/Specification/Errors.md` and `Ez.Design/Specification/CallingConventions.md`.

- [ ] The by-value wrapper `T(args)` is still emitted for inline types, although calls no longer use it.
- [ ] The register-return rule is hard-coded to Windows x64; move it into the target profile when a second target is verified.
- [ ] A global whose initializer is a constructor call (`var shared Pair = Pair(1, 2)`) is rejected with "initializer is not constant".
- [ ] Globals are emitted in C at their source position, so a function above one that uses it fails to compile ("undeclared"). Declare globals before all function bodies. (Likely the same cause as the `'<Module>_seen' undeclared` issue above.)
- [ ] Use semantic analysis to prevent conditions that would allow two pending errors of the same kind (decision 2).
- [ ] Rename `@extern(...)` (`ExternAttribute`) to `@C(...)` (`CAttribute`), leaving room for per-backend overrides (`@GLSL(...)`, `@HLSL(...)`). An empty `@C` on a function selects the C calling convention while keeping Ez's name mangling; `@C("name", size, align)` gives exact interop details; an empty `@C` on a field, local or global lowers to the Ez name as the exact symbol.
- [ ] Explicit `out t T` parameters, using the hidden-destination machinery.
- [ ] Re-raising a caught error; `!!` handlers that produce a value.
- [ ] Source file and line in errors.
- [ ] Effect declarations for traits, function values and `@extern`. Until then, effectful functions cannot be used through them.
- [ ] Chaining errors ("caused by") through `next`.
- [ ] `in`/`out` of large `tuple`/`piece` values as an owning-reference move, behind an internal option (possibly a per-type attribute) for A/B benchmarks.
- [ ] Phase 6 tuning, each measured on Rain first: small non-mutating struct receivers by value; large non-mutated struct parameters by `const` pointer; `restrict` on destinations; tagged pointers for nullable `[Sentinel]` results; folding single-use temporaries in the C printer; per-specialization effects for generic functions.
- [ ] Shader backend (GLSL/HLSL) on the IR, with a target profile that rejects pointers, recursion, labelled breaks and fallible functions.
- [ ] Document that an `all` loop inside an entity `init` can observe the half-built entity (unsupported).

## Library collections
- [ ] A generic type nested in a generic type (`piece Stack<Item> { object Link<Item> { ... } }`) is emitted once per specialization of the outer type, so two outer specializations redefine the same C functions. `StackLink` and `ChainLink` are declared at module level until this is fixed.
- [x] `list[i] = Obj()` goes through the index setter (`func me []=(index Count, in item Item)`), which destroys the old item.
- [ ] `List<Obj>(count)` creates zeroed slots of a non-optional owner: reading one before it is set is a `nil` dereference. `free` of such a slot is safe (it is tested), but a zeroed `piece` slot still runs its `fini` on zeroed storage. Either require `Item?` for the zeroed constructors or drop them for owning items.
- [ ] `removeAt` picks its behavior by type (`List` in order, `Some`/`Many`/`Cache` by swap) and every array type also has the explicit `removeInOrder` and `removeBySwap`. Collapse `List`/`Some`/`Many` into one type with a `def intent` parameter once generics support default arguments.
- [ ] No `remove(item)` or `contains(item)` yet: generic code has no way to compare two `Item` values.
- [ ] A module that calls an iterator of another module declares every function the iterator's module uses on a type this module also uses (see `Compiler.cs`, "iteratorHelpers"). Members of other types are left out, which removed the C warnings about undeclared structs; it should declare only what the expanded body reaches. See "Lazy module loading", step 4.
- [ ] A generic field (`var me.item Item`) is not finalized at program exit through a global.
- [ ] `copy` of a type that owns raw memory (a pointer field released by a `fini`, such as every library collection) is rejected (`Fail/CopyRawOwner`, `Fail/CopyRawOwnerField`). It needs a user-written copy: decide the syntax (see `PLAN_TEXT_PIECE.md`). A generic `copy item` of such a type argument is not checked yet.
- [ ] `dyn` binding (sketch): `func foo() dyn T` lets each use pick the binding, so `var x = foo()` and `ref y = foo()` compile two versions. Candidates: `[]` (returns `ref Item` so `list[i].x = 1` and `list[i] += 1` work, although a by-value read is cheaper for a small value type) and `each()` (yields `ref Item` for the same reason). One corner already works this way without a keyword: `in`/`out` on a generic `Item` pass by value when the type argument is not an owner (`DataDefine.movesOwner`, `getEffectiveKeyKind`).
- [x] Consuming `take`: `take local.field` on a non-optional owning field of a `var` local destroys the rest of the instance at once, also inside a `free { }` scope (`Pass/Ownership/ConsumingTake.z`). `StackLink` and `ChainLink` use it in `pop` and the `remove` functions.
- [ ] Consuming `take`, design notes: a `ref` borrow of the instance taken earlier in a `free { }` scope outlives it (memory-safe, the storage is pooled, but it no longer names the instance it borrowed). Two ways to close that: a `@temp` attribute on the `var` local that states its lifetime intent, or allowing the form only on a `var` binding of a `@hidden` type (planned for member definitions), so no outside `ref` can exist. Also open: it is limited to `object` types without a `fini`, and it is untested when the consumed type belongs to another module (the take refers to the type's pool root global directly; it is declared `extern`, so it should link).

## Lazy module loading

Goal: build only what the entry point reaches. Start from the entry module, load a module the first time something can name it, and run every pass (parse, resolve, validate, emit) over that set only. Sibling programs in one folder stop re-parsing each other, and a package is not parsed in full for every program that uses it. A cached "module directory" keyed by file timestamps then lets unchanged parts be trusted without reading them.

What happens today (checked in the code):
- `Compiler.addPackage` walks the whole package folder, reads every `.z` file and builds the module tree from the file names. `Compiler.parse` parses every module, and all resolve passes run over every package. Only emission is selective (`selectBuildModules` follows used definitions from the entry module).
- The `.ini` next to any `.z` file adds its `[Ez] PackagePaths`, so a program also loads the packages its siblings depend on.
- Resolving is the larger cost, not parsing. `ez check` in `Ez.Tests/Pass/Lifetime` (32 programs): 0.04s parse, 0.17s resolve. The saving has to come from not resolving unreachable modules, so the cut must apply to all passes.
- Siblings leak into each other's output. Building `A.z` next to `B.z` puts B's `Some<Num>` functions into A's `Ez.c`, because specializations (`usedGenerics`), `isUsedByOtherModules` and the `all` counter are recorded while resolving every module. An error in any sibling also fails every build in the folder.

Steps:
- [ ] 1. Reachable set. After parsing a module, collect its UpperCase words and match them against the modules they could name: its children, the children of each enclosing module (siblings, then up), the top-level modules of every loaded package, the children of `Ez`, and the children of any module already in the set (for `A.B` and `using A`). Repeat until nothing is added, then run the existing passes over that set. This keeps the pass order as it is. Loading a module on demand in the middle of resolving would need every earlier pass to run for it on the spot.
	- A module is loaded whole (all its files): the files share one scope, including `using`, overloads and `impl`. Each enclosing module is loaded too, without its other children, because its declarations are visible unqualified.
	- `Ez`, `Ez.RAM` and `C` are always in the set (`setupLibraryPackage` looks their types up by name).
	- Module names must be UpperCase for the scan to be complete. The check in `parseModuleKeyword` is commented out and a lower-case file name is accepted today.
- [ ] 2. Finding a module's files needs no package-wide walk. The files of `A.B` can only be `A/B.z`, `A/B-*.z`, `A.B.z` and `A.B-*.z`, so listing the folders on its own path is enough. An embedded `module X { }` is always a child of the module of the file it is written in (a clash with a file module is already an error), and that parent is loaded before `X` can be named.
- [ ] 3. Module directory cache: per file, its modified time and size, the embedded modules it declares, whether it declares `init()`, and the types its `impl` blocks extend. Per folder, its modified time and file list.
	- A folder's time changes only when a file is added, removed or renamed directly in it. Editing a file changes neither its folder nor any folder above (checked on NTFS). So "this branch is unchanged" cannot be read from folder times: each known file must be checked, and each folder whose time changed listed again. Compare times for equality, not "newer than", so a restored older file is seen.
	- `build.ini` sits in the per-language folder (`cache/C/build.ini`) and `BuildPlan.save` rewrites it whole. The directory is language-independent and belongs in its own file one level up.
	- A package used by many programs (the library) needs one place for its directory. Its folder may be read-only, so each program's cache may have to hold a copy keyed by package path.
	- With step 2 the cache is not needed to find modules. It pays for: choosing the entry module without a name, `impl` lookups (below), and later skipping resolve and C emission for a module whose own source and dependencies are unchanged, which is the large saving at scale and needs a per-module interface stamp.
- [ ] 4. Prototypes from what is called. A module's "Used Functions" list comes from `usedFuncDefines`, which is filled while resolving and widened by the iterator helper import. Record the callees and globals each lowered function refers to (lowering already knows them per specialization) and declare exactly those. This replaces the "iteratorHelpers" import.

Decisions needed:
- [ ] Cross-module `impl`: its members are attached to the target type's scope and are visible everywhere, with or without `using`. With lazy loading that would depend on whether the module holding the `impl` happened to be loaded. Either make an extension visible only where its module is in scope (same module, an enclosing one, or `using`), or record `impl` targets in the directory and load those modules with the type.
- [ ] Shared cache: programs in one folder share `bin/cache/C`, and a specialization is emitted into the module that declares the generic (`Ez.c`). Once each program gets only its own specializations, siblings overwrite each other's `Ez.c` and `Ez.o` and rebuild on every switch. Either give each entry module its own cache folder or emit specializations into the module that uses them.
- [ ] Packages: read a module's `.ini` when it joins the set, before scanning its names. A top-level name found in two packages is resolved by load order (`findPackageModule` returns the first match); with lazy loading that order follows discovery, so it needs a fixed rule or an error.
- [ ] Unreachable code is no longer checked. `ez check` without a module name could keep checking the whole folder.
- [ ] Entry module without a name: only the top-level files of the working package need to be looked at (or their cached `init()` flag).

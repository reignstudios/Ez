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
- [x] Conversions check `const`: dropping it implicitly is an error in an initializer, an assignment, an argument and a return (`Pass/Types/ConstConversions.z`, `Fail/ConstDrop*`). See [TypeMarks.md](Ez.Design/Specification/TypeMarks.md), "`const` in conversions".
- [ ] `const` applies to the whole type, so a `const` at an inner pointer level (C `T *const *`) cannot be written. See `Ez.Projects/libs/SDL3/FIXME.md`.

- [ ] It's currently possible to assign a `struct` (and possibly other types) to a numeric literal, resulting in C compiler errors. This should be caught at resolve.
- [ ] Declaring any `object` in a program pulls in the `Ez` module, whose generated C carries every specialization of a library generic in the package set (for example `Some<RenderPipe>` from `Rain-Render.z`), which then pulls in `Rain` and `SDL`. `Rain/Examples/Animation/Skinning.z` links only Assimp, so adding an `object` to it fails at link time with undefined `SDL_*` references. Specializations should only be emitted for modules the entry point reaches. Update 2026-12-23: a build now loads and resolves only the modules the entry module reaches, and `Skinning.z` built with an `object` added. `-reparse`, and so `ez test` and `ez check`, still resolves every module of every package.
- [ ] `var x = T(args) !? return` followed by a statement on the next line fails with "Failed to get Name define's scope: TypeDefine is null" on the next use of `x`; `!? { return }` and `!? return false` work. The bare `return` probably takes the next line as its value.
- [x] Assigning to an optional owning field or global drops the owner it held (`Pass/Lifetime/ReassignField.z`), matching locals (`Pass/Lifetime/Reassign.z`). The new value is complete first, then the target is tested against `nil` and dropped.
- [ ] Reassigned owning fields, remaining work:
	- [x] `a.b = f(a.b)` drops nothing: the implied take left the field `nil` (`TakeAction.takesTarget`). Only for a plain function call whose other arguments are owners or numeric values, so nothing passed can lead back to the target.
	- [x] Non-optional owning heap fields (`var me.pipeline GraphicsPipe`) drop the old owner, without a test.
	- [x] Every `init` tracks its own fields, so a second assignment to the same field drops the first.
	- [ ] Elide the drop when the field was taken in an earlier statement: `var s = SplitTrio(me.root, x) ... me.root = merge(...)` and `var p = SplitPair(node.right, value); node.right = p.lower` in `CUB1.z` still test. Needs a per-path "field is nil" fact that calls and writes through other references invalidate.
	- [x] A `piece` field, and a field of a generic type bound to an owner, drop the old value (`Pass/Lifetime/ReassignPieceField.z`).
	- [x] A `var` field of a `tuple` drops the old value; an `out` field must be handled before it is assigned again.
	- [ ] A method called from an `init` before the field's first assignment sees raw storage: an optional field is tested, a non-optional one is dropped outright. Assign the field first (`RenderPipe.init` assigns `me.depth = nil`); the compiler does not check this.
- [ ] An `object` cannot own a `memory` field with a flexible array: the generated `_copy` is rejected with "Cannot copy a flexible array instance without its tail size" even when nothing copies the object. Either skip generating `_copy` for such types or reject only an actual `copy`. Worked around in Rain by keeping `Block<T>` values as locals.

- [ ] An implied `take` of a field passed to a call clears the field even when the result is assigned straight back: `lower.right = merge(lower.right, upper)` emits `ez_t0 = _lower->_right; _lower->_right = 0; _lower->_right = merge(ez_t0, _upper);` (`Ez.Examples/CUB/CUB1.z`). The up-front clear is a pointless memory write and should go when the assignment target is the taken field. Design notes for the fix (deferred, not a blocker):
	- A callee that may `fail`/`fault` does not need the clear as a precondition: assign `nil` to the field on the failure branch only, before cleanup runs. The success path writes the result directly.
	- A callee reaching the owner another way (another argument, a global, a weak reference) is what `free { ... }` is for: it gives heap stability within the scope, so a `free` of the previous binding does not kill the instance until after the scope. The analysis should rely on that rather than keep the clear for this case; check what holds outside a `free` scope before eliding there.
	- The lowering is in `Lowering.lowerValue` (`TakeAction` case, `isNullingField`); the assignment side is `lowerAssignment`/`tryLowerReplace`.

- [ ] The unary negative operator overload still declares and returns its type explicitly (`func me - () V3D<T> { return V3D<T>(-me.x, -me.y, -me.z) }` in `Ez.Library/Ez/Math-Vec3D.z` line 102, and the other vector/normal types), while the binary operators (`func me - (n T) { me.x -= n ... }`) use the injected return form. Align it once `me`-as-reference in `struct` has settled.
- [ ] A module global declared after a type whose `init` uses it is emitted too late in the generated C (`'<Module>_seen' undeclared`); seen while writing `FailInitMore.z`, not yet investigated.
- [ ] An `all` loop pulls every module in the package that declares an entity into the build (its `setup` is a dependency), so unrelated test modules in one folder are compiled together. Seen when `FailInitEntity.z` made every `Pass/Lifetime` test reference `ez_exit_FailInitEntity`. Update 2026-12-23: a build no longer loads the unrelated modules; this remains under `-reparse`, which `ez test` implies.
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
- [ ] The cache is kept out of the module search by its name alone: `cache` and `bin` are not module names, so they are never searched. A cache moved with `-cache` or `[Ez] CachePath` to a folder with an UpperCase name inside a package would be searched, and the `Ez` backend writes `.z` files there. A dedicated name (such as `ezcache`) or a marker file would make this exact.
- [ ] A top-level module name found in two packages is an error for now. Supporting it needs package names, or root modules in place of package folders with project-level aliasing.
- [ ] Module loading, later steps (`Ez.Design/Specification/Modules.md`, "Loading modules" and "The module tree"):
	- Prototypes from what is called: a module's "Used Functions" list comes from `usedFuncDefines`, filled during resolve and widened by the iterator helper import in `selectBuildModules`. Have lowering record the callees and globals each function refers to, per specialization, and declare exactly those. This removes the "iteratorHelpers" import and its `usesType` filter.
	- Skip resolve and emission for unchanged modules. Needs, per module, a stamp of its own files, the stamps of the modules it depends on (both from `tree.ini`), and the set of specializations requested from it (which is why the cache is per entry module).
	- Emit a specialization into the module that uses it, so a library module's C is the same for every program and can be shared between entry modules.
	- The word rule loads more than is used: any word that names a child of a loaded module loads that child (`C.Math` loads `Ez.Math` too). A word after a `.` could be limited to the children of what the left side can name.
	- `ez test` loads every module (`-reparse`), so the test suite runs the lazy path only in `Ez.Tests/Project`.

## Future

- [ ] Thread-local runtime state. These are plain globals today and must become thread-local (or otherwise isolated) once Ez's threading model is settled: `Ez__free_depth`, `Ez__lost_chain` and `Ez__lost_pool` in `Ez.h`, and each heap type's `_lost`, `_lost_depth` and `_dead` (`free { }` machinery), and the `entity`/`aspect` ECS storage and counts.
- [ ] A `tuple` with a `ref` field can carry a borrow of a local out of its function: `func make() out View { var it = Item(); return View(it) }` compiles, and the caller reads a destroyed instance. `Fail/ReturnLocalBorrow` covers only a direct borrow. Needs the same per-function summaries as the next item, so a constructor or call records which arguments its result borrows.
- [ ] `free { }` escape checks are local to the function: a borrow can still leave a scope through a callee (a `ref` field of an outer tuple written by a called function, or a borrowed call result stored by the callee). Needs per-function summaries.
- [ ] Replace the `Aspect[]` special case (`TypeName.isAspectArray`: the elements of the array are the values themselves, not references) with a general `isFlatArray` flag on `TypeDefine`. `aspect` types set it automatically; a `@FlatArray` attribute enables it on any other type. No use case outside `aspect` yet.

- [ ] `memory` base `init`: settle how zeroing is chosen before implementing anything. Options: two base `init` overloads, one over `malloc` and one over `calloc` (needs no compile-time branching, which the compiler does not have yet for `def` parameters); a `def zero Bool` parameter (`me(size, zero)`); or always `calloc` unless the type is marked `@unsafe` (or similar). Rain's `Block<Item>` zeroes with a `memset` after `me(size)` today.

## Carried over from the plan files

Open items that were left in `PLAN_FINAL.md` and `PLAN_FINAL_2_CALLING.md`. The design they belong to now lives in `Ez.Design/Specification/Errors.md` and `Ez.Design/Specification/CallingConventions.md`.

- [ ] The by-value wrapper `T(args)` is still emitted for inline types, although calls no longer use it.
- [ ] Text literals are collected per C file, so the same literal used in two modules is stored twice. Merge them at link time or in one shared file.
- [ ] Generic specializations are emitted in the generic's module, so `Ez` depends on every loaded package that specializes one of its types. A program that uses `Ez` and only part of a package (the Assimp example on the Rain path) then links the whole package.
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

## Carried over from the access and text plans

The plans (`PLAN_ACCESS.md`, `PLAN_ASSIGNMENTS.md`, `PLAN_TEXT*.md`) and their notes are removed. The design now lives in `Ez.Design/Specification/` (`Types.md` "`Text`", "Type extensions" and "Conversions", `Bindings.md`, `Ownership.md`, `TypeMarks.md`, `Modules.md`). These items were left open.

Decisions to make:

- [ ] Revisit the format of a `Num` converted to `Text`. It is `%g` today (six significant digits, `1e+06`), kept for now. The likely better choice is the shortest form that reads back to the same number (`0.1`, `1000000`, `3.14159265`), which needs a shortest-round-trip routine in the library; fixed decimals are the other option.
- [ ] Number formats inside the marks of a formatted text literal (digits after the point, width, padding), such as `` `price:.2` ``. Decide together with the `Num` format above.
- [ ] `IO.print`/`IO.write` without the buffer: when a function takes a compile-time argument list (`func print(def messages ...)`), pass a formatted text literal as its pieces and write each one in a compile-time loop, so nothing is allocated. The parser already keeps the pieces as a flat chain marked `isFormattedText`.
- [ ] `@noFormat` is on a whole function today, so `IO.printf("%s\n", "Hi `name`")` is refused although only the format matters. Once parameters can carry attributes (they do not parse today), move it to the format parameter.
- [ ] A text literal between the backticks of another (`"a `pick("x")` b"`) is an error. A stack of parser contexts would allow it.

Known holes:

- [ ] A function can return a borrow of an inline field, and its caller can write through the result, which goes around the field access rules. Needs `const` returns, or a per-function "returns a borrow of parameter N" fact.
- [ ] `const`: a `const` struct that holds a plain pointer hands that pointer out when copied; a function called on a `const` value can return a borrow that is not `const`; variadic arguments are not checked. See `TypeMarks.md`.
- [ ] A `ref` of a heap type can be re-aimed at a local of an inner scope. The check exists for inline types only.
- [ ] The literal-write check is not followed through a second `ref` (`ref a = "A"`, `ref b = a`, then a write through `b`).
- [ ] The element-borrow check (`ref t = list[i]` then `list.add(x)`) does not see growth inside a function that is passed the collection, nor a `ref` from `first()`, `last()`, a loop variable or a field. Branches are walked in order, not merged. A `TextView` is not checked at all.
- [ ] A function that stores a raw pointer to the characters of a lent text into something that outlives the call is not caught.

Smaller gaps:

- [ ] A new text is not a receiver (`(a + b).count`, `Text("42").toInt()`, `line.slice(0, 2).isEmpty()`) and cannot be passed in a variadic position (`IO.write("%s", a + b)`). Both ask for a `var` first.
- [ ] The compiler-held temporary is hard-wired to `Text` (`BinaryOperator.isFreshText`). Generalize with a type attribute (the plan's `@autovar`) when a second type needs it.
- [ ] `x[]` on a call result (`list.at(i)[] = v`) is not supported; bind the result to a `ref` first.
- [ ] `r[] = value` on a `ref` to a `piece`, in a generic body where the type is a parameter, does not drop the old value.
- [ ] The moved-`ref` check is per function and not flow-sensitive: a `ref` re-aimed at something valid after the move is still rejected.
- [ ] The `me` rule for an `@unsafe` `init` (section 10 of the removed assignments plan) is not built. Nothing uses it.
- [ ] Only constructors are ranked by how closely numeric arguments fit. Ordinary overloaded functions still take the first match.
- [ ] A value of an unrelated type given to a `struct` or `object` still reaches the C compiler. `piece` and `tuple` targets are checked at resolution.
- [ ] `@autoCopy` trusts that the type's `copy` is constant-time. Nothing checks it.
- [ ] `Text.toNum()` can be off by one unit in the last place for long decimals. `toUpper`/`toLower` are ASCII only.
- [ ] The append shortcut of `Text` grows by doubling and has not been benchmarked.

## Library collections
- [ ] A generic type nested in a generic type (`piece Stack<Item> { object Link<Item> { ... } }`) is emitted once per specialization of the outer type, so two outer specializations redefine the same C functions. `StackLink` and `ChainLink` are declared at module level until this is fixed.
- [x] `list[i] = Obj()` goes through the index setter (`func me []=(index Count, in item Item)`), which destroys the old item.
- [x] The constructors that created `count` zeroed items are gone from `List`, `Many` and `Some`. `List` and `Many` have `init()` and `init(capacity Count)`, and neither zeroes memory.
- [ ] `Array<Item, count>` still starts as zeroed, unconstructed items, so it is unsafe for anything but numeric and optional (`T?`) items: reading a zeroed non-optional owner is a `nil` dereference, and a zeroed `piece` slot still runs its `fini` on zeroed storage. The fix is a general way to restrict a generic type parameter to a class of types (here "valid when zero-filled": numeric and nullable types), checked when the type is specialized. It should not be a rule written for `Array` alone.
- [ ] `removeAt` picks its behavior by type (`List` in order, `Some`/`Many`/`Cache` by swap) and every array type also has the explicit `removeInOrder` and `removeBySwap`. Collapse `List`/`Some`/`Many` into one type with a `def intent` parameter once generics support default arguments.
- [ ] No `remove(item)` or `contains(item)` yet: generic code has no way to compare two `Item` values.
- [ ] A module that calls an iterator of another module declares every function the iterator's module uses on a type this module also uses (see `Compiler.cs`, "iteratorHelpers"). Members of other types are left out, which removed the C warnings about undeclared structs; it should declare only what the expanded body reaches. See "Module loading, later steps" above.
- [ ] A generic field (`var me.item Item`) is not finalized at program exit through a global.
- [ ] `copy` of a type that owns raw memory (a pointer field released by a `fini`, such as every library collection) is rejected (`Fail/CopyRawOwner`, `Fail/CopyRawOwnerField`). A `piece` or `tuple` can now declare `copy() { ... }` (`Ownership.md`); the library collections do not have one yet. A generic `copy item` of such a type argument is not checked yet.
- [ ] `dyn` binding (sketch): `func foo() dyn T` lets each use pick the binding, so `var x = foo()` and `ref y = foo()` compile two versions. Candidates: `[]` (returns `ref Item` so `list[i].x = 1` and `list[i] += 1` work, although a by-value read is cheaper for a small value type) and `each()` (yields `ref Item` for the same reason). One corner already works this way without a keyword: `in`/`out` on a generic `Item` pass by value when the type argument is not an owner (`DataDefine.movesOwner`, `getEffectiveKeyKind`).
- [x] Consuming `take`: `take local.field` on a non-optional owning field of a `var` local destroys the rest of the instance at once, also inside a `free { }` scope (`Pass/Ownership/ConsumingTake.z`). `StackLink` and `ChainLink` use it in `pop` and the `remove` functions.
- [ ] Consuming `take`, design notes: a `ref` borrow of the instance taken earlier in a `free { }` scope outlives it (memory-safe, the storage is pooled, but it no longer names the instance it borrowed). Two ways to close that: a `@temp` attribute on the `var` local that states its lifetime intent, or allowing the form only on a `var` binding of a `@hidden` type (planned for member definitions), so no outside `ref` can exist. Also open: it is limited to `object` types without a `fini`, and it is untested when the consumed type belongs to another module (the take refers to the type's pool root global directly; it is declared `extern`, so it should link).

## Lazy module loading
- [ ] Revisit: a top-level module name found in two packages is an error for now. Supporting it needs package names, or "root modules" in place of package folders, with project-level re-aliasing.

## Documentation and specification

Left over from the documentation restructure of 2026-12-23 (97 pages in nine folders under `Ez.Design/Documentation/`; rules in `Ez.Design/Specification/` only).

Decisions to make. Each has a `> **Review:**` note in the specification that says what the compiler does today:

- [ ] Field types: may an `error` be a field, and should a `struct` be able to hold a `Text`? Today a `struct` and a `union` hold only `enum`, `union` and `struct` fields and raw pointers (`Types.md`, last note).
- [ ] `union`: it is unsafe everywhere by intent, but nothing enforces that: a union is declared and its fields are read without `@unsafe`. Decide whether using one should require `@unsafe` until the `kind` field exists (`Types.md`, "`union`").
- [ ] `trait`: what a trait value holds. Nothing is implemented (`Types.md`, "`trait`").
- [ ] Inheritance: a `piece` now inherits only from a `piece`. Still open: must every other base have the category of the derived type (a `struct` with an `object` base passes `ez check` today), and what does redeclaring a base function mean (`Types.md`, "Inheritance")?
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

Found while checking the examples:

- [ ] `Text(65)` with a literal selects `init(value Char)` and gives `"A"`, while `Text(n)` with an `Int` variable and `var t Text = 65` give `"65"`. A number literal given to overloaded numeric constructors seems to take the first one declared.
- [ ] `IO.printf("%s\n", Text(2.5))` is rejected with "Can't find name token - `printf`", while `IO.printf("%s\n", "a" + b)` compiles: an explicit constructor call in a variadic position is not matched.
- [ ] `using Shapes` does not resolve a child module declared in the same file with `module Shapes { }`; the full path is needed.
- [ ] `TextView == TextView` passes `ez check`; what it compares is untested and unspecified.
- [ ] `Ez.Library/Ez-TestBuilder.z` holds `TextBuilder`; the file name looks like a typo.
- [ ] `Ez.Math`: `Mat4x4.rotate` has two overloads with empty bodies; `Mat4x4.transform(Vec3D)` ignores the position, so it transforms a direction and not a point; `Ray2D` and `Ray3D` are empty; the constants (pi and others) are commented out.
- [ ] What an `all` loop sees of an entity created or freed while it runs is not specified (`ECS/AllLoops`).
- [ ] The line under "Smaller gaps" that says a new text cannot be passed in a variadic position looks out of date: `IO.printf("%s\n", a + b)` compiles, and `CInterop.md` says the text is lent.
- [ ] The website's keyword page coloured each keyword by kind (`{:.key}`). `KeywordIndex.md` is plain Markdown so that it also reads on GitHub, and the colours are gone.

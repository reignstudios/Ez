# PLAN_1A: full setup at every `init` exit

Step 1a of `PLAN_ALL.md`. The decisions there are the input; this file turns them into ordered work. Status words: **Checked** (verified against the compiler on 2026-12-24), **Decided** (settled in `PLAN_ALL.md`), **Proposed** (mine, to confirm), **Question**.

## What this step resolves in `TODO.md`

Copied from "Planned in the plan files". The commit that finishes the step removes them there.

- [ ] A bare `return` in an `init` skips the fields below it and compiles.
- [ ] A non-optional owning field assigned on only one path compiles and crashes at run time.
- [ ] `T()` on a type without a matching `init` fails with the internal error "Failed to find FuncDefine of Call".
- [ ] A method called from an `init` before a field's first assignment sees raw storage.
- [x] The constructor syntax changes to `me.base(args)` and `me(args)`. (Stage 1, done.)
- [x] `var x = T(args) !? return` takes the next line as the value of the `return`. (Stage 0, done.)

Also closed here, from `Construction.md`: "Enforcing the required base call on every execution path is deferred", and for `memory`, "accessing `me` before allocation, or omitting or repeating the call on an execution path, is currently unchecked and unsafe".

## What the compiler does today

**Checked** with probe programs.

| Case | Today |
|---|---|
| A field no path assigns | Holds whatever the storage held. A reused `object` slot printed the previous instance's value (55); a `piece` and a `struct` printed stack garbage (99, 97). Storage is not zeroed, so a default is a real write. |
| A field of a type with `init()`, never assigned (`var me.inner Inner`) | `Inner`'s `init` does not run. |
| A base call on one path only (`if n > 0 { me(n) }`) | Compiles. The base fields are garbage on the other path. |
| A base call twice (`me(n)  me(n + 1)`) | Compiles. The base `init` runs twice. |
| A field read before it is assigned (`me.b = me.a + 1  me.a = 3`) | Compiles and reads raw storage. |
| `T()` on a type with no `init` | Internal error. |
| `return` in the entry point | Works. |

**What already exists** (`Ez.Compiler/Syntax/Actions/TakeAction.cs`, the ownership analysis):

- `OwnershipState` carries two sets per path, `fieldsAssigned` (on every path) and `fieldsMaybeAssigned` (on some path), and merges them correctly at joins. That is exactly the three-state fact this step needs.
- `recordFieldAssignment` fills them, but only for owning fields and built aspect fields, and only for fields of the `init`'s own type.
- `withFieldFrees` reads them at *failure* exits of a fallible `init` and already reports "assigned on only some paths to this failure". `fallibleInitMe` tracks "the base part is built" the same way, for fallible `init`s only.
- Nothing reads the sets at a normal exit.

So the analysis is an extension of working code, not a new pass. The new parts are the defaults, their injection in lowering, the injected `init()`, and the syntax change.

## The rules

**Decided**, restated in one place as the text that goes into `Construction.md`.

1. At every exit of an `init` that is not a failure (the end of the body and every `return`), every field of the type is set up, and the base part is built exactly once.
2. At such an exit a field is assigned on every path, on no path, or on some paths. The compiler knows which.
	- Every path: nothing is added.
	- No path: the field's default is written at the exit. A field whose type has no default is an error that asks for an assignment.
	- Some paths: an error. Assign it on every path or on none.
3. **Defaults.** A number is zero, a `Bool` is `false`, an `enum` is its first value, and `T?`, `T!` and raw pointers are `nil`. Any other type's default is its `init()`, written or injected. A type whose every `init` takes arguments has no default.
4. **A type that declares no `init` gets an injected `init()`**, which is the empty body: every field takes its default by rule 2. A field without a default makes that an error at the type, naming the field. **A type that declares any `init` gets none.**
5. `me.base(args)` calls a constructor of the base type. `me(args)` calls another constructor of the same type.
6. `return` is allowed in an `init` and in the entry point.

**Proposed additions**, each needed to make the rules complete:

- **Decided: a delegating call sets up everything, and comes first.** After `me(args)` every field and the base part count as assigned. An `init` that delegates may not touch `me` before the delegation (no field assignment, no `me.base`), and delegates at most once per path. A later assignment to a field is an ordinary reassignment (the old value is dropped). The reason:

	```ez
	object Enemy Actor
	{
		var me.name Text
		var me.hp Int
		init(name Text, hp Int) { me.base()  me.name = name  me.hp = hp }
		init(name Text)
		{
			me.name = "?"       # Error. The delegated `init` assigns `name` as raw storage,
			me.base()           # so this text would never be dropped; and the base
			me(name, 100)       # would be built twice.
		}
	}
	```
- **A fallible `init()` is not a default.** A field whose type's `init()` can fail must be assigned explicitly, so that a failure is always visible where it is handled. The injected `init()` therefore never fails.
- **Default cycles are an error.** `object A { var me.b B }` and `object B { var me.a A }`, neither with an `init`, would construct without end. The error names the cycle. An optional field (`B?`) breaks it, since its default is `nil`.
- **Categories.** The rules hold for `struct`, `piece`, `tuple`, `object`, `entity`, `aspect`, `memory` and `error`. A `union` is exempt: its fields share storage, so "every field" has no meaning; an injected `init()` zero-fills it.
- **Fields with no default:** a `ref` field of a `tuple`, an `out` field, and a flexible array (which is storage, not a value, and is exempt from the check).
- **Aspect fields.** The compiler binds an aspect field to its slot. The value in the slot follows the same rules as any field: it is built by `me.life = Life(args)`, or by the aspect's default.
- **`memory`.** `me.base(size)` obtains the storage, so no field of `me` may be read or written before it. With "exactly once on every path" this closes the unchecked case in `Construction.md`.
- **Generic fields** (`var me.item Item`): whether `Item` has a default is known per specialization, so rules 2 and 4 are checked when the type is specialized, and the error names the type argument.
- **Decided: an `@extern` struct type has no default.** A field of such a type (an `SDL.Event` held in a type) must be assigned, like any field without a default; nothing depends on zeroed storage. What is needed for that is a way to make a value: `T()` on an `@extern` struct is the explicit, zero-filled value (`me.event = SDL.Event()`), and it is not a default.

## Reading `me` before it is set up

**Checked:** today a field can be read before it is assigned, and a function called on `me` in the middle of an `init` sees raw storage. Rule 1 alone does not cover this, because it looks only at exits.

**Decided: two rules.** (Stage 2 still measures how much existing code they touch.)

1. **A direct read of a field needs it assigned on every path to that point.** `me.b = me.a + 1` before `me.a` is assigned is an error, exactly like a local. This is free: the state is already there. The same holds for a part of a field: `me.place.x = x` before `me.place` is assigned is an error.
2. **Using `me` as a whole needs it complete.** A function called on `me`, `me` passed as an argument, stored, or captured by an `all` loop over its own type are "whole uses". At the first whole use on a path, the pending defaults are written (the ones rule 2 above would have written at the exit), and from there every field is set up. A field with no default that is still unassigned at that point is an error: "assign `x` before `me` is used here".

The effect is that the defaults move from "at the exit" to "at the first whole use, or at the exit, whichever comes first". The reason for writing defaults late (a failing `init` builds nothing it must clean up) is kept: a default written before a later failure is dropped by the existing failure-exit code, since it then counts as assigned.

It also closes two entries of other steps for free: a weak reference to a half-built `me` stored during `init`, and an `all` loop in an entity `init` that sees the half-built entity (`TODO.md`, step 3).

**Cost.** Code that calls a helper on `me` early and assigns fields after it must reorder, or the fields need defaults. Stage 2 measures how often that happens before the error is turned on. `RenderPipe.init` already assigns `me.depth = nil` first for this reason, and would no longer need to.

## Work, in order

Each stage is one commit with its tests, the specification change first and the documentation page in the same commit (`AGENTS.md`). The full suite runs at the end of every stage.

### Stage 0: the `!? return` parser bug (done)

**Done.** In a function that returns nothing, a `return` ends at the end of its line (`Parser.parseReturnAction`). A function that returns a value may still start the value on the next line, which the math library does. Test: `Pass/Lifetime/HandlerBareReturn.z`. Rule: `ControlFlow.md`, "`return`".

- `var x = T(args) !? return` followed by a statement on the next line takes that statement as the value of the `return`. A bare `return` ends at the end of the line.
- Find it in the handler parsing (`FailHandler`) and the `return` parsing; `!? { return }` already works.
- Tests: `Pass/Lifetime` (a bare `!? return` followed by a statement, in a function and in the entry point).

### Stage 1: `me.base(args)` and `me(args)` (done)

**Done.** The parser turns `me.base(args)` into the base call (`Parser.parseCall`, `Call.isBaseCall`); a bare `me(args)` resolves to another unnamed `init` of the same type (`Call.isDelegatingInit`, `KeyDefine.tryFindInit`) and is lowered as a call on the same storage (`Lowering.lowerBaseInit`). The old form gets "to call the base constructor write `me.base(...)`". No member can be named `base`, and `me.base` without a call is an error. 22 call sites were migrated, and the Box3D bindings' fields named `base` became `jointDef` and `hull`. Tests: `Pass/Types/Delegation.z`, and `Fail/BaseMemberName`, `BaseFunctionName`, `BaseCallOutsideInit`, `BaseAsValue`, `BaseCallOldForm`, `DelegateToSelf`, `BaseCallNoBase`.

Left for the later stages: "nothing may touch `me` before a delegating call, and at most one per path" is not checked yet (Stage 3, with the other path rules); a `memory` type cannot delegate (its storage comes from `me.base(size)`, so the delegated `init` would have to hand `me` back; an error for now).

The original list:

- **Parse and resolve.** `me.base(args)` becomes the base call (`Call.baseInitOwner` is set for it, as for `me(args)` today). `me(args)` now selects an `init` of the same type; it is new, and lowers to a call of the sibling internal initializer on the same storage.
- **`base` is a protected name:** a user member named `base` is an error; `me.base` cannot be assigned, taken, freed, copied over or re-aimed; `me.base(args)` is only valid in an `init`; a type without a written base has no `me.base`, except `memory` (`me.base(size)`). Reading through `me.base.name(...)` belongs to step 2 of `PLAN_ALL.md` and is not built here.
- **Migration.** 17 base calls in `.z` sources (3 in the Rain library, 1 in a Rain example, 2 in examples, 7 in tests, the rest in the library) and 24 mentions in `Ez.Design`. A `memory` type's `me(size)` becomes `me.base(size)`.
- **A helpful error for the old form:** `me(args)` where no `init` of the same type matches but one of the base does says "use `me.base(...)`".
- The `Ez` backend (`Builder_Ez.cs`) prints the new forms.
- Tests: `Pass/Types` (base call, delegation, delegation into a base call, `memory`), `Fail` (member named `base`, `me.base` assigned, `me.base(...)` outside an `init`, the old form).
- Spec: `Construction.md` "Base call", `Types.md` "Inheritance". Docs: the construction and inheritance pages.

### Stage 2: track every field, and measure (done)

- Widen `recordFieldAssignment` to every field of the `init`'s type (not only owning ones), and to every `init` (not only fallible ones) for the base part (`fallibleInitMe` becomes "the base part of this `init`").
- Treat a delegating `me(args)` as assigning everything.
- At each normal exit (`analyzeExit` for `return`, and the end of the body) compute the three states per field and for the base part.
- **Report only, no errors yet.** A compiler switch prints every violation over the library, Rain, the examples and the tests: fields on some paths, fields on no path without a default, base calls not exactly once, direct reads before assignment, and whole uses of an incomplete `me`. This list is the real size of the migration and decides question 1. It goes into this file.

**Done (report only).** `OwnershipState` carries "set up on every path" and "on some path" for every field of the `init`'s type and for the base part, and the analysis reports what the rules would reject when the environment variable `EZ_INIT_REPORT` is set (`TakeAction.cs`, "Full setup of `me`"). Nothing is rejected yet.

**Measured** over the Rain library and its five examples, the library, the examples and every pass test (lines are distinct field and place pairs):

| What | Count | Meaning |
|---|---|---|
| Default injected at an exit | 191 | Works as designed. Mostly types that set some fields and leave numbers and optionals alone. |
| Field read or partly written before it is assigned, field has a default | 49 | See the question below. 22 are user lines; the rest are the same fields seen from generated code. |
| Default written early, at a whole use of `me` | 33 | Works as designed. Mostly math types whose `init` calls a function on `me` to fill itself (`Quat`, `M4x4`, `Basis3D`). |
| Real violations | 8 | Listed below. |

The eight violations:

- `Camera3D.init` (`Rain-Camera.z`) calls `me.perspective(...)` and `me.viewPort.reset()` before `me.base()`. The base call moves to the top.
- `RenderPipe.init` (`Rain-Render.z`) calls `me.resizeDepth(context)` before `me.pipeline` is assigned, and `pipeline` has no default.
- `RenderStep` (`Rain-Render.z`): `colorTargetInfo` and `depthTargetInfo` are `@extern` structs never assigned on some exit. They need the explicit `T()` value.
- `MeshPreset3D` (`Rain-Mesh.z`): `vertexCount` and `indexCount` are assigned in some `match` cases only. This is the missing `match` default.
- `DerivedItem` (`CopyTake.z`) and `DerivedUnit` (`EntityFree.z`), two tests, never call the base `init`.

So the migration is small, and the whole-use rule costs two places.

**Question raised by the measurement: partial writes.** The 49 are almost all one idiom, filling an inline field member by member before the field itself was ever assigned:

```ez
entity Spaceship
{
	var me.place Place
	init(x Int)
	{
		me.place.x = x      # `place` was never assigned as a whole.
	}
}
```

It is how every entity fills its aspects today.

**Decided: it is an error.** A field must be assigned as a whole before any part of it is read or written: `me.place = Place3D(x, y)`, or `me.place = Place3D()` followed by `me.place.x = x`. An aspect slot is already built in place by the calling convention, so this costs nothing and keeps one way of doing it; the injected `init()` of Stage 4 removes the pain of writing constructors for plain aspects. It also means a field is treated exactly like a local: no read before assignment, with or without a default. The default only fills a field that the `init` never touches. The 22 user lines migrate in Stage 4, once plain types have their injected `init()`.

### Stage 3: defaults and their injection

- One function answers "what is the default of this field's type" (`TypeDefine`): zero, `false`, first `enum` value, `nil`, the type's `init()`, zero-fill for `@extern`, or none. It is evaluated per specialization for generic types, and detects cycles.
- The analysis records, per exit (and per first whole use, if question 1 is accepted), the fields that need a default there. Lowering writes them at those points (`Lowering.cs`, where the scope-exit frees of a `ReturnAction` are already emitted). A default of a type with `init()` is an ordinary constructor call into the field, so the module's used-function lists must include it (`addUsedFuncDefine`, as `withFieldFrees` does for destructors).
- Failure exits are unchanged in shape: a field counts as assigned once its default is written, so the existing cleanup drops it.
- Turn the errors on: some paths; no path and no default; base call missing or repeated; direct read before assignment.
- Fix what Stage 2 listed, in the library, Rain, the examples and the tests.
- Tests: `Pass/Lifetime/InitDefaults.z` (each kind of default, a `return` before the last assignment, a default written before a failure and dropped by it, a reused `object` slot that must read zero), `Pass/Generics` (a generic field with and without a default), `Fail` (one per error message, including a generic specialization and a base call on one path).
- Spec: `Construction.md` (rules 1 to 3), `Errors.md` "Fallible `init`" (a default counts as assigned). Docs: the construction page and the fallible `init` page.

### Stage 4: the injected `init()`

- A type whose scope declares no `init` gets one (`TypeDefine`, where `injectEntityVars` and the other injections run), with an empty body, so Stage 3 does the rest. A type with any `init`, named ones included, gets none. **Decided:** an `impl` block is exactly as if its members were written in the type, so an `init` in a same-module `impl` counts, and the injection is decided after the `impl` blocks are merged.
- The error at the type for a field without a default, naming the field and saying "write an `init`".
- `T()` on a type with only constructors that take arguments gets a real message in place of "Failed to find FuncDefine of Call": it lists the constructors.
- Tests: `Pass/Types/DefaultInit.z` (each category, nested defaults, an entity with aspects, a generic type), `Fail` (field without default, default cycle, `T()` with no empty constructor).
- Spec: `Construction.md` (rule 4), `Types.md`. Docs: one new page, "Default construction".

### Stage 5: whole uses of `me`

- Mark the whole uses in the analysis (`analyzeExpr`: a call with `me` as receiver or argument, `me` as a value, an `all` loop in an entity `init`), write the pending defaults there, and report the error for fields still unassigned.
- Remove workarounds that only existed for this (`RenderPipe.init`'s early `me.depth = nil`).
- Tests: `Pass/Lifetime/InitWholeUse.z`, `Fail/InitIncompleteUse`.

### After the last stage

- Remove the resolved entries from `TODO.md` and the step from `PLAN_ALL.md`'s open list, and delete this file once its rules are in the specification.

## Gotchas

- **Two kinds of `init` body.** A named initializer alias (`init unit = T(1, 0)`) has no body and constructs through another; it is not analyzed.
- **Generic specialization.** Bodies are specialized by bindings, not cloned (`SpecializationBody.cs` already special-cases the base call). The per-exit default lists must be stored per specialization.
- **`piece` fields inside a field.** "Assigned" is per field of `me`. Assigning `me.inner.x` does not make `me.inner` assigned; only `me.inner = ...` or its default does.
- **Entities.** The storage setup (slot, `index`, aspect bindings) is compiler code that runs before the body and is not part of these rules. A failing entity `init` already removes its slot.
- **`error` types** come from a freelist like objects, so they need real writes too.
- **Order of defaults** at one point is declaration order, so a default whose `init()` has effects is predictable.
- **Code size.** Each exit of an `init` with several `return`s repeats the default writes. If that shows, the exits can share one block; not planned at first.
- **Globals and locals are outside this step.** A global declared without a value is "assigned by code before it is read", unchecked. **Decided for locals:** a local never takes a default; it must be assigned before use. That rule is not enforced for every local today (see "Found while planning").

## Found while planning

- **A local of an inline type without owners is not checked for "assigned before use".** `var c Counter` followed by a read of `c.n` compiles and prints garbage, for a `piece` and a `struct` alike. The rule is that a local must be assigned before use, with no default. What makes this its own piece of work: 21 places in today's sources declare a struct local and fill it field by field (`var uniforms DustComputeUniforms`, then `uniforms.a = ...`), or pass it to C to be filled (`SDL.pollEvent(event)`). The check needs to say when such a local counts as assigned: every field written, or one whole assignment (`var u = Uniforms()`). Listed in `TODO.md`; to be planned right after this step.

## Questions

All five questions of the first draft are answered and folded in above: the whole-use rule (accepted), `@extern` struct fields (no default, must be assigned), an `init` in an `impl` (counts), locals (no default, ever), and delegation (comes first).

Open: none before Stage 0. Stage 2's report may raise new ones.

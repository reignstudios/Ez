# PLAN_ALL (work in progress)

The high-level agenda for Ez, with pushback, a proposed order, and the open questions of each step. This file is for discussion only. Each step gets its own `PLAN_*.md` once we have gone through it here.

Status words used below:

- **Checked**: verified against the compiler, the tests or the Rain sources on 2026-12-23.
- **Decided**: settled by Philip in the discussion of this file. Everything else is open.
- **Pushback**: where I think the agenda as written should change.
- **Question**: needs an answer from Philip before the step's own plan can be written.
- **Gotcha**: something that will bite during the work even when the design is settled.

## The agenda as given

1. Rain and the examples: `object` to `piece` where `fini` now allows it, and finish removing "`return` from `init`" (`fail`, `fault` or `fatal` instead; `return` not allowed).
2. `trait`: its specification, its effect on `object`/`entity`, and its use with `def` parameters as a generic type class. The vtable form may apply to `object`/`entity` only at first.
3. A generic way to `free` (and call other trait functions on) "any entity", so `all` loops over aspects can reach an "entity trait". Vtable pointers assigned once per type, not once per instance.
4. `aspect` fields inside `object` and `piece` (the base of "prefabs"): an injected `index` in place of the header one, and a `piece` that shares the index of its parent through a per-type offset table.
5. Threading: primitives such as `lock`, and every global or single-threaded runtime design raised to thread-local state with guards that have sane defaults.
6. LSP ("ISP" in the original note, read as the language server): jump to definition, rename, error highlighting, built on threading and a more final specification.

Afterwards: work on Rain, then the port of the compiler from C# to Ez, including the LSP and other tools.

## Proposed order

**Decided**: the order below, with steps 2 to 4 designed together. That design needs a lot of intent written down first, so its plan will be long.

| # | Step | Note |
|---|---|---|
| 1a | `init` exits and full setup | Grew from "ban `return`" into "every field is set up at every exit of an `init`", with injected defaults and default constructors. |
| 1b | Rain `object` to `piece` | Only the types that can convert as they are. The rest stay `object`. |
| A | No destruction through a base type | A permanent ban "by use". `trait` bindings are the one polymorphic path. |
| 2+3+4 | One design, three implementations | One design document for dispatch and ECS storage, then implemented in the order 2 (static form first, then vtables), 3, 4. |
| G | Generic modules | New. Its own medium plan, after the static form of `trait` and before Rain. |
| P | Platforms and targets | New. Other systems and architectures, a target profile, measured calling conventions. Before threading. |
| B | Shader backend | New. Before heavy Rain work. |
| R | Regions | **Set aside by Philip (2026-12-26)**: not a planned feature. To revisit once more has been built with the core as it is. |
| 5 | Threading | **Built 2026-12-27.** Isolated thread heaps; manual threads first, then parallel `all` loops, planned together. Its sketch should be agreed before step 4 freezes the ECS storage layout. |
| last | LLVM backend | After Rain and the port. The C backend stays. |
| side | Editor diagnostics, then the LSP in stages | Side quests that can start at any time, now that error handling and `Text` are in place. |

Things the agenda does not mention and that I think belong on it are listed under "Missing from the agenda" at the end.

## Before step 1a: global order in the generated C (done)

**Done on 2026-12-24.** A function or an `init` written above a global that uses it failed in the C compiler (`'<Module>_counter' undeclared`), because a global is defined in C at its source position. Each module's C file now declares its globals (`extern`) before any function body (`Builder_C.writeModuleGlobalVarDeclarations`); the definitions stay where they were. Test: `Pass/Modules/GlobalOrder.z`. Rule: `Modules.md`, "Globals". Still open and separate: a type-level global in a generic type is undeclared in C (`TODO.md`).

## `TODO.md` and the plans

`TODO.md` opens with a section "Planned in the plan files", with one group of entries per step of this document. The rule, so that no entry is left dangling:

- Each individual `PLAN_*` file starts with the `TODO.md` entries it resolves, copied in as its checklist.
- The commit that finishes a step removes those entries from `TODO.md`. An entry the step did not resolve after all moves to the ordinary sections of `TODO.md`, with what was learned.
- A bug found while working on a step goes into that step's plan if the step will fix it, and into `TODO.md` if not.

## Step 1a: `init` exits and full setup (done)

**Done.** The rules are in `Ez.Design/Specification/Construction.md`, "Full setup"; Philip confirmed the result on 2026-12-25, and the individual plan is removed. What follows is the record of the discussion.

**Checked.**

- The compiler rejects `return value` in an `init`. A bare `return` is accepted: an `object` and a `piece` `init` with `if n > 3 { return }` before the last field assignment both pass `ez check`.
- No type `init` in Rain, the libs, or the examples still uses `return`. What remains is `Ez.Library/Ez/Math-Quat.z`, `init(basis Basis3D)` (three early `return`s in a `struct` initializer, each after a complete assignment), and program entry points `init()` (`Hello.z`, the SDL3 examples, two tests).
- **Nothing checks that an `init` sets up its fields.** An `object` whose `init` assigns a non-optional owning field on one path only compiles without a message, and reading the field crashes at run time (access violation).
- **There are no default constructors.** `Outer()` on a type that declares no `init` fails with the internal error "Failed to find FuncDefine of Call".
- Part of the machinery exists: a fallible `init` already tracks the owning fields of `me` like locals, and knows at each *failure* exit which ones were assigned on every path (`Errors.md`, "Fallible `init`"; `Fail/FailInitPartialField`). Non-owning fields are not tracked, and normal exits are not checked.

**Decided (direction).** The step is no longer "ban `return`". It is:

1. **Full setup.** At every exit of an `init` that is not a failure, every field of `me` is set up.
2. **Injection.** A field the `init` does not assign is set up by the compiler where it can be: numeric and nullable fields, and any type with an empty (default) constructor. Everything else is a compile error that asks for an explicit assignment.
3. **Default constructors.** A type gets a default constructor without one being written, so the simple cases need no manual work.

**Decided: `return` is allowed** in a type's `init` and in the program entry point. Every `return` is an exit like the end of the body: the full-setup check runs there and the defaults are injected there. No ban is needed, not even as a first state; `Math-Quat.z` and the entry points stay as they are. What I have confirmed is that the per-path tracking exists for owning fields at failure exits. How much work all fields and normal exits add is to be measured in this step's plan.

**Decided (rules).**

- A field is in one of three states at a non-failing exit: assigned on every path, on no path, or on some paths. The compiler always knows which, so it never emits a run-time "was this set up" test.
	- Every path: nothing to do.
	- No path: the default setup is injected **at the exit points**, or it is an error when the type has no default. Injecting at the exits (not at the start) means a failing `init` never builds defaults it would have to clean up.
	- Some paths: an error ("assign `x` on every path or on none"), as for locals.
- **A type that declares no `init` gets an injected `init()`.** Declaring none says "the normal thing".
- **A type that declares any `init` gets no injected one.** Declaring one says "construction must take one of these paths". A type that wants both an empty path and one with arguments writes both.
- **A field's default is its type's `init()`, written or injected.** So an unassigned `var me.inner Inner` allocates an `Inner` when `Inner` has an `init()`. That is not hidden cost: the field has to hold an instance either way. When `Inner` has only constructors with arguments, the field has no default and must be assigned.
- What else has a default: a number (zero), a `Bool` (`false`), an `enum` (its first value), and `T?`, `T!` and raw pointers (`nil`).
- **A type with no `init` and a field that has no default is an error at the type**, naming the field. The author must write an `init`.

**Decided: the constructor syntax changes in this step.** `me.base(args)` calls the base constructor and `me(args)` calls another constructor of the same type (details and protections under step 2, "`me.base`"). The path analysis of an `init` is written for these forms, including "the base is constructed exactly once on every path".

**Gotchas.**

- **Reads before the first assignment.** `TODO.md`: a method called from an `init` before a field's first assignment sees raw storage. Full setup at exit does not cover this. Either a field must be assigned before `me` is passed anywhere (strict, and catches the weak-`me`-stored-during-`init` case too), or it is left open and written down.
- **Base calls.** "Enforcing the required base call on every execution path is deferred" (`Construction.md`). It is the same path analysis and should be closed in the same pass.
- **Aspect fields** are built in place in their slot (`me.life = Life(args)`), and `memory` types have `me(size)`. Both need their own line in the rules.
- **Generic fields** (`var me.item Item`): whether `Item` has a default is known only per specialization, so the check runs there.
- **Globals** are outside this: a global declared without a value is "assigned by code before it is read" and nothing checks it.
- The parser bug in `TODO.md` (`var x = T(args) !? return` takes the next line as the value of the `return`) should be fixed in the same pass.

## Step 1b: Rain `object` to `piece` (done)

**Done.** All eleven candidates are a `piece` now: `SDLBlock`, `BufferResource`, `TransferResource`, `SamplerResource`, `GraphicsPipe`, `Shader`, `Image`, `GamepadLink`, `Dust`, `Trail`, `ImportedScene`. Every use was a field or a local, so no source needed a change beyond the keyword, and none is held in a global (the gotcha below did not arise). `Skinning.z` owns its Assimp scene through a `piece ImportedScene`, as `Astroids/Game.z` does. `TypeMarks.md` now says what the compiler does for `T?` on an inline type. A local set from a checked weak or optional reference (`ref found = me.target`) no longer asks for a second check. The six types listed as staying an `object` stay.

**Decided.** Convert only the types that can be a `piece` as they are used today. A type that is weakly referenced (`T!`) or held as an optional owner (`T?`) stays an `object`. The goal is that light types are light from the start, so the pattern is right for code written later; it is not to force every resource owner into a `piece`.

**Checked.** Rain and its examples declare 17 `object` types:

| Type | Outcome |
|---|---|
| `SDLBlock`, `BufferResource`, `TransferResource`, `SamplerResource`, `GraphicsPipe`, `Shader`, `Image`, `GamepadLink`, `Dust`, `Trail`, `ImportedScene` | Convert. No weak reference and no `?` use found. Each still needs its uses read (an `out` return, a collection item, a global). |
| `TextureResource`, `ComputePipe` | Stay `object`: held as `TextureResource?` (`RenderPipe.depth`) and `ComputePipe?` (`Game.z`). |
| `MeshShader`, `MeshResource3D` | Stay `object`: referenced weakly. |
| `MeshMaterial`, `Context` | Stay `object`. `MeshMaterial` follows `MeshShader`; `Context` is one instance passed everywhere. |

**Gotchas.**

- **A global `piece` with a `fini` and no value.** Rain declares globals without a value and assigns them in `setup`. An `object` global is `nil` until assigned, so a failed `setup` finalizes nothing. A `piece` global is zeroed storage, and its `fini` would run on that at exit (`SDL.releaseGPUBuffer(nil, nil)`). Any converted type that is held in such a global needs either a `fini` that tolerates zeroed storage, or to stay an `object`. Check this per type before converting.
- **`in`/`out` of a `piece` cannot be optional** (`TypeMarks.md`), so a factory `func load() out Shader?` has no `piece` form; it must `fail` instead.
- **Specification conflict, to fix in passing.** `TypeMarks.md` says `T?` is valid on a `piece` under `var`. The compiler rejects `var me.depth Res?` for a `piece` ("Optional inline types require a `ref` local or parameter"). Since the blocked types stay `object`, nothing here needs the feature; the specification text should be corrected to what the compiler does, with the feature left as a possible later addition.

**Leftover from `TODO.md`.** `Skinning.z` frees its Assimp scene by hand. The module-dependency problem that blocked an owner type there was fixed on 2026-12-23 for lazy builds. Fold it into this step.

## Step A: no destruction through a base type (done)

**Done.** The rules are in `Ez.Design/Specification/Types.md`, "Inheritance"; Philip confirmed the result on 2026-12-25, and the individual plan is removed. The step also built the per-function facts that follow a borrow through calls: growth of a collection inside a called function (`Bindings.md`), a borrow stored from inside a `free { }` scope (`Ownership.md`), a borrow of a local that leaves through a call or a `tuple` (`Bindings.md`), and a write through a function's borrowed result (`Modules.md`). What follows is the record of the discussion.

**Checked.** Two holes, both with a small probe program:

- **Entity.** `func kill(animal Animal) { free animal }` called with a `Dog` (`entity Dog Animal`) removes a slot from `Animal`'s storage, leaves `Dog`'s count unchanged and does not run `Dog`'s `fini`. This is silent corruption of ECS storage. Rain is exposed: `Camera3D Node3D`, `Movable3D Node3D`, `OrbitCamera Camera3D`.
- **Object.** A `Derived` passed to `func hold(in base Base) { free base }` is destroyed as a `Base`: `Derived`'s `fini` does not run and its owned fields are not dropped.

**Decided.** A permanent ban, by use, with `trait` bindings as the only way to get polymorphic destruction:

- A base type may `free` its own instances, in its own functions and anywhere else.
- A derived instance cannot be given to anything that leads to a `free` through the base-typed binding: it cannot call a base function that frees `me`, and it cannot be passed to a base-typed borrow that is freed, directly or further down the calls.
- Nothing is dispatched at run time for this. Code that must free "whatever this is" takes a `trait` binding (steps 2 and 3).

**What "by use" needs.** A fact per function and parameter: "this function may `free` what parameter N (or `me`) refers to", computed through the calls it makes. An upcast of a derived instance into such a parameter is the error. This is the first of the per-function summaries that `TODO.md` asks for in three other places (borrow escapes), so it is worth building as the general mechanism and not as a special case.

**For `object` the rule is simple.** An object is destroyed only through its owner, never through a `ref`. So the whole rule is: an *owning* upcast (`in`, `out`, or a `var` of a base type given a derived value) is an error, because an owner always ends in a drop. Borrowing upcasts stay free. No summary is needed.

**For `entity` the summary is needed,** because an entity is freed through any binding.

**Decided: stored references.** `free` through a stored reference (a weak field or global, `ref me.target Node3D!`) of a type that has derived types is an error. No per-function fact can follow a reference through a field, and the alternative is a type id in every instance, which is the class-style overhead `object` and `entity` are meant to avoid. Code that must free "some `Node3D`" holds a trait binding. The rule can be relaxed later behind semantic checks. A possible later attribute for an opt-in type id (tied to reshaping `error` into a base of `object`) is noted and deliberately not designed now.

**Decided: calls the fact cannot see.** For a function value, a C callback and a trait call, a base-typed parameter is assumed to be freed, so a derived instance cannot be passed there. Can be relaxed later if needed.

**Decided: the error names the chain.** The error is reported at the upcast, and says which function frees through which parameter (`kill` frees `animal`, called from ...).

**Decided: one category per inheritance chain.** A base must have the category of the derived type. The one exception is a `tuple` from a `piece`; the hidden headers are not written by the user. Every other mix becomes an error. Why: Inheritance does three things: it embeds the base as the first field of the derived type, it lets the derived type use the base's functions, and it lets a derived instance be passed where the base is expected. All three assume that base and derived are stored, passed and destroyed the same way, and that is exactly what the category decides. When the categories differ, each of the three goes wrong:

| Declaration (accepted by `ez check` today) | What goes wrong |
|---|---|
| `struct Tag Node` with `object Node` | A `struct` is copied freely and never destructs. `Tag` embeds `Node`'s header (`genID`, `next`) and `Node`'s owning fields, so every copy duplicates an owner and none is ever dropped. A `Node` function that stores `me` weakly records the `genID` of a stack value. |
| `object Thing Actor` with `entity Actor` | `Thing` is allocated as an object and dropped with its owner. `Actor`'s `init` and `free` register and remove an ECS slot, and its aspects live in arrays indexed by a slot `Thing` was never given. |
| `error Oops Node` with `object Node` | An `error` has no `genID` and comes from the error freelist. `Node`'s functions and weak references assume the object header. |
| `piece Part Node` with `object Node` | Already an error: a `piece` inherits only from a `piece`. This is the rule that now applies to every category. |

The compiler accepts these today only because nothing checks them, and several fail later with an internal error. This settles the first half of the Review note under "Inheritance" in `Types.md`; the second half (what redeclaring a base function means) is still open and belongs to step 2.

## Step 2: `trait` (done)

**Done.** The rules are in `Ez.Design/Specification/Types.md` ("`trait`", "`impl`"), `Bindings.md` (generic functions) and `Expressions.md` ("Equality"); Philip confirmed the result on 2026-12-25, and the individual plan is removed. What was built:

- `trait`, `impl Type as Trait { }` (also written inside the type, as `impl as Trait { }`), and constraints on the type parameters of types and functions, with direct calls per specialization.
- Trait bindings: a borrow, an owner (`var x Trait`, for an `object`) and a weak reference (`ref x Trait!`), each with the table of the instance's real type. `List<Shape>` holds owners of any shapes.
- The built-in traits `Object` and `Entity`, which every type of the category implements, and the header types renamed to `ObjectBase`, `EntityBase`, `MemoryBase` and `ErrorBase`. A trait may name one as its base (`trait Killable Entity`).
- The built-in constraints `Zeroable` and `Numeric`.
- Three forms of a generic function, and no `foo<T>()`: `func example(def x Int)` called `example(123)`; `func example(T)` or `(T Trait)` called `example(Int)`; `func example(x <T>)` or `(x <T Trait>)` called `example(value)`.
- `func me == (other T) Bool`, with `!=` as its opposite, `Me` in a trait, and the library trait `Equal`. A `struct` or `piece` whose fields all compare gets `==` from the compiler (2.7 below).
- `impl List<Item Equal> { }`: functions of a generic type that exist where the argument fits. `indexOf`, `contains` and `remove` on `List`, `Some` and `Many`.

**Decided after step 2 (Philip, 2026-12-25), not built yet.** The smaller gaps are in `TODO.md`, "Left from step 2".

- **A default body in a trait function** was an error at first. Built 2026-12-25 after the Fleet trial: each type that takes the default gets its own copy, checked in that type (`Pass/Types/TraitDefault`), and a node is declared with a trait as `var me.wing as Carrier { }`.
- **Effects are declared with `@may(...)`**, written where attributes go: `func me.load(path Text) Mesh @may(fail)`, `func me.step() @may(fail, fault)`. It is the only form; `@does(...)` and `@not(...)` are idioms kept in mind and not built, since no attribute already means "does not".
	- An implementation may do less than the trait function declares and never more. A call through the trait is handled as if it does everything declared.
	- The same attribute serves `@extern` functions, function values, and later `@API`: a library is shipped with a generated `.z` header in which every exported function carries what the analysis found, as attributes that another Ez compiler reads. So `@may` must be able to carry every per-function fact, such as `@may(free A|B)` for the free-scope analysis and `@may(fatal)`.
- **Function values** (`var f = add`) are their own small step. A function type carries the same `@may(...)`; how a function type is written is still to design.
- **A derived type that replaces a trait function of its base** stays an error, perhaps for good.
- **Asking a trait binding what it is: `is`, with narrowing.** `if node is FuncDefine { node.resolve() }`: inside the block `node` has the type, by the analysis that already narrows an optional or weak reference (`if weak { ... }`), and with its limits: a local or parameter name, ended by an assignment to it, and a longer path is given a local name first. `match` narrows per case in the same way. There is no binding form (`is T name`, `name = x as T`) and `::` does not convert a trait binding down to a type, since that can fail.
	- For a concrete type the test is one comparison of the table pointer, since each type has its own table per trait. `thing is OtherTrait` needs a lookup at run time and waits for a use.
	- Needed by the compiler port, not before.

What follows is the record of the discussion.

**Checked (before the step).** Only the keyword exists: it is lexed and parsed, and a field inside a `trait` is rejected. `impl Type as Trait` is in the specification but not parsed into anything, and no test or library file uses a trait. `Types.md` carries a Review note: a trait is described both as an inline value that is copied and never destructs, and as a vtable for `object`/`entity`.

There are two uses under one keyword:

- **Static use**: a constraint on a type parameter (`func draw(T Drawable, item T)`), checked at specialization, with direct calls and no vtable. For every category.
- **Dynamic use**: a binding of trait type that can refer to any implementing instance, with calls through a vtable. For `object` and `entity` at first.

**Decided: the static form is built first** (or alongside). It is the smaller job, it reuses the specialization that exists, and the library needs it for equality, hashing and the `Array` restriction.

**Decided: a trait is a reference shape, not a storage category.** The instance stores no vtable pointer. The vtable is chosen where a concrete type is converted to the trait, so it exists once per type and costs nothing per instance.

| Form | Holds | Meaning |
|---|---|---|
| `ref x Trait` | instance pointer + vtable pointer | A borrow. Checked like any `ref`. |
| `ref x Trait!` | instance pointer + `genID` + vtable pointer | A weak reference to any implementer. |
| `var x Trait` | instance pointer + vtable pointer | An owner of any implementer. Dropping it destroys the instance through the vtable. |

**Decided: every vtable carries a `free` entry**, the destructor of the concrete type (the top of the chain, never a base). This is what makes `var x Trait` correct, and the compiler port needs it: a tree of nodes is a tree of owning trait bindings. Later optimization: leave the entry out for a trait that is never used as an owner.

**The wrinkle: a conversion must know the exact type.** The vtable is chosen from the static type at the conversion. A base-typed borrow may refer to a derived instance, and a vtable chosen from the base would carry the base's destructor and the base's functions. Step A already gives the rule that closes this, so I propose to reuse it and add nothing new:

- An **owner** always has its exact type, because owning upcasts are errors (step A). So `var x Drawable = Sprite()` and `in`/`take` conversions are always exact.
- A **borrow** of a base type is converted to a trait binding only where the instance cannot be a derived one. In the "may free parameter N" fact of step A, a conversion to a trait counts as a free. A derived instance therefore cannot be passed to a base-typed parameter that is converted to a trait further down, and the error names the chain.
- Result: every trait binding has the vtable of the instance's real type. That covers `free` and the ordinary functions alike.

**Decided: who may write `impl T as Trait`.** The module of `T` or the module of `Trait`. A third module, which owns neither, may not; two implementations of one pair are an error.

**Decided (visibility of the functions).** Two separate rules:

- **Through the trait**: the functions of an `impl ... as Trait` have an extra privilege: they are reachable wherever the trait is used. The implementation is program-wide. A `T` converts to `Trait` anywhere both are visible, and calls through the trait binding (or through a constraint `T Trait`) need no `using`.
- **Directly on the type** (`thing.draw()`): the functions of an `impl T as Trait` follow the existing extension rule. They are ordinary functions of the module that wrote them, found on the type where that module is in view, exactly like the functions of a plain `impl T { }`.

It is the rule `impl T { }` already has, and it keeps a trait from adding names to a type behind the reader's back. **Decided: an `impl` cannot collide with the type's own functions.** When `T` already has a function with the name and parameters of a trait function, the trait uses that function, and an `impl T as Trait` that writes another is an error. So case 1 below is rejected: `sprite.draw()` and `shown.draw()` can never differ, and an `impl` for a type that already has every function is empty. Allowing it later, with a required call to the type's own function, is possible once there is experience with `me.base`. Case 2 stays as shown.

```ez
# 1. The type has its own `draw`, and an `impl` gives the trait another one. Rejected (see above).
trait Drawable { func me.draw() }

object Sprite { func me.draw() { IO.print("own") } }
impl Sprite as Drawable { func me.draw() { IO.print("trait") } }

var sprite = Sprite()
ref shown Drawable = sprite
sprite.draw()   # Would print "own".
shown.draw()    # Would print "trait" for the same instance. This is why the `impl` above is an error.
```

```ez
# 2. Two traits, in two modules, each give `Sprite` an `update`. `Sprite` has none of its own.
module Render  { trait Drawable { func me.update() }  impl Sprite as Drawable { func me.update() { ... } } }
module Physics { trait Body     { func me.update() }  impl Sprite as Body     { func me.update() { ... } } }

using Render
using Physics

sprite.update()            # Error: `update` comes from two traits in view. Which one?
ref body Body = sprite
body.update()              # Fine: the binding says which.
```

**Decided: a derived type implements what its base implements.** With `impl Node3D as Drawable` and `entity Camera3D Node3D`, a `Camera3D` is a `Drawable`. Its vtable is a copy of `Node3D`'s with its own destructor in the `free` entry. `Camera3D` may write `impl Camera3D as Drawable` to replace functions; the ones it does not write stay inherited.

**Decided: redeclaring a base function is an error for now, and a planned feature.** A derived type that declares a function with the name and parameters of a base function is rejected until the feature below is designed. It was meant to exist; what was never chosen is the rule that the base function must be called, and its syntax.

**Decided: the base is named explicitly, and `me(args)` becomes the adjacent constructor.** The constructor forms are switched in step 1a; redeclared functions come later. **Decided: the spelling is `me.base`.** The cast spelling was considered and is kept below for the record.

```ez
object Foo
{
	init(x Int, y Num) { ... }
	func me.example() { ... }
}

object Bar Foo
{
	init(x Int, y Num) { me.base(x, y) }           # Base constructor (required).
	init(z Text) { me(1, 2) ... }                   # Adjacent constructor (must lead to the base).
	func me.example() { me.base.example() }         # Redeclared: the base call is required.
}
```

- `me.base(args)` is the base constructor call. It takes over what `me(args)` means today.
- `me(args)` becomes a call to another constructor of the same type, which must itself lead to the base.
- `me.base` is an ordinary, documented name for the embedded base: `me.base.x` reads a base field, `me.base.example()` calls a base function, and passing `me.base` is what passing `me` to a base-typed parameter already does. The existing implicit forms are sugar for it.
- A redeclared function must call `me.base.name(...)`, enforced in the way the base `init` call is (later).

**What protects `base`.**

- It cannot be assigned, taken, freed, copied over or re-aimed, as a whole. Its fields follow their own access rules.
- `me.base(args)` is valid only in an `init`, once per path, before the base is read.
- A user field or function named `base` is an error.
- `me.base` has the base's type, so it is an upcast like any other: step A's "may free" rule and the exact-type rule for trait conversions apply to it unchanged.
- A type with no written base has no `me.base`; the hidden headers stay hidden. The one exception is a `memory` type, whose `me(size)` becomes `me.base(size)`.

**The cast spelling (considered, not chosen).** `Base::me(args)` in an `init` and `Base::me.example()` in a function, with the embedded field renamed to a hidden `_base`. What it buys: `base` stays free as a user name (the `me.base` spelling reserves it, as `memSize` is reserved already), and the base call names its target.

- **Gotcha: precedence.** **Checked** in `TypeMarks.md`: `::` binds looser than `.`, calls and indexing, so `T::a.b` is `T::(a.b)`. By today's rule `Base::me.example()` casts the *result* of `me.example()`, and `Base::me(1, 2)` casts the result of the adjacent constructor call. The cast spelling therefore needs a special case for `Type::me`, or parentheses at every use (`(Base::me).example()`).
- It repeats the base's name at each use, which is long for a generic base (`Resource<Mesh>::me(args)`), must be edited when the base changes, and needs a rule for naming a base further up the chain.
- It is not easier to migrate: each `me(args)` needs its base looked up, where `me.base(args)` is a fixed rewrite.
- A third spelling avoids both the reserved member and the repetition: a bare keyword `base` next to `me` (`base(x, y)`, `base.example()`). It reserves `base` as a local and parameter name instead, and the word appears about 100 times in today's `.z` sources.

Chosen: `me.base`. No special case in the cast rule, nothing repeated, and one reserved member name in a language that already has `memSize`.

**Considered: changing the precedence of `::`** so that `T::a.b` means `(T::a).b`. **Checked** against the `.z` sources (library, Rain, libs, examples, passing tests): of 148 casts, 83 have a path, call or index as their operand (`UInt32::Vec4D.memSize`, `Int::C.IO.snprintf(...)`, `C.Char[]::me.string`), 45 have a plain name or literal, 16 are already parenthesized because the operand is an expression, and none is wrapped in parentheses to continue with a member. The tighter rule would add parentheses to more than half of all casts and remove none. Keep the rule as it is.

**Gotchas of `me.base`.**

- Every base call in the library, Rain, the tests and the documentation is rewritten from `me(args)` to `me.base(args)`. A leftover `me(args)` does not fail to parse: it now means "another constructor of this type", so the errors must be good ("no `init` of `Bar` takes these arguments; did you mean `me.base(...)`").
- An adjacent call `me(args)` sets up every field, so the full-setup analysis of step 1a treats it as complete, and anything assigned before it is a double setup (an error, or a drop).
- A chain of adjacent calls must end in a constructor that calls the base; a cycle is an error.
- A redeclared function that a trait vtable inherits: the base's `impl` refers to the base function, the derived type has its own. Which one the inherited vtable holds must be stated when redeclaring arrives (I would say the derived one).

**Decided: what a trait binding may refer to.** The dynamic form is for `object` and `entity` (`error` and `memory` later if wanted). `var x Trait` is for `object` only, since an entity is never owned. The static form has no such limit.

**Decided: a trait may name a category as its base** (`trait Killable Entity`). Its implementers are limited to that category. A trait based on `Entity` lets its borrows `free`; a trait without a base, or based on `Object`, never frees through a `ref`. This is the "entity trait" of step 3, and it tells an `all` loop whether its trait parameter ranges over entities (and may `free`) or objects.

**Deferred: asking a trait binding what it is.** The C# compiler tests node types everywhere (`x is FuncDefine`), and Ez has no downcast by design, so the port needs an answer. It is the furthest point of this agenda and stays open. The candidates, for consideration along the way:

- `match` on the binding. Closest to the current class-style tree.
- A `@class` attribute on `object` types that adds an automatic type id. `error` could then become an `object` with `@class` that the compiler requires for `fault` and `!!`, and the `error` keyword could go. Not thought through.
- A tagged `union` (the planned `kind` field).

**Decided: the syntax of a constraint.** A type parameter may be followed by one constraint, in every generic declaration: `func draw(T Drawable, item T)`, `object Foo<T Object>`. The constraint is a trait, or a category named by its header type (`Object`, `Entity`), the same names a trait uses as its base.

**Planned: type classes with `|`.** `object Foo<T Object|Entity>`, and a named class `def Thing = Foo | Bar`. `|` is read specially between type names. It needs `def` to accept types, which was always the intended form of a general type alias. `struct A = B` stays as the alias that states its category at the declaration; a class spans categories, so it is a `def`.

**Questions.**

- **2.7 (decided, Philip 2026-12-25) No per-type boilerplate for the obvious case.** A type must not need an attribute or an `impl` on every declaration to be usable by generic code, as Rust's `derive` lists require. The compiler supplies the obvious case (a `struct` of plain values compares field by field and is `Equal`), and an `impl` is written only for a type that wants its own meaning. The same holds for traits added later, such as hashing and ordering.
- **2.6 (decided) Built-in constraint names.** The set "valid when zero-filled" is open (every `X?`, `X!` and raw pointer, plus the numeric types), so a `|` class cannot list it. The compiler answers a few constraint names itself (`Zeroable`, `Numeric`), used where a trait goes: `piece Array<Item Zeroable, def count Count>`. Mark patterns in a class (`Any?`) are not planned unless user code needs its own open sets.
**Gotchas.**

- **Effects.** `TODO.md`: "Effect declarations for traits, function values and `@extern`. Until then, effectful functions cannot be used through them." A trait function must declare whether it may `fail` or `fault`, and every implementation must fit. This is part of the trait specification, not a follow-up.
- **Generic types.** A vtable per specialization, emitted where? Specializations are emitted in the generic's module today, which `TODO.md` already lists as a problem.
- **Receivers.** Trait functions on a `struct` (copied receiver) or with `in me` need rules; the vtable form can avoid them by limiting itself to borrowing receivers.
- **Weak conversion.** `ref x Trait! = someWeak` copies the `genID` and picks the vtable from the static type, so the same exact-type rule applies to weak fields of a base type.

## Step 3: free and call "any entity" (done)

**Done; Philip confirmed and pushed on 2026-12-25.** The rules are in `Ez.Design/Specification/ECS.md`, "ECS iteration". There was no separate plan file: the decisions below were enough.

- `all owner Entity, life Life` binds the owner as a trait binding. The loop's table holds, per entity type, where the type keeps its instances and its table of the trait (`AllOwner`, `AllOwnerSetup`). A user trait of `Entity` filters the types. The owner may be the only parameter.
- `!Life` leaves out entity types (question settled: a loop may consist of an owner and exclusions; exclusions alone bind nothing and are an error).
- The three cases of a loop that frees (`AllLoopAnalysis`): a `free` of the loop's own entity is always allowed and the loop looks at the slot again (`AllAdvance`); any other free of an entity the loop may visit needs a `free { }` scope around the loop, proven in the function or through its callers, with an error at the entry point that names the path; a scope that ends inside the loop is an error. The facts are per function and per entity type (`kills`, `defers`), so a free of a type the loop cannot visit needs nothing.
- Found on the way and fixed: a loop that freed its own entity skipped rows and visited stale ones, and creating an entity of a visited type inside a loop wrote through freed memory. A loop now never visits an entity created during it, finds its storage again after a pass that may have created one, and an aspect variable is rejected after such a creation.
- Not done: see `TODO.md`, "Left from step 3".

**Checked.** How aspect loops work today:

- `all place Place2D, motion Motion2D { }` is lowered to a loop over a generated table with one row per entity type that has those aspects. A row holds a pointer to that type's live count and a pointer to each matching aspect array.
- The loop body sees the aspects only. Nothing in a row leads back to the entity, so the body cannot `free` it or call it. An entity parameter cannot be combined with aspect parameters.
- Each entity type has its own `entities` array (of instance pointers), in the same slot order as its aspect arrays.

**The observation that matters:** the row is already per type. If the row also holds the type's `entities` array and a pointer to the type's vtable (or type record), an aspect loop can bind the owning entity as a fat reference `{ entities[i], row.vtable }` at no per-instance cost. That is exactly "assign vtable pointers once per type": they are assigned once per row when the table is set up.

Sketch, to be argued over:

```ez
all owner Entity, life Life
{
	if life.health <= 0 { free owner }
}
```

**Decided: the loop parameter is a trait binding.** After step A it cannot be the plain `Entity` base type, since a base-typed reference never frees a derived instance. A trait based on `Entity` (`trait Killable Entity`, step 2) is the parameter type, and its borrows may `free`. A trait based on `Object` may be a parameter too once step 4 puts aspects in objects, and then the body cannot `free`. `Entity` in the sketch above stands for such a trait.

**Decided: there is a built-in trait that every entity implements**, offering `free`, so "free the owner" needs no user trait. (It can be left out of the binary where unused, later.)

**Decided: a user trait filters.** With `all owner Killable, life Life`, only entity types that have `Life` and implement `Killable` are visited. The trait binding takes its vtable pointer from the type's vtable (a hidden global) once per type row; only the instance pointer changes in the inner loop.

**Decided: `Object` and `Entity` are the built-in traits, and the header types are renamed** `ObjectBase`, `EntityBase` and `MemoryBase` (and the `error` header in the same way). One UpperCase name then means "any entity" everywhere: `all owner Entity, life Life`, `trait Killable Entity`, `object Foo<T Object|Entity>`, `ref me.target Entity!`. They are what user code names as "the abstract interface to that thing"; the headers are rarely written (13 uses in today's `.z` sources). Not chosen: the category keyword as a type (`all owner entity`), which puts a lowercase word in a type position, and a library name such as `EntityRef`, which would be the same compiler feature under a second name.

**Decided: trait bindings are always fat.** No type id and no vtable pointer goes in the `Object` or `Entity` header. A weak trait reference (`ref me.target Killable!`) is three words. Compared with class-style vtables this is a direct pointer chase on assignment and call, costs nothing for types that never use a trait, and allows a trait to be added to an existing type.

**Question 3.3: what does a loop see when its body frees?** Inside a `free { }` scope there is no problem: `free` only marks, and the slot is removed when the scope drains, normally at the end of the frame. Outside one, `free` removes the slot at once by swap-remove: the last row moves into the current slot and the loop skips it.

Making every `all` loop a `free` scope is **rejected**: a scope ends the life of the borrows made in it, so common code such as `ref found Ship? = nil  all ship Ship { if cond { found = ship } }  if found { ... }` would stop compiling even where the whole frame is already inside a `free { }`.

**Decided: three cases, decided per loop at compile time.**

1. **The body cannot free an entity.** No scope is needed.
2. **The body frees only its own entity parameter, directly (`free owner`).** No scope is needed. After the `free`, the loop's parameters are dead on that path, like a moved binding: touching `owner` or an aspect parameter is an error. The loop then repeats the slot, since swap-remove put another row there (one comparison per row, only in loops of this kind). This is a local check and needs no call-tree facts.
3. **The body can free some other entity** (through a call, a weak reference, another binding). A free of another row of the same type can move the current row away under the body, so the frees must be deferred: the loop needs an enclosing `free { }` scope. Where the compiler proves one (in the function, or through the call tree, with the facts carried across `@API` boundaries as generated attributes), the loop is plain. Where it cannot, it is an error that asks for a written `free { }` and names the caller that is not inside one.

Why an error and not a silent scope in case 3: a scope ends the life of the borrows made in it. With a silent scope, the same function would accept or reject `found = ship` depending on who calls it, and nothing in its source would show why. With the error the scope is written, so the borrow rules are visible where they apply. Adding an unscoped caller still makes an error appear in the function with the loop; the message must name that caller.

Case 3 needs a fact per function, "may free an entity of type X", next to step A's "may free parameter N". Until it exists, any call from the body that is not proven free of it counts.

**Asked for: excluding an aspect.** `all p Place, m Motion, !Life { }` matches every type that has `Place` and `Motion` and does not have `Life`. `!T` names no binding. In the generated table it only removes rows, so it costs nothing in the loop. To settle in the plan: whether a loop may consist of exclusions and an entity or trait parameter only, and that the table lookup must treat `{Place, Motion}` and `{Place, Motion, !Life}` as different tables.

**Gotchas.**

- Step 4 puts aspects in `object` types. An object has an owner, so `free owner` from an aspect loop is not allowed for it. The loop parameter design must already say what it binds for a non-entity owner (nothing? a borrow that cannot be freed?). This is the main reason to design 3 and 4 together.
- The generated table is injected into the module of the loop ("TODO: inject into `Ez` module instead"). With a vtable pointer per row it also depends on each entity type's `impl`, so the module-dependency problems in `TODO.md` ("an `all` loop pulls every module that declares an entity into the build") get worse before they get better.
- An `all` loop inside an entity `init` can observe a half-built entity (unsupported, undocumented). With calls through a trait this becomes easier to hit.

## Step 4: `aspect` in `object` and `piece`, and the shared index (compiler part built)

**See `PLAN_PREFAB_DRAFT.md` (Philip's outline) and `PLAN_PREFAB.md` (analysis, roadblocks and questions).** The questions below were written before the draft; `PLAN_PREFAB.md` supersedes them where they overlap.

**Built on 2026-12-25, waiting for Philip's check.** The rules are in `ECS.md` ("Hosts and nodes", "ECS iteration") and `Types.md` ("Nodes"); the pages are `Types/Nodes.md` and `ECS/Prefabs.md`.

- **Nodes.** `var me.body { ... }` declares a node of an `entity`, `object` or `piece`, at any depth. Inside it `it` is the node and `me` the host; a function of a node receives the node and finds the host from it (the node is inline, so this is a constant offset). A node is only borrowed. It gets its defaults in the host's `init` before its first use, or runs an `init()` of its own.
- **The node is the unit of an `all` loop.** Each aspect field of each node has its own array in the host type, and a loop's table has one row per node that matches. `!Aspect` leaves out by node. An entity created during the loop is not visited by a later node's row either. Two aspects of one type in a node are an error.
- **Objects and named pieces with aspects are hosts.** They get their arrays, a hidden index and the same registration and swap-remove as an entity, only when they declare an aspect. An object host gives its rows back when dropped, or when its `init` fails. A piece host is built in a field of its host and never moves; every way to move or copy one is an error.
- **`def me.rightArm = me.body.chest.rightArm`** is a path name: the compiler writes the path out wherever the name is used. **`impl me.body.chest { ... }`** adds fields, nodes and functions to a node, from the type's body or from an `impl` of it, which is what a generated file needs.

**Found by the first Rain trial (`Examples/Planets`, 2026-12-25):** a node could not hold an aspect whose `init` takes arguments, such as `MeshInstance3D`, because a node only had defaults. Now such a field is left out of the node's defaults and the host's `init` assigns it, checked like a field of the host itself.

**Not built, and why:**

- **The parent parameter, data form: built 2026-12-25.** `all place Place, up parent Place { ... }` binds an aspect of the nearest node above, as a direct reference; `up parent Place?` also visits the nodes with nothing above and gives `nil` there. Each `up` parameter finds its own node. A table with an `up` column is not shared between loops.
- **The parent parameter, trait form: built 2026-12-25.** Data is reached directly (above). A trait after `up` (`up parent Jointed`) is for communication and is implemented by a *node*: `impl as Jointed` inside `var me.body { }`, with `it` as the node and `me` as the host. The root of a host is a node too, so `impl Player as Jointed` is the root's. A node type has a table for each trait it implements; the row of a loop holds the table and the offset of the node in an instance. Traits on aspects are not planned. Not built: a node as a trait binding outside a loop (`ask(player.arm)`), and the owner of step 3 as the case "the root node". Later, maybe: a `tuple` of aspects to say "these come from the same node above"; the loop compiled once per row so the trait call is direct.
- **Aspect requirements** (`PLAN_PREFAB.md` section 9): later, as `@needs(Aspect)`, when a Rain type needs it.
- **Dropping an object host or a piece host inside a loop over its rows: checked since 2026-12-25.** A `free { }` scope already held back the destruction of every heap instance, objects included, so a drop is treated as a free of the types the dropped value owns (`ECS.md`, "What a loop sees"). It is decided by type, without following values, so a local that is moved away still counts.
- **A trait of `Object` as the owner of a loop**, so a loop can bind an object host. Today a loop with an owner visits entities only.
- **A fallible `init` of a piece with aspects** is an error: the row it took cannot be given back yet.
- **Aspect storage is still a pointer per aspect field** in the instance (decided, section 3 of the prefab plan). The offset or stride layout, and edit-time work (sections 6, 8, 10, 11), are later.
- A generic host, an aspect field of a generic type, and a node in a generic type.

**Decided so far (details in `PLAN_PREFAB.md`):** the node (a host's root or one of its anonymous sub-structure fields) is the unit an `all` loop matches; aspect fields stay pointers in the host for now, with index-based schemes behind an attribute later and the language rules written for the weakest scheme; sub-structure is either an anonymous node that shares its host's rows or a named `piece` with its own storage and injected `index`; `object` and `entity` hosts differ in ownership only and share the `free { }` rule for loops; the editor builds before Play and writes only its own generated files; a parent parameter in `all` loops is the direction for hierarchies.

This is the step I understand least, and it is the main objective, so this section is mostly questions. What I took from the note:

- The `index` leaves the `Entity` header. The first type in an inheritance chain that declares an `aspect` field gets an injected `index` field. A type with no aspects has none.
- `object` types may declare `aspect` fields, and take part in aspect storage and `all` loops.
- A `piece` inside such an owner does not get an index of its own. It shares the owner's, and finds its aspect arrays through a per-type "index offset" table.
- Later, aspect fields stop being stored pointers and become getters and setters by index.
- The result is one index for a whole bundle of aspects, across pieces, that iteration (for example a transform hierarchy) can rely on.

**Checked.** Today an entity instance is a heap allocation of its own, holding a pointer per aspect field into the SoA arrays; swap-remove patches the moved entity's `index` and aspect pointers. `Types.md` already allows an `aspect` field in a `piece` used inside an `entity`, but `TODO.md` lists construction inside such a piece, an aspect field inherited from a base entity, and generic aspects as not covered.

**Questions.**

- **4.1 What is left of the difference between `entity` and an `object` with aspects?** Ownership (ECS-owned and explicit `free`, against single owner and automatic drop) is the obvious one. Is that all? If so, is `entity` still a category, or "an object the ECS owns"? This changes steps 2 and 3.
- **4.2 How does a `piece` find its owner's index?** A `ref` to a piece is a bare pointer to inline storage. Options: the piece stores a copy of the index (per instance, patched on every move); a borrow of an aspect-holding piece is fat (`{ piece pointer, index, table }`), which the current rule "may only be borrowed on the stack" would allow; or piece functions that touch aspects are specialized per containing type. Which do you have in mind? I think the "offset LUT" implies the second or third.
- **4.3 What does the offset table map?** My reading: for a concrete owner type, each piece field path gets a block of aspect arrays, and the table gives the first array of that block. So `owner.arm.place` is `arrays[lut[arm] + place][index]`. Is that it, or is the offset applied to the *index* (one large shared array per aspect type, each owner type owning a range)? The second would allow one `all` loop over one contiguous array for all types, which is a different and bigger design.
- **4.4 The same piece type twice in one owner, or in an `Array<Piece, 4>`, or in a `List<Piece>`?** Fixed counts can get table entries; a growable collection of aspect-holding pieces cannot share one index. Banned?
- **4.5 Stable order.** If iteration is to rely on the index for a transform hierarchy (parents before children), swap-remove breaks the order on every `free`. Is the plan sorted storage, a separate hierarchy order array, or a per-type guarantee? This interacts with question 3.3.
- **4.6 Getters and setters by index.** With them, `ref place = ship.place` cannot be a stable pointer across a growth or a swap-remove of the arrays. Today's borrow checks for elements (`ElementBorrowAnalysis`) are per function and incomplete (`TODO.md`). Does a borrow of an aspect pin storage (no create or free of that type while it lives), or is it re-resolved from the index at each use?
- **4.7 Objects on the dead list.** A reused entity keeps its backing index today. With aspects in objects, does a dead object keep a row?

**Gotchas.**

- Fallible `init`: "the row is never published" must generalize from entities to objects and to pieces inside them.
- Weak references and `genID` should be unaffected, but the header layouts change, and `isValid` relies on `genID` being first.
- The Rain types this is for (`Node3D`, `Place3D`, `Motion3D`, `MeshInstance3D`) are the best test: I suggest the plan for this step starts from the prefab you want to be able to write in Rain, as Ez source, and works backwards.

## Step 5: threading (built)

**Built on 2026-12-27.** The rules are in `Ez.Design/Specification/Threads.md`; `PLAN_5.md` keeps the design and, in each part, a note on how what was built differs. Built: runtime state for each thread; `Task`, `Thread` and `Tasks`; `@shared` and `lock` with the three rules and the reach rule; what may move to another thread, with `@sends` and `@stays`; `send x` and the `send()` member; `all ... by`, whose body may read a plain global that nothing it reaches changes. Left: `TODO.md`, "Left from step 5", and the proposal for a `@shared` variable of more than plain data.

**Designed on 2026-12-27: see `PLAN_5.md`**, which replaces the sketch and the questions below. In short: `@shared` on a module `var` and a `lock` statement with three rules that make a deadlock between locks impossible to write; a thread runs an object through `trait Task` (`Thread<T Task>`, `Tasks<T Task>` in `Ez.Threads`), with no `thread` category; `Sendable` is answered by the compiler and `_send` is written where a value crosses. The first pass of step P comes before it.

**Checked.** Global runtime state today: `Ez__free_depth`, `Ez__lost_chain`, `Ez__lost_pool` and the pending error `Ez__fault` in `Ez.h`; each heap type's `_lost`, `_lost_depth` and `_dead` lists; the bump allocator's regions; every entity type's arrays and counts; the `all` tables; and the non-atomic share count of `Text`. `TODO.md` lists most of these under "Thread-local runtime state".

**Decided: isolated by default.** Each thread has its own heap: its own per-type lists, allocator state and `free { }` state, with no guard on any of them. Values cross between threads by transfer of an owner. Sharing is the marked exception, and `lock` exists for it. Plain globals stay allowed in a single-threaded program; what they mean with several threads is part of the design below. The flexible allocator may get a fully thread-local option later.

**Decided: manual threads and parallel `all` loops are planned together**, in one plan or two adjacent ones, with the manual form first. Parallel `all` loops are the payoff for Rain, but they should sit on a general mechanism and not be a special case with nothing under it.

**A sketch to argue over** (the least settled part of the agenda; nothing here is decided):

1. **Runtime state first.** Everything in the "Checked" list becomes per thread. Regions need the same lists split per region, so the two should share that work (see R.5 for why a thread's heap is not simply a region).
2. **Manual threads.** (Philip's leaning: a `thread` category, as the natural home of thread-local state, with plain globals staying a main-thread thing and some easy construct for thread-local globals, perhaps shaped like a generic module.) A thread is started with a function and owners moved into it (`in`), and joined for an owner moved out (`out`). In between, threads talk through a library channel that moves owners. Whether `thread` is a keyword, a category (`thread Worker { ... }` with a `ThreadBase` header, like the other categories) or a library type is open; a category would give the per-thread globals a natural home as its fields.
3. **What may cross.** A built-in constraint name in the style of `Zeroable`, say `Sendable`, answered by the compiler: an owner whose graph holds no `ref` and no weak reference to the outside. A weak reference never crosses (its `genID` check would race with a kill on the other thread). A `Text` crosses as a literal or as a buffer held alone; a shared buffer is unshared at the boundary, because its count is not atomic.
4. **Globals.** A global belongs to the thread that runs the entry point. Code reachable from another thread's entry function that touches a plain global is an error, found by the same call-tree facts that step A and step 3 introduce. A global marked as shared may be touched from any thread, inside `lock` only.
5. **Parallel `all`.** A loop marked parallel splits its rows among workers that borrow the storage for the length of the loop. The body must be a loop of case 1 or case 3 of step 3 (frees are deferred, into a list per worker that is merged at the join), may write only the aspects it names as parameters, and may read others only where no parallel body writes them. `const` on a parameter marks a read. Those are checks on facts the compiler mostly has by then.

**Questions, for when this is planned.**

- **5.3 What does `lock { }` lock?** One lock per shared global, a named lock, or the globals the block touches?
- **5.4 What is a thread in the language**: keyword, category or library type (point 2)?
- **5.5 Errors.** Where does a `fault` that leaves a thread's entry function go? The obvious answer is "to whoever joins it".

**Gotchas.**

- Thread-local storage in C needs C11 `_Thread_local` or a compiler extension, and the build has a `Standard` setting that allows C90 and C99. The target profile of step P should carry this.
- A freed object goes to the dead list of the thread that freed it, so memory migrates between threads under the per-type freelists. Fine with a design, a slow leak without one.
- SDL and the GPU API have main-thread rules that Rain must respect regardless of what Ez allows.
- The ECS storage layout of step 4 decides what parallel iteration can do. This is why the model (5.1, 5.2) should be picked before step 4 is frozen, even though the implementation comes after.

## Step G (new): generic modules

**Built 2026-12-26** with approach A of `PLAN_G.md`: one ordinary module for each distinct list of arguments. Rules in `Specification/Modules.md`, "Module aliases" and "Generic modules". What is left is in `TODO.md`, "Left from step G".

**Asked for.** A module with type parameters, and an alias that binds them:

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

Each binding has its own globals (`Meshes.list` and `Images.list` are two lists) and its own functions. Not a priority, but wanted before the design of Rain goes deep, since Rain's resource tables are this shape.

**Size: its own plan, medium.** It is close to something that exists: the members of a generic type are already specialized per owner (`UsedGenerics`), and a type can hold type-level globals and functions. A generic module is that without the instance. I have not read how far the specialization code assumes its owner is a type, so the estimate is from the shape of the code, not from a trial. What is new or at risk:

- **Globals per binding**: storage, initializers, and finalization at exit, once per binding. **Checked**: nothing like it exists yet. A type-level global in a generic type (`struct Pair<A, B> { var hits Int }`) is emitted under one name for all specializations and is not declared, so using it fails in the C compiler.
- **Types declared inside** a generic module. `TODO.md` has a bug of this family: a generic type nested in a generic type is emitted once per outer specialization and redefines its C functions.
- **The alias form** `module Name = Path<Args>`. A plain alias (`module M = Some.Long.Path`) falls out of it.
- **Module loading**: modules are files and folders, found by name, with records in the cache. A generic module and its aliases must fit the "which modules does a build load" rules.

**Questions.**

- **G.1 (decided) Two aliases with the same arguments** (`module A = Resources<Mesh>`, `module B = Resources<Mesh>`) are one module with two names, and share their globals. **Checked** that generic types already behave this way: `struct One = Pair<Int, Int>` and `struct Two = Pair<Int, Int>` are one C struct, values assign between them without conversion, and `Aliases.md` says an alias "is the same type as its target". The specification says only that an alias "names a type"; add the sentence that two aliases of one target are the same type.
- **G.2 (decided) Use without an alias**: `Resources<Mesh>.bind(name)` is allowed. An alias is only a name for it, as with type aliases, and the rules follow those of type aliases as closely as possible.
- **G.3 (decided) Blocks only.** A generic module is a `module Name<T> { }` block. A file-level module cannot be generic: the parameters cannot go in a file name, and there will be no special file header for them.
- **G.4 Constraints.** `Resources<T>` wants to say what `T` must offer. That is the static form of `trait`, so this step comes after it.

**Notes on the example itself.** `bind(name)` looks an item up by name, which wants a map, and the library has none yet (it needs hashing and equality on a type parameter: the static form of `trait` again). `RefCount<T>` owns a `Mesh` and hands out weak references to it, which works with `Mesh` as an `object`.

**Place in the order.** After the static form of `trait`, before Rain. It does not depend on steps 3 to 5 and they do not depend on it, except that its globals join the list of state that threading must place.

## Step R: regions (set aside)

**Set aside (Philip, 2026-12-26).** "I have no clear plans for it, and I would rather keep the core features small and clean until we've built more with what we have now." It is off the agenda and nothing below is planned. The sketch stays as a record for when it is revisited.

**Asked for.** `region` and `object Thing in Region`: a named arena that types allocate from. Not critical for the core of Rain; a neat alternative to lifetime variables in application code. Probably after Rain's core, possibly before.

**Checked.** What exists is two bullets in `Memory.md` ("Regions (planned)") and a line in the keyword index. There is no example code and no note in `TODO.md`:

- A `region` declaration defines a named arena with its own fixed and flexible allocators. Regions can nest, and a type declares its region with `in RegionName`.
- Raw pointers may refer within a region or outward to an enclosing one. Inward references are rejected, so an enclosing region cannot keep a pointer into a child that may be released first. Weak references within a region still support freelist recycling.

**The sketch (from Philip, 2026-12-24).** Not a specification; the intent to plan from.

```ez
region World {
	var state Int
	region Gameplay { ... }
	region BossFight { ... }
}

struct Item in World    # or `@in(World)`
{
	ref other Item      # A direct reference is safe: same region.
	init(other Item) { ... }
}

object Enemy in BossFight
{
	ref item Item       # Also direct: `Item` is in a region above.
	ref other Enemy!    # Ordinary genID weak references work inside a region arena.
	init(item Item) { ... }
	func me.jump() { ... }
}

object Problems in World
{
	ref item Item       # Works.
	ref enemy Enemy!    # ERROR: cannot reference into a lower region.
	fini() { ... }      # ERROR: a region type has no `fini`.
}

init main() {
	ref item = Item()
	ref enemy = Enemy(item)
	enemy.jump()         # Works.
	free World.Gameplay  # Resets that arena: everything in it is gone at once.
	enemy.jump()         # Still works: `Enemy` is not in `Gameplay`.
	free World           # Resets the arena and every region inside it.
	enemy.jump()         # Compile error: used after `free World`.
}
```

**What the sketch settles.**

- A region is a named, static arena, declared once, and regions nest by declaration. A type is bound to one region at its declaration. There are no region instances.
- `free Region` resets the arena and every region inside it, without running anything per instance. A region type therefore cannot declare a `fini`.
- References point within a region or outward to an enclosing one, never inward. Inside those limits a plain `ref` field is safe with no generation check, which is the point: the raw, zero-cost references that lifetime variables buy in Rust, from the same "released all at once" idea.
- An instance is not owned by a binding. It is made and then referenced (`ref item = Item()`), like an entity.
- Priority is low: Ez already pools objects and has `free { }`. This is an optimization for user code.

**Questions, for when this is planned.**

- **R.1 A `struct` in a region.** A `struct` is a copied value with no `ref` fields today. `struct Item in World` is created once in the arena and reached by reference, and holds `ref` fields. Is `in Region` then a storage mode that any category takes on, or is a region `struct` really its own kind of type?
- **R.2 Use after `free Region`.** The compile error in the sketch is visible inside one function. A `ref` held by a caller while a callee frees the region needs a call-tree fact, "may free region X", of the same family as step A's.
- **R.3 Freeing one instance.** May `free enemy` release a single region instance to the type's dead list, as `Memory.md` suggests ("weak references within a region will still support freelist recycling"), or is a region reset the only release?
- **R.4 Owners.** May a region type have `var` fields that own ordinary heap instances? With no `fini` and no per-instance work on reset, those would leak, so presumably not.
- **R.5 Threads.** The idea that a thread's heap is "a region owned by a thread" (step 5) does not fit as it stands: these regions are static and have no instances. The two still share the work of splitting the per-type lists, and should be planned with that in view.

**Place in the order.** After threading's runtime-state design. Its own plan. Not needed for Rain's core.

## Step P (new): platforms and targets

**The plan for this step is `PLAN_P.md`** (written 2026-12-26). It keeps the five items below and adds what a program needs to differ per platform: options, `[Section.Option]`, claimed files (`Claims = ...`), `$Name` from `[Defs]`, and the outline of a minimal `$if`/`$else`/`$end` that is reserved and not built. It also changes item 4: the probe measures sizes, alignments and the C environment and prints the target profile; it does not measure how structs are returned, because that rule is a speed choice and never a correctness one.

**Decided: the five items below are the content of this step.**

**Asked for.** Ez has been developed and tested on one machine (Windows 11, x64). A Linux run was done before the IR backend and needed configuration changes that are still uncommitted and undocumented. A network tool ("AgentSSH") will give agents remote control of a range of hardware (x64, ARM64, 32-bit RISC-V and others) and systems (Windows versions, Linux distributions, macOS). The aim is to test and extend OS support and backend performance, and in particular to check the calling-convention size assumptions against the truth on each architecture. Higher priority than the language server and the port.

**Checked.**

- `CallingConventions.md`: the register-return rule is "exactly 1, 2, 4 or 8 bytes" for Windows x64, is hard-coded, and "unverified targets use the Windows rule". `[Result]` applies only to payloads of 4 bytes or less for the same reason. `TODO.md` already asks to move the rule into a target profile "when a second target is verified".
- The test runners were Windows batch files and PowerShell scripts. **Built 2026-12-26:** `ez suite` replaces them on every system (`Ez.Tests/README.md`).

**What the step contains, as I see it.**

1. Commit and document the Linux configuration changes.
2. A test runner that works everywhere: the suite as a driver command (`ez test-all`, or the like) in place of batch files, so one command runs on every machine the tool reaches.
3. A **target profile** in the compiler: pointer size, the register-return rule, alignment rules, the C compiler driver and its link arguments. The hard-coded Windows rule moves into it.
4. A **probe program per target**: generated C that asks the target's own compiler how a struct of each size and shape is returned and passed, and prints the answer. The profile is then written from measurements and not from reading ABI documents, and the same probe is the regression test.
5. Benchmarks per target for the choices the profile makes (`TODO.md`, "Phase 6 tuning").

**Gotchas.**

- **32-bit targets.** `Count` is `C.Size`, `genID` is pointer-sized, the entity `index` is `UInt32`, and the header layouts assume 64-bit pointers in places nobody has had to look at. Expect a first pass of plain bugs before any tuning.
- **Returning in registers is not only about size.** On the System V x64 and ARM64 conventions it depends on the field types too (floating-point fields, two-register returns up to 16 bytes). The profile needs a rule per shape, which is another reason to measure.
- **Thread-local storage and atomics** differ per compiler and C standard, so this step should come before threading (step 5), or at least its profile should.
- The remote tool is not connected to this project yet, and running on other people's hardware needs its rules stated (what may be installed, what may be left behind).

**Place in the order.** Independent of steps 1 to 4. Items 1 and 2 can be done at any time. The profile and the probes should precede threading and any second backend.

**Added 2026-12-24: platform sections in configuration files.** What the Linux changes on Philip's machine come down to is an operating system, and then an architecture, as optional parts of the `[C]` section header. There are three levels, and they add up:

```ini
[C]                # Every platform.
LibraryNames = SDL3

[C.Linux]          # Linux, any architecture.
IncludePaths = "/usr/include/SDL3/"
LibraryExtras = -lc -lm

[C.Linux.X64]      # Linux, x86_64.
LibraryPaths = "/usr/lib64/"

[C.Windows]        # Windows, any architecture.
LibraryExtras = -mwindows, -mconsole

[C.Windows.X64]    # Windows, x86_64.
IncludePaths = "C:\MSYS64\ucrt64\include"
LibraryPaths = "C:\MSYS64\ucrt64\lib"

[C.Windows.ARM64]  # Windows, ARM64.
...
```

This becomes a standard of the configuration reader and the builder, and the names come from the target profile of this step. To settle in this step's plan: the lists of system and architecture names and whether they are matched without regard to case, and how the levels combine for list keys.

**Decided: a key given twice is a compile error.** The same key in two sections that both apply to the target (for example `LibraryExtras` in `[C]` and in `[C.Linux]`) collides; nothing is merged or overridden silently. So each key lives at exactly one level for a given target.

## Step B (new): more backends, and shaders

**Asked for.** LLVM, and GLSL/HLSL (or SPIR-V through LLVM), before heavy Rain development, so shaders are written in Ez and the feature grows with the engine. Two ideas for how a shader is declared: a new `shader` keyword for a "shader region", or module inheritance (a copy of globals and functions) with a base `module Shader @GPU` and the rule that a `module Effect Ez.Shader` is compiled by the GPU backend and limited in what it may contain (`struct`, `func vert()`, `func frag()`, ...).

**Checked.** `TODO.md` already carries "Shader backend (GLSL/HLSL) on the IR, with a target profile that rejects pointers, recursion, labelled breaks and fallible functions", and plans to rename `@extern(...)` to `@C(...)` to leave room for `@GLSL(...)` and `@HLSL(...)`. Rain loads SPIR-V files today and builds its shaders with a separate script.

**Decided: two steps, and only the shader backend comes before Rain.**

- **Shaders** are a text backend like C: IR to GLSL or HLSL source, compiled by the existing shader compilers.
- **LLVM is the last item of the whole agenda**, after Rain and after the port. It is an end goal: direct control, and compiling without an external C compiler. The C backend is always maintained as the portable target. Whether LLVM can also produce SPIR-V for shaders is unverified and is checked then; shaders do not wait for it.

**Decided: `module Effect @GPU`**, a module attribute and an ordinary library module for the built-ins. Still open: a first-class `shader Effect { }` keyword as sugar for exactly this (the attribute plus the `using`), to be weighed when the step is planned.

```ez
module Effect @GPU
{
	using Ez.Shader          # Built-ins: samplers, outputs, declared with @GLSL / @HLSL names.

	struct VertIn { var me.position Vec3D  var me.color Vec4D }

	func vert(in VertIn) VertOut { ... }
	func frag(in VertOut) Vec4D { ... }
}
```

- `@GPU` on a module selects the shader backend for its contents and applies the profile (no pointers, recursion, heap types or fallible functions).
- The built-ins live in a library module that is `using`-ed, declared the way C functions are declared today, with per-backend names. No copy of globals and functions is needed, so no module inheritance.
- The real requirement is the reverse direction: a `struct` and a function declared *outside* (the vertex layout, `Vec3D`, `Mat4x4` and their operators) must be usable inside. So the shader backend compiles whatever the entry functions reach, and reports what does not fit the profile at the point of use.

**Decided: module inheritance is deferred.** It is wanted for completeness and may be useful together with generic modules, but nothing planned needs it. It is its own feature when a need appears.

**Questions, for when this is planned.**

- **B.3** One source language out (HLSL or GLSL) and existing tools for the rest, or both from the start?
- **B.4** Does a shader module produce files at build time, or data the program embeds? Rain's resource loading depends on it.
- **B.5** `shader` keyword or attribute only (see above).

**Place in the order.** The shader backend is independent of steps 2 to 5 and can come before Rain as asked. It needs attributes on modules and the `@C` rename first.

**Added 2026-12-24: type mappings per backend.** `@extern` probably becomes `@C` (listed in `TODO.md`), so that `@GLSL(...)` and `@HLSL(...)` can each give their own mapping: `Vec3D` lowers directly to `vec3` in GLSL and `float3` in HLSL, and stays an ordinary Ez struct in the C backend (it is *not* an extern there). So the attribute is per backend, and a type may carry a mapping for one backend and none for another. Not fully settled; to decide in the shader backend's plan.

**Added 2026-12-25: the target, and rebuilds.**

- **Target objective: the Rain examples.** Their shaders are small and working, so the step is done when they are replaced by Ez versions, in whatever shape the questions above settle on, and the examples look the same.
- **Later, not in the first pass: rebuild a shader only when the shader itself changes.** Shader compilation is heavy, and a `.z` file that holds a shader also changes for other reasons. So the build compares what the shader backend generated (the GLSL or HLSL text) with the last build, and runs the shader compiler only when that differs, not whenever the `.z` file is newer. The first pass rebuilds like normal code; this comes once everything works.

## Step 6: language server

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

## Afterwards: Rain, then the port

Not planned here, but three things from the steps above bear on the port and are cheaper to see now:

- **No downcast.** See the last gotcha of step 2. The port needs an answer to "is this node a `FuncDefine`".
- **No map type.** The library has `List`, `Many`, `Some`, `Array`, `Cache`, `Chain` and `Stack`, and no dictionary. The compiler uses them throughout. A map needs hashing and equality on a type parameter, which is the static form of `trait`.
- **Exceptions.** The compiler reports errors by throwing. In Ez that is `fault`, which fits, but L2's "continue after an error" should be designed so it ports.

## Found along the way

Compiler behavior that differs from intent, found while checking the steps. Each is small and can be fixed in the step named.

- **`ref x = someWeakRef` infers `T!`, not `T`.** **Checked**: after `if !me.item { return 0 }`, `ref x = me.item` followed by `x.n` fails with "Check this `weak` reference against `nil` before dereferencing it", so `x` carries the `!` (and a `genID` on the stack). `ref x Item = me.item` with the type written works. Rain has the same case marked as a bug (`Rain-Mesh.z`, `MeshInstance3D.drawTo`). Intended: the inferred type is the bare `T`, a plain borrow, and binding it requires the weak reference to be checked first; `ref x! = ...` is the later opt-in for a weak local. Fix with step 1b, since Rain works around it.
- **`var x Piece?`**: the specification allows it and the compiler rejects it (step 1b).
- **`T()` on a type without an `init`** was an internal error. Done in step 1a: such a type gets an injected `init()`, and a call no `init` takes lists the constructors.

## Small language features to place (added 2026-12-24)

**Checked:** none of the three exists today. `continue` is a reserved word that fails to parse, a `match` has no default case, and a function cannot be used as a value (`var f = add` fails with "Can't find name token").

- **`continue`** (built 2026-12-26; rule in `ControlFlow.md`). Important for loops. Small: it is `break` with another target, and it runs the same scope-exit cleanup. In an `all` loop and an iterator loop it moves to the next item. **Proposed place:** right after step 1a, with the next item.
- **A `match` default case** (built 2026-12-26 as `else { }`, the last branch inside the braces; rule in `ControlFlow.md`). Candidates from Philip: `else` as the last case inside the braces (`match x { 1 { ... } else { ... } }`), `_` as a case, or `else` after the closing brace. I lean to `else` inside the braces: `else` already means "otherwise" after `if`, and a case list that ends with it reads like an `if` chain. Decide together with "must an `enum` match cover every value" (`TODO.md`), since a default is what makes a complete match optional. Small.
- **Function values** (function pointers). Philip's off-the-cuff shape: a named function type (`func Delegate(x Int) Int`) and a binding of it (`var f Delegate`). Not small: it needs a type form, what a value may capture (nothing at first, or a function plus a `me`?), how effects (`fail`, `fault`) are part of the type (`TODO.md` says effectful functions cannot be used through function values until effects are declared), and the "may free" assumption of step A. A function value is close to a trait with one function, so **proposed place:** designed inside the step 2 document, implemented after the static form of traits.

## Entry point and named initializers (added 2026-12-25, from Philip)

- **`init main()` is the entry point (built 2026-12-25).** It replaced the module-level `init()`, which is now an error that names the new form. Reasons: the bare `init()` blended in with the `init()` of types; a module-level `init` may be wanted for general module setup once modules are generic or inherit (step G); a name is familiar to people from other languages; and an agent finds the entry point by searching for `init main`. Only `main` is accepted. Not built, and not requested: several named entries the driver selects, as in `ez run Foo` and `ez run Foo.debug`. Open for step G: whether a module-level `init()` without a name comes back as module setup.
- **A named initializer with and without arguments under one name**: `init left = Vec3D(-1, 0, 0)` and `init left(length Num) { ... }`, so that `Vec3D.left` and `Vec3D.left(8)` both read well. Not allowed today as far as is known; to check for holes when built (a name followed by `(` is the call, a bare name is the value; a future function value must not make `Vec3D.left` ambiguous). An API convenience, to place with the Rain work.

## Math type names (added 2026-12-24)

**Done on 2026-12-26**, with phase B1 of `PLAN_B.md`: `Vec2`, `Vec3`, `Vec4`, `Mat2`, `Mat3`, `Mat4`, and their files in `Ez.Library/Ez`. The generic forms behind them keep their names (`V3D<T>`, `M4x4<T>`), as do `Norm3D`, `Point3D` and the rest. The website repository still shows the old names.

**Decided, not a priority.** The math primitives take the GLSL and Godot names in Ez's UpperCase form: `Vec2`, `Vec3`, `Mat4` and so on, in place of `Vec2D`, `Vec3D`, `Mat4x4`. Only the math primitives: `Node3D` and the like keep their names. The types are aliases, so the change itself is small, but the names run through the examples and the design documents, so it is its own phase, followed by a visual check of the Rain examples by Philip. Best done before Rain makes heavy use of them, and it pairs with the per-backend type mappings of step B.

## Missing from the agenda

Items I would add, or at least place, since they are prerequisites or will interrupt the steps above:

- **Settle the open Review notes that touch steps 2 to 4** before those plans are written: one category per inheritance chain (A.4), redeclaring a base function, whether `union` needs `@unsafe`, and the `me` rule for an `@unsafe` `init`.
- **Per-function summaries.** Step A needs "may free parameter N". `TODO.md` needs "result borrows parameter N" and "stores parameter N" for the borrow escapes (a `tuple` with a `ref` field leaving its function, escapes from `free { }` through a callee, a returned borrow of an inline field). Getters and setters by index (4.6) and fat trait references (2.1) add new borrow shapes. One mechanism, built in step A, should serve all of them.
- **Where specializations and generated tables are emitted** (`TODO.md`, "Module loading, later steps"). Vtables, `all` tables with vtable pointers, and prefab tables all add program-wide generated data. A rule for where it lives should come before the third kind is added.
- **Diagnostics quality** in general (the "Can't find name token" family). Every step above adds rules whose errors people must be able to read, and step A depends on it (A.3).

## Where things stand (2026-12-27)

**The planned first-class language features are built**: steps 1a, 1b, A, 2, 3, 4, G, B (GLSL) and 5. What follows is building the Ez library and Rain with them, and fixing what that turns up.

Next, in Philip's order: an optimisation step whose goal post is a threaded ray tracing benchmark against Rust, C++ and C# (`TODO.md`, "For the optimisation step after step 5"); then Rain.

Still open as steps:

- **Step P, first pass on other systems**: set aside until the test machines are free. The probe, the suite and `Ez.Examples` on Linux and macOS, without Rain's Animation, Astroids and Physics, and without Rain at all on macOS.
- **Step B, second pass**: HLSL and Metal shaders. LLVM is last.
- **Step 6**: editor diagnostics and the language server, which need the compiler to report more than its first error and to keep no static state.
- **The port** of the compiler to Ez, which needs a map type and an answer to "is this node a `FuncDefine`".

Language features that are designed or named and not built: `@may(fail)` on trait and C functions, function values, `is`, `@needs(Aspect)`, the `$Name` and `$if` preprocessor, named initializers with and without arguments, channels, and a trait kept out of the table. Each is in `TODO.md`.

## Questions to go through next

Settled so far: steps 1a, 1b, A, 3 and P in full; step 2 except the deferred "what is it" question; steps G, B, 5, 6 and R in direction, each with questions kept for its own plan.

Open now:

1. **Step 4**, prefabs, starting from a prefab written as Ez source (4.1 to 4.7).

# Plan A: no destruction through a base type

The individual plan for step A of `PLAN_ALL.md`. The decisions are there ("Step A: no destruction through a base type"); this file turns them into stages and records what the compiler does today. It is deleted when the step is done and its rules are in the specification.

## What this step resolves in `TODO.md`

- **Step A, the base-free hole.** Freeing a derived instance through a base type; mixed-category chains; redeclared base functions.
- **Step A, per-function facts.** Four holes that all need "what does this function do with its parameter": a `tuple` with a `ref` field that carries a borrow of a local out of its function, `free { }` escape checks that stop at the function boundary, a function that returns a borrow of an inline field, and the element-borrow check that does not see growth inside a callee.

## What the compiler does today

Probed on 2026-12-25, each with a small program.

| Program | `ez check` | Built and run |
|---|---|---|
| `func kill(animal Animal) { free animal }` called with a `Dog` (`entity Dog Animal`) | passes | crashes (access violation) |
| `ref found Node = me.target  free found`, where `me.target` is a `Node!` that holds a `Leaf` | passes | crashes (access violation) |
| `func hold(in base Base) { free base }` called with `Derived()` | passes | `Derived`'s `fini` never runs |
| `var kept Base = Derived()` | passes | `Derived`'s `fini` never runs |
| `struct Tag Node` with `object Node` | passes | builds and runs; every copy duplicates the object header |
| `object Thing Actor` with `entity Actor` | passes | fails in the C compiler |
| `Derived` declares `func me.name()` that `Base` has too | passes | `derived.name()` calls the derived one, `ask(base Base)` calls the base one |

Also found:

- `free me.target` on a weak field is already an error ("`free` cannot be used on weak `!` bindings"). The stored-reference hole is reached through a local: `ref found Node = me.target`.
- An `all` loop over an entity type visits exactly that type, not its derived types (`AllAction.findMatchingEntityTypes`), so `all node Node { free node }` is safe as it is.
- The ownership analysis already keeps one record per function (`TakeAction.FunctionFlow`) and solves it over the calls to a fixed point. It holds one coarse fact, `mayDestroy` ("this function may destroy something"). Step A adds facts per parameter to this record; it does not need a new pass.
- Inheritance in today's sources outside the tests: `error Problem Error`, three entity chains in Rain (`Camera3D Node3D`, `Movable3D Node3D`, `OrbitCamera Camera3D`), and the object chains of the two OOP examples. 21 test files declare a derived type.

## The rules

1. **One category per chain.** A base has the category of the derived type. The one exception is a `tuple` with a `piece` base. Every other mix is an error at the derived type.
2. **A base function is not redeclared.** A derived type that declares a function with the name and parameters of a base function is an error, until step 2 decides what it means. (See question 1: `Ez.Examples/OOP` does this today.)
3. **`object`, `error`: no owning upcast.** A derived value cannot be given to an owner of a base type: an `in` parameter, an `out` return, a `var` local, field or global, or an item of a collection of the base type. Borrowing upcasts stay free.
4. **`entity`: no upcast into a parameter that is freed.** A derived entity cannot be passed to a base-typed parameter (or be the `me` of a base function) that the function may `free`, directly or through the calls it makes. The error is at the upcast and names the chain: "`kill` frees `animal` (line 13), and a `Dog` passed as an `Animal` would be destroyed as an `Animal`".
5. **Calls the fact cannot see.** A function value, a C callback and a trait call assume that a base-typed parameter is freed.
6. **`entity`: no `free` of a stored base reference.** `free x` is allowed when the exact type of `x` is known: its type has no derived type, or `x` is a parameter or `me` (rule 4 covers the callers), an `all` loop variable, or a local that owns a value built in this function. Otherwise (`x` came from a field, a global or a call result) it is an error when the type has derived types. (See question 2 for where this error is reported.)

## Work, in order

Each stage ends with the suite green and a local commit, and Rain is rebuilt after any stage that changes what compiles.

### Stage 0: one category per chain, and no redeclared base function (done)

- Rule 1 in `TypeDefine.resolveStructure`, rule 2 in `TypeDefine.validateBaseFunctions`. A function of the same name with other parameters is an overload and stays legal.
- Nothing in the tests, Rain or the documentation broke. `Ez.Examples/OOP/Animals.z` did (question 1, decided: an error): `Person.greet` is now `Person.introduce`, which calls the inherited `greet`.
- Tests: `Fail/BaseCategoryStruct`, `Fail/BaseCategoryObject`, `Fail/BaseCategoryError`, `Fail/BaseFunctionRedeclared`, `Pass/Types/BaseOverload.z`. Spec: `Types.md`, "Inheritance"; the Review note is gone.

### Stage 1: `object` and `error` owning upcasts (done)

- Rule 3 in `TakeAction.rejectOwningUpcast`, at a `var` with a value, an assignment, a `return`, and the arguments of `in` parameters (with the receiver's type arguments applied, so `List<Base>.add(Derived())` is caught).
- Measured first: the rule rejects nothing in the tests, Rain, the libs or the examples.
- Tests: `Fail/UpcastOwnerLocal`, `UpcastOwnerArgument`, `UpcastOwnerReturn`, `UpcastOwnerField`, `UpcastOwnerItem`, and `Pass/Ownership/UpcastBorrow.z`. Spec: `Types.md`, "Inheritance".
- An `error` with a base is covered by the same rule. A typed `!!` handler matches the exact type and the entry point destroys by kind, so `fault Missing(...)` is unaffected.

### Stage 2: per-parameter facts, and the entity rule (done)

- New `BaseFreeAnalysis.cs`. The ownership analysis reports each `free` and each call to it (`recordFree`, `recordCall`); it keeps "may free parameter N / `me`" per function with the cause, solves the facts over the calls, and checks every call that passes a derived entity as its base (`finish`, run at the end of `TakeAction.finishFunctionFlow`).
- Rule 5 covers `@extern` functions without a body. Function values and trait calls do not exist yet; they join when they do.
- The message names the chain: "`Dog` cannot be passed as its base `Animal` here: `retire` passes `animal` to `remove` (line 18), `remove` frees `animal` (line 13), so the entity would be destroyed as `Animal`, not as `Dog`".
- Rejects nothing in the tests, Rain, the libs or the examples.
- Tests: `Fail/EntityBaseFree`, `EntityBaseFreeChain`, `EntityBaseFreeMe`, `EntityBaseFreeInherited`, and `Pass/Lifetime/EntityBaseUse.z`. Spec: `Types.md`, "Inheritance".
- **Found:** an unqualified call to an inherited function inside a derived entity (`legCount()` in place of `me.legCount()`) passes `ez check` and fails in lowering with "receiver mismatch". Added to `TODO.md`.

### Stage 3: stored references (done)

- Rule 6 in `BaseFreeAnalysis` (`hasExactType`, `StoredFree`). Whether a type has derived types is decided in `finish`, with every module loaded.
- Reported at the `free`, naming a derived type (question 2, as recommended; easy to move if Philip prefers the derived type's declaration): "`found` may refer to a `Leaf` (line 7), which this `free` would destroy as `Node`".
- An `all` loop variable is marked (`VarDefine.isAllBinding`) and has an exact type.
- Rejects nothing in the tests, Rain, the libs or the examples.
- Tests: `Fail/EntityStoredFree`, `Pass/Lifetime/EntityStoredFree.z`. Spec: `Types.md`, "Inheritance".

### Stage 4: the other per-function facts (done)

Four facts, each solved over the calls like the "may free" fact of Stage 2, each in its own commit:

- **"May move the items of" a path below `me` or a parameter** (`ElementBorrowAnalysis`): the item-borrow check sees growth inside a called function, for a collection passed as an argument and for one held in a field of the receiver. Tests: `Fail/ItemBorrowGrowCallee`, `Fail/ItemBorrowGrowField`, `Pass/Ownership/ItemBorrowCallee.z`. Spec: `Bindings.md`.
- **"May assign a `ref` field of" `me` or a parameter** (`BorrowStoreAnalysis`): inside a `free { }` scope such a parameter takes only a `var` local of the scope. Tests: `Fail/FreeScopeStoreCallee`, `Pass/Lifetime/FreeScopeStoreCallee.z`. Spec: `Ownership.md`.
- **"The result may borrow" `me` or a parameter** (`BorrowReturnAnalysis`): a borrow of a local, or of an `in` parameter, cannot leave through a call, a `ref` local or a `tuple` with a `ref` field. Tests: `Fail/ReturnBorrowTuple`, `ReturnBorrowCall`, `ReturnBorrowWrapped`, `ReturnBorrowOwned`, `Pass/Ownership/ReturnBorrow.z`. Spec: `Bindings.md`.
- **"The result is a part of" these fields** (`AccessAnalysis`): a write through a function's borrowed result is a write of the field it is a part of, under the field access rules. Tests: `Fail/FieldWriteResultBorrow`, `FieldWriteResultRef`, `FieldWriteResultCall`, `Pass/Modules/ResultBorrow.z`. Spec: `Modules.md`.
- None of the four rejects anything in the tests, Rain, the libraries or the examples.
- Left in `TODO.md`: the item-borrow check for a `ref` from `first()`, `last()`, a loop variable or a field, and for a collection reached through a global or a stored reference.

### After the last stage

- Remove the two step A entries from `TODO.md`, mark the step done in `PLAN_ALL.md`, delete this file.

## Gotchas

- **Generic code.** `List<Animal>.add(Person(...))` is an owning upcast through a type argument; rule 3 has to look at the bound type.
- **`error` chains.** `error Problem Error` derives from the header type, which is not a user base; rule 3 does not apply to header types, and a `fault` handler that catches by base kind is the designed use.
- **`me` in a base function.** `func me.die() { free me }` on `Animal` is fine for an `Animal` and an error when called on a `Dog`. The error is at the call, not at the function.
- **Whole program.** Whether a type "has derived types" depends on every module that is loaded. A library function that frees a stored `Node` is valid until some program derives from `Node`.

## Questions

1. **Redeclared functions and the OOP example.** **Decided (2026-12-25): an error**, and the example uses another name.
2. **Where rule 6 is reported.** **Decided (2026-12-25): at the `free`.** The `free` is in the base type's module and the derived type may be in another. **Recommended:** report at the `free`, and name a derived type: "`found` may be a `Leaf` (line 2 in 'Game.z'), which would be destroyed as a `Node`".
3. **Stage 4 in this step, or its own step?** **Decided (2026-12-25): in this step.** The three other facts close real holes but are not about base types. **Recommended:** keep them here as Stage 4, since the mechanism is fresh, and review after Stage 3 whether to continue or go on to step 2.

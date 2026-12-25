# PLAN_2: `trait` (work in progress)

The individual plan for step 2 of `PLAN_ALL.md`. The decisions are in `PLAN_ALL.md`, "Step 2: `trait`", and are not argued again here. This file says what the compiler does today, what the rules become, the order of the work, and what is still open.

## What this step resolves in `TODO.md`

- **Step 2, `trait`.** What a trait value holds; `remove(item)` and `contains(item)` on collections; the `Zeroable` constraint for `Array<Item, count>`; effect declarations for traits.
- **`Types.md` still carries the Review note on `trait`.** Rewritten in this step.
- **With step 2: function values.** Not in this plan (question 7).

## What the compiler does today

Each line is a probe program run through `ez check`, and through the C build where it says so.

| Probe | Today |
|---|---|
| `trait Drawable { func me.draw() }` | Accepted. |
| `trait Drawable { func me.area() Num }` | Error: "Function can reach its end without returning a value". A trait function is parsed as an ordinary function with an empty body. |
| `trait Drawable { func me.draw() { IO.print("default") } }` | Accepted. Nothing says whether a trait function may have a body. |
| `impl Sprite as Drawable { ... }` | Parse error: "Expected an `impl` body: `as`". |
| `ref d Drawable = sprite` then `d.draw()` | `ez check` accepts it, with no `impl` anywhere. The C build fails: "Failed to write TypeDefine variables: No variables". |
| `var me.shown Drawable` as a field, given a `Sprite` | Same: accepted by `ez check`, fails in the C build. |
| `object Box<T Drawable>` | Parsed as two type parameters, `T` and `Drawable`. |
| `func identity(T, value T) T`, called `identity(Int, 42)` | Works: a bare UpperCase parameter is a type parameter, and the caller writes the type argument (`Bindings.md`, "`def`"). `identity(42)` does not resolve. |
| `func show(T Drawable, item T)` | Error: "Can't find name token - `T`". A type parameter cannot have a constraint. |
| `item.draw()` in `func show(T, item T)` | Error: "TypeName define has no Scope", as in a generic type. |
| `me.item.draw()` in `object Box<T>` | Error: "TypeName define has no Scope". A generic body is checked once, on the generic type, not per specialization. So a call on a `T` has nothing to resolve against: the constraint is what makes it possible. |
| `me.a == me.b` in `struct Pair<T>` | `ez check` accepts it for any `T`. `Pair<Int>` works. `Pair<Point>` (a `struct`) fails in the C compiler: "invalid operands to binary ==". |
| Operator overloads | Only `+`, `-`, `*`, `/` and the index operator. `==` cannot be declared for a type. |

So this step builds three things that do not exist: the `impl ... as` form, constraints (on generic types and on the type parameters functions already have), and trait bindings.

**Correction (2026-12-25):** the first version of this plan said there are no generic functions. There are; my probe used the constraint form, which is what fails. A function is generic in two ways today: a type parameter (`func identity(T, value T) T`, called `identity(Int, 42)`) and a `def` parameter (`func example(def x Int)`), which specializes on the literal supplied.

## The rules

From `PLAN_ALL.md`, in the words the specification will use. "(new)" marks what this plan adds.

**Declaring**

1. A `trait` holds function declarations without a body: `func me.draw()`, `func me.area() Num`. No fields, no `init`.
2. A trait function declares its effects (`fail`, `fault`) the way a function does, and every implementation must fit them: it may do less, never more. (new: see question 3 for the form.)
3. A trait may name a category as its base: `trait Killable Entity`. Only types of that category implement it. Without a base, any category may implement the trait; a trait binding still exists only for `object` and `entity` (rule 12).
4. (new) A trait function with a body is an error in this step (question 2).

**Implementing**

5. `impl T as Trait { ... }` implements the trait for `T`. It may be written in the module of `T` or the module of `Trait`, and once per pair.
6. Every trait function must be supplied: by a function `T` already has with that name and those parameters, or by one written in the `impl`. Writing one in the `impl` that `T` already has is an error. An `impl` for a type that has them all is empty: `impl Sprite as Drawable { }`.
7. A function written in an `impl T as Trait` is an ordinary function of that module when called directly on the type (the extension rule of `impl T { }`), and is reachable through the trait wherever the trait is used.
8. A derived type implements what its base implements. It may write its own `impl` to replace functions.

**Static use**

9. A type parameter may be followed by one constraint: `object Box<T Drawable>`, `func show(T Drawable, item T)`. The constraint is a trait, a category (`Object`, `Entity`), or a built-in name (`Zeroable`, `Numeric`).
10. Inside the generic body, a value of type `T` has the functions of its constraint and nothing else. The body is checked once against the trait. A specialization is an error when its type argument does not implement the trait; the error is reported where the argument is written.
11. Calls through a constraint are direct calls to the implementing function. No vtable is involved and every category may be a type argument.

**Dynamic use**

12. A binding of trait type refers to an `object` or `entity` that implements the trait, and calls go through a vtable.

| Form | Holds | Meaning |
|---|---|---|
| `ref x Trait` | instance pointer, vtable pointer | A borrow. |
| `ref x Trait!` | instance pointer, `genID`, vtable pointer | A weak reference to any implementer. |
| `var x Trait` | instance pointer, vtable pointer | An owner of any implementing `object`. Dropping it destroys the instance through the vtable. |

13. The instance stores nothing. A vtable exists once per implementing type and trait, and is chosen where a value of a concrete type is converted to the trait.
14. Every vtable has a `free` entry: the destructor of the concrete type.
15. A conversion needs the exact type. An owner always has it (step A). A borrow of a type that has derived types converts only where the instance cannot be a derived one: in the "may free" fact of step A, a conversion to a trait counts as a free of that parameter, so the existing error and its chain apply.
16. A borrow of a trait based on `Entity` may be freed. Any other trait borrow may not.
17. There is no way back from a trait binding to the concrete type (no downcast).

## Work, in order

Each stage ends with the suite passing, its rules in the specification, and its own local commit.

### Stage 0: declare and implement (done)

- A trait function is a declaration without a body; a body is an error (question 2, as recommended). Outside a trait and C declarations, a function without a body is now an error: it was silently an empty function before.
- `impl T as Trait { }` parses and is recorded on the type (`TraitImpl`, `TypeDefine.traitImpls`, `findTraitImpl` follows the base types). Rules 5 to 8 are checked, and an `impl` may hold functions of the trait only.
- `trait Killable Entity`: the base of a trait is `Object` or `Entity`, and only that category implements it.
- A binding of trait type is an error ("not implemented yet") instead of a failure in the C build. A trait is left out of the generated C.
- **Not done, see question 8:** a derived type that replaces a function of its base's `impl`.
- Tests: `Fail/TraitFunctionBody`, `TraitMissingFunction`, `TraitWrongResult`, `TraitImplTwice`, `TraitImplExtra`, `TraitImplCollision`, `TraitImplOtherModule`, `TraitAsBase`, `TraitBaseType`, `TraitCategory`, `TraitBinding`, `FunctionNoBody`, `Pass/Types/TraitImpl.z`. Spec: `Types.md` ("`trait`", Review note removed), `Functions.md`. Page: `Documentation/Types/Trait.md`.

### Stage 1: constraints on generic types (done)

- `<Item Shape>` parses: a second type name without a `,` is the constraint. On a type argument it is an error that asks for the `,`.
- The constraint is a trait, `Object` or `Entity` (the header types, under their current names; question 5 renames them).
- A value of a constrained type parameter has the trait's functions; an unconstrained one reports that it has no members.
- Each specialization's argument is checked where it is written, also for a forwarded parameter.
- Lowering picks the implementing function per specialization (`Lowering.constrainedCallee`), and the module of the generic type declares and links against it.
- Carried along: a trait call counts as mutating when any implementation is; an implementing function cannot `fail` or `fault` (rule 2, until question 3 is answered); a derived entity is rejected as an argument when the base's implementing function may free `me` (step A, through `BaseFreeAnalysis`).
- Tests: `Fail/ConstraintNotImplemented`, `ConstraintNoMember`, `ConstraintForward`, `ConstraintCategory`, `ConstraintNotTrait`, `ConstraintInheritedFree`, `TraitImplEffect`, `GenericArgumentComma`, `Pass/Generics/Constraints.z`. Spec: `Types.md`. Pages: `Trait.md`, `Generics.md`.
- Left open: a call to a function the trait does not have reports "Can't find name token"; the message should name the trait.

### Stage 2: constraints on function type parameters (done)

- `func show(T Drawable, item T)`: an UpperCase parameter name followed by a type is a type parameter with a constraint. The checks and the lowering are those of Stage 1.
- The call is unchanged, with the type argument written: `show(Sprite, sprite)` (question 1).
- Tests: `Fail/ConstraintFunction`, `Pass/Generics/FunctionConstraints.z`. Spec: `Bindings.md`, `Types.md`.

### Stage 3: the library uses it

- **Done:** equality as a trait, and `contains(item)`, `remove(item)`, `indexOf(item)` on `List`, `Some` and `Many` (questions 4 and 6). Hashing waits for a collection that needs it.
- **Done:** `Zeroable` on `Array<Item, count>`, and `Numeric`, answered by the compiler (`GenericDefine.getBuiltInConstraint`, `validateBuiltInArgument`). Tests: `Fail/ConstraintZeroable`, `Fail/ConstraintNumeric`, `Pass/Generics/BuiltInConstraints.z`.
- **Done:** the `==` on a `T` that failed in the C compiler is a compile error without the constraint.

### Stage 4: trait bindings (done)

- **Representation.** A binding of trait type is two words, `struct EzTrait { ptr, table }` in `Ez.h`, one C type for every trait. In the IR it is a type of kind `Trait`; `TraitFrom` builds one from an instance and a table symbol, `TraitPointer` reads the instance, and the statement `CallTable` calls an entry of the table as the function it is.
- **Tables.** One per implementing type and trait, also for a type that implements through a base: `<Type>__as_<Trait>`, written by the module of the type after its functions (`Builder_C.writeTraitTables`), and declared `extern` in each function that converts. Entries 0 and 1 are the type's `_free` and `_kill`; the trait's functions follow in the order the trait declares them.
- **Dispatch.** A function a trait declares, and the `_free` and `_kill` injected into a trait, are lowered as a small function that calls its entry (`Lowering.lowerDispatch`). So a call on a binding, a drop of an owner and the drop of a field are ordinary calls, and the ownership pass needed no new case.
- **In the front end** a trait counts as a heap type (`isStoreHeap`, `isHeapType`) and, unless it is a trait of `Entity`, as an owning one (`isOwningHeapType`). A type that implements a trait counts as derived from it for the argument and assignment checks (`isSameOrDerivedFrom`).
- **Rules checked**: what converts (`TraitImpl.validateConversion`, at a declaration, an assignment and a `return`; a call argument through the overload match), no copy, `free` only through a trait of `Entity` or an owner, an owner is not given an entity, and rule 15 for entities (`BaseFreeAnalysis.recordConversion`).
- **Rule 15 is narrower than planned.** It applies to entities only. A borrow of an `object` through its base type converts freely: the table then holds the base's destructors, and a borrow never destroys an object.
- **The step A facts through a trait call**: a function of a trait moves items, stores a borrow and returns a part of a field when any implementation does (`ElementBorrowAnalysis`, `BorrowStoreAnalysis`, `AccessAnalysis`; `MutationAnalysis` since stage 1).
- **`List<Shape>` works**: generic code takes the size from the lowered type, so the gotcha below did not bite.
- Tests: `Fail/TraitBindingStruct`, `TraitBindingNotImplemented`, `TraitBindingBack`, `TraitBindingOther`, `TraitBindingCopy`, `TraitBindingConst`, `TraitBindingFree`, `TraitBindingOwnEntity`, `TraitBindingEntityBase`, `TraitBindingEntityStored`, `TraitBindingInheritedFree`, `TraitCallGrow`, `TraitCallStore`, `Pass/Types/TraitBindings.z`, `Pass/Types/TraitEntities.z`. Spec: `Types.md` ("`trait`"), `Bindings.md`, `Ownership.md`. Pages: `Trait.md`, `Generics.md`.
- **Weak references.** `ref x Trait!` is `struct EzTraitWeak { ptr, genID, table }`: the IR type `Weak` of a `Trait`, with the weak operations printed for it. Test: `Pass/Types/TraitWeak.z`.
- **Left open** (in `TODO.md`): finalizing the instance of an owning global of trait type at program exit; a generic type behind a binding; effects (question 3).
- **Found on the way, not part of this step** (in `TODO.md`): a `piece` local declared without a value is not checked for "assigned before use"; `free` on a borrowed `object` parameter is accepted.

### Not in this step

- A redeclared base function with a required `me.base.name(...)` call.
- Type classes with `|`, and `def` as a general type alias.
- Asking a trait binding what it is (`match`, `@class`, tagged union).
- `all` loops over a trait and the built-in `Entity` trait with `free` (step 3). Stage 4 builds the fat reference those loops bind.

## Gotchas

- **A trait binding as a type argument.** Generic code assumes a stored `T` is one pointer for a heap type (`C.sizeof(T)`). `List<Drawable>` stores owners of two words. The compiler port needs exactly this (a list of nodes), so Stage 4 must make it work or the plan must say when it does.
- **Where a vtable is emitted.** With the `impl`, so in the module of the type or of the trait. For a generic type (`impl List<T> as Drawable`) it is per specialization, and specializations are emitted in the generic's module today, which `TODO.md` already lists as a problem. I would leave `impl` of a generic type out of the first pass.
- **Receivers.** A trait function has a borrowing `me`. `in me` and a copied `struct` receiver work in the static form (a direct call) and are not allowed through a vtable.
- **Two traits with the same function name** on one type: the direct call `sprite.update()` is ambiguous where both are in view, and the binding or constraint says which (decided, case 2 in `PLAN_ALL.md`). Inside a generic body with one constraint there is never an ambiguity.
- **Constructors.** A constraint gives functions on a value. `T()` inside a generic body is not covered: a trait cannot declare an `init`. `Zeroable` is the only "can be made from nothing" in this step.
- **`Text` and the numeric types** must implement the equality and hashing traits. They are library and built-in types, so the `impl`s live in `Ez`, and for the built-in numerics the compiler supplies them.
- **Error quality.** "`Plain` does not implement `Drawable`: it has no `draw()`" must name the missing function, and where the constraint was declared.

## Questions

1. **The type argument of a generic function.** **Decided (2026-12-25):** the parameter form, `func foo(T, value T)` and `func foo(def x Int)`, is the only form of a generic function. There will be no `foo<T>()`: `<` and `>` after a lowerCase name conflict with the comparison operators. The call keeps the explicit type argument, `show(Sprite, sprite)`. Leaving it out by inference is not planned. Instead, a parameter may declare its own type parameter, so that the arguments of a call always match the declaration. The three forms of a generic function (Philip, 2026-12-25):
	- `func example(def x Int)`, called `example(123)`: specialized on a literal.
	- `func example(T)` or `(T Trait)`, called `example(Int)`: the type is an argument.
	- `func example(x <T>)` or `(x <T Trait>)`, called `example(shape)`: the type is taken from the argument. **Built** (`Parser.parseFuncParameter` adds a type parameter marked `isInferred` before the parameter; `FuncDefine.expandArguments` gives a call the type arguments it leaves out; tests `Pass/Generics/ParameterTypes.z`, `Fail/ParameterTypeWritten`, `ParameterTypeConstraint`, `ParameterTypeMismatch`). `T` is declared at its first parameter and usable by later parameters and the result (`func larger(a <T Shape>, b T) T`); the marks of the argument (`?`, `!`, pointers) are not part of `T`. Today it is written at the call: `identity(Int, 42)`. With a constraint that reads `show(Sprite, sprite)`, where the argument already says the type. **Recommended:** keep the explicit form in this step, so nothing existing changes, and add inference (`show(sprite)`) as its own small feature afterwards, where every type parameter that an argument mentions may be left out. An unconstrained parameter stays the bare `T` of today.
2. **May a trait function have a body, as a default?** It is accepted by accident today. Defaults are useful (`notEquals` from `equals`), and they raise the same "which one is called" questions as redeclared base functions. **Recommended:** an error in this step, revisited together with redeclared functions.
3. **How a trait function declares effects.** A function's effects are found from its body today, and a trait function has none. **Recommended:** write them where a body would show them, as marks after the result: `func me.load(path Text) Mesh fail`, `func me.step() fault`. This is new syntax and it is the same form `@extern` functions and function values will need, so I want your eye on it before I build it.
4. **Equality.** **Done as recommended (go-ahead 2026-12-25).** `func me == (other T) Bool` on a type (`Operators.resolveEquality`, `Lowering.lowerEqualityCall`), `!=` derived, `Me` in a trait (`TypeName.findEnclosingTrait`, `TypeDefine.usesMe`), and `trait Equal` in `Ez.z`. Numbers, `Bool`, enums, `Text`, references and objects without `==` are `Equal` without an `impl`. Comparing a `struct` without `==`, or two values of an unconstrained type parameter, is now a compile error. Tests: `Pass/Types/Equality.z`, `Fail/Equality*`. Hashing is not done: nothing in the library needs it yet. **Added on Philip's condition** ("I do NOT want every type to need to implement `Equal` to work in a List"): a `struct` whose fields are all numbers, `Bool`, enums or such structs compares field by field with nothing written and is `Equal` (`TypeDefine.comparesByFields`, `Lowering.lowerFieldEquality`). `==` cannot be overloaded today. **Recommended:** allow `func me == (other T) Bool` as an operator overload like `+`, with `!=` derived from it, and make the library trait just that operator: `trait Equal { func me == (other Me) Bool }`. Then generic code writes `a == b`, as it already tries to. This needs a name for "the implementing type" inside a trait; `Me` is my suggestion.
5. **The header rename.** **Done (answered yes, 2026-12-25).** The headers are `ObjectBase`, `EntityBase`, `MemoryBase`, `ErrorBase`. `Object` and `Entity` are traits in `Ez.z` that every type of the category implements without an `impl` (`TypeDefine.findBuiltInImpl`); each such type has a table for it. Test: `Pass/Types/AnyEntity.z`. Not done: a binding of a trait of `Entity` given to a binding of `Entity` itself (the tables share their first two entries, so it needs no new table). `Object` and `Entity` become the names of "any object" and "any entity", and the header types become `ObjectBase`, `EntityBase`, `MemoryBase`, `ErrorBase` (decided in step 3's text). Constraints (`T Object`) and trait bases (`trait Killable Entity`) need the names in this step. **Recommended:** do the rename in Stage 1; it touches 13 places in the `.z` sources.
6. **A function that needs more of `Item` than the type does.** **Done as recommended.** `impl List<Item Equal> { }` (`ImplBlock.attachGeneric`, `FuncDefine.requirements`): the functions are written only for the specializations that fit (`FuncDefine.fitsSpecialization`), and a call checks the receiver's type argument. `indexOf`, `contains` and `remove` are on `List`, `Some` and `Many`. Tests: `Pass/Library/ListEqual.z`, `Fail/ImplRequirementCall`, `ImplRequirementInside`, `ImplGenericNames`. Limits: same module only; functions only; a generic type cannot implement a trait. `List<Item>` takes any `Item`, and `contains` needs an `Item` with equality. **Recommended:** a constrained `impl`, `impl List<Item Equal> { func me.contains(item Item) Bool { ... } }`. The functions exist only for specializations whose argument fits. It reuses `impl` and the constraint syntax, and needs `impl` to accept a generic type, which it does not today.
7. **Function values.** `TODO.md` places them "with step 2". They share the effect declarations of question 3 and nothing else. **Recommended:** their own small step right after this one, so this plan stays about traits.
8. **A derived type that replaces a trait function of its base** (rule 8, second half). `impl Camera3D as Drawable { func me.draw() }` with `draw` already supplied by `Node3D` is a redeclared base function: `camera.draw()` and a `Node3D`-typed borrow of the same camera would call different functions, which is exactly what step A made an error. Through a trait binding it would be fine, since the vtable is exact. **Recommended:** keep it an error until redeclared functions are designed (the `me.base.name(...)` rule), so that a direct call never depends on the static type. Stage 0 does this.

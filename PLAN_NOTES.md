# Plan notes

Notes written while implementing [PLAN_ACCESS.md](PLAN_ACCESS.md) and [PLAN_TEXT_FINAL.md](PLAN_TEXT_FINAL.md): judgement calls, things that differ from the plan, and questions to review. Newest phase last.

## Access A1: `const` in conversions

- **The C declarations were already right.** The plan expected about half of the character-pointer `@extern` declarations to need `const`. Every remaining plain `Char*` parameter in `Ez.Library` and the project wrappers is a buffer the C function writes (`sprintf`, `fgets`, `setbuf`, ...). The only fixes were the two `SDL.log` overloads.
- **`const` is deep through members and elements.** `scene.meshes[0]` is `const` when `scene` is a `const Assimp.Scene*`. This follows the existing rule ("nothing can be mutated through a `const` binding at any pointer depth") and it made a raw index reach through its receiver the way an index operator already did. Cost: the Assimp users in Rain (`Astroids/Game.z`, `Animation/Skinning.z`) now declare their borrows `const` (17 lines).
- **A copy is not a drop.** `var n Int = items[0]` and a `struct` copied by value are accepted. Known holes, listed in `TypeMarks.md`: a `const` struct that holds a plain pointer hands that pointer out when copied, and a function called on a `const` value can return a borrow that is not `const` (there are no `const` functions; only the mutating-receiver check exists).
- **Variadic arguments are not checked**, since a `...` slot has no declared type.

## Access A2: `@unsafe` code and the `const` cast

- `func` and `init` already parsed attributes, so `@unsafe` on them needed no parser change. **`fini` now takes attributes too** (`fini() @unsafe { ... }`), because `Text`'s finalizer has to cast its buffer to free it. The plan lists only `func` and `init`.
- "`@unsafe` code" means the body of the marked function. It is not inherited by nested types or by callees.
- A cast of a `const` value to a non-pointer value (`Int::constValue`) is a copy and stays legal everywhere.
- The `me` rule for an `@unsafe` `init` (`PLAN_ASSIGNMENTS.md`, section 10) is not built: nothing in either plan uses it yet. The attribute it would test is in place.

## Access A3 and A4: field access

**The count** (tests, examples, Rain, the library wrappers; before enforcing):

- Rejected by the rule: **10 writes**, all assignments from Rain example programs to fields of three Rain aspects (`Place3D.position`, `Place3D.basis`, `Scale1D.value`, `MeshInstance3D.resource`).
- Sibling writes, which A1 of the plan would reject if siblings were tightened: **5**. Four are in the Astroids example (`Game.Laser` and `Game.RockDust` write `Trail.elapsed` and `Trail.remainder` of `Game.SmokeTrail`), one is a test (`GlobalInitializer` writes a global of `GlobalInitializerSource`).
- Nothing in `Ez.Library`, `Ez.Tests` or `Ez.Examples` was rejected.

Decisions made:

- **The Rain aspect fields are marked `@public`** (`Place3D`, `Scale1D`, `Scale3D`, `Motion3D`, `MeshInstance3D.resource`). **Question:** should the fields of an `aspect` be `@public` by default, like `struct` and `union`? They are plain ECS data and every one that was hit needed the attribute. I kept to the plan (only `struct` and `union`).
- **"Sibling" includes modules nested in a sibling**, on the principle that children see what their parents see. A module *above* the declaring module is "everyone else".
- **A base type's fields follow the same table.** A derived type in another family cannot assign an inherited field. Nothing in the repository does this.
- **A `tuple` field follows the unmarked row**, not the `struct` default. Nothing was hit.
- **Borrowed parameters.** The plan says passing a field to a `ref` parameter is a write when the function writes it. `MutationAnalysis` now tracks parameters as well as `me`: a parameter that borrows inline storage is "changed" when the function assigns into it, calls a mutating function on it, takes a field out of it, or passes it on to a function that changes its parameter. A function without a body (C) is assumed to write any borrow that is not `const`. As a side effect a method that passes `me` to such a function now counts as mutating.
- **Two things beyond the plan's list of writes**, both needed to make `Text` actually safe: taking the address of a field into a pointer that is not `const` is a write, and a `ref` local bound to a read-only field is itself read-only (so is a loop variable yielded by reference from an inline collection). Without these, `ref c = name.count` followed by a store through `c` would bypass the rule.
- **Known hole:** a function can return a borrow of an inline field, and its caller can write through the result. Closing it needs either `const` returns (which cascade) or a per-function "returns a borrow of parameter N" fact.
- **`a.items[0] = x` through a plain pointer field is allowed**, as the plan says (it reads `items`). So the item arrays of `List`, `Many` and the others can be written from outside through `list.items[i]`. Making those fields `@hidden`, or `const` with an `@unsafe` cast inside the collection, would close it. Not done: it is outside both plans.
- **Fix found on the way:** a cross-module `impl` on a type that has fields crashed the compiler (`Module.addUsedTypeDefine` ran before the fields were resolved). `Text` phase 6 depends on this working.
- **Open question A2 of the plan** (may an `@autoInit` constructor in another module assign the type's fields): implemented as recommended, it may not.

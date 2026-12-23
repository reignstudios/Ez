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

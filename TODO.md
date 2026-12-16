# Ez development agenda

## Next

Error handling (`PLAN_FINAL_3_ERRORS.md`):

- [x] Phase 3: `fatal`, `fail`, `!?`, failure forms.
- [x] Phase 4: `error` types, `fault`, `!!`.
- [ ] Phase 3 (`init`): fallible `init` with field tracking (section 5).
	- [x] Inline types: `piece`, `tuple` (`tuple` shares the path but has no test of its own yet).
	- [x] Heap type `object` (and `error`), without a user base type.
	- [x] `tuple` and stale weak reference after a failed `object` `init` (`Pass/Lifetime/FailInitMore.ez`).
	- [x] Heap type `memory` (`Pass/Lifetime/FailInitMemory.ez`).
	- [x] `entity`: slot removed with the swap-remove, count restored (`Pass/Lifetime/FailInitEntity.ez`).
	- [x] A derived `entity` whose base `init` fails, both directions (`Pass/Lifetime/FailInitEntityBase.ez`).
	- [ ] Not done: an `aspect` cannot declare an `init` at all today (`Fail/AspectInit`), so a fallible aspect `init` is not expressible; a generic base type in a fallible `init`.
	- [x] Base call `me(args)` failure in both directions, for `object` (`Pass/Lifetime/FailInitBase.ez`). A generic base is not supported yet.
- [x] Phase 5: `??` chains (`Pass/Lifetime/NilHandler.ez`, `Fail/NilHandlerBool`). Not supported yet: `??` on an inline optional value.
- [x] Phase 5: conditions on optional and weak values (`if x`, `!x`, `and`/`or`) (`Pass/Lifetime/ValidConditions.ez`).
- [ ] Phase 5: Rain migration (section 8).

Circle back after error handling:

- [ ] The unary negative operator overload still declares and returns its type explicitly (`func me - () V3D<T> { return V3D<T>(-me.x, -me.y, -me.z) }` in `Ez.Library/Ez/Math-Vec3D.ez` line 102, and the other vector/normal types), while the binary operators (`func me - (n T) { me.x -= n ... }`) use the injected return form. Align it once `me`-as-reference in `struct` has settled.
- [ ] A module global declared after a type whose `init` uses it is emitted too late in the generated C (`'<Module>_seen' undeclared`); seen while writing `FailInitMore.ez`, not yet investigated.
- [ ] An `all` loop pulls every module in the package that declares an entity into the build (its `setup` is a dependency), so unrelated test modules in one folder are compiled together. Seen when `FailInitEntity.ez` made every `Pass/Lifetime` test reference `ez_exit_FailInitEntity`.
- [ ] An argument-count mismatch on a module function reports "Can't find name token" (seen with `C.Math.powf(n)`); report the mismatch instead.
- [ ] Improve Ez diagnostics for casts currently rejected by the C compiler.
- [ ] Revisit generic call binding.

## Deferred

- [ ] Support forwarding dependent type arguments (`T` and `LayoutPair<T>`) to another generic function. Start with an ordinary Ez example, bind through the existing specialization path, and decide how overload resolution and diagnostics should work when a call depends on the concrete type. Generated allocations already pass concrete size and alignment to `Ez.RAM`, so this does not block allocator work.
- [ ] Move the fixed allocator's bump and page-chain logic into Ez, keeping platform page mapping and unmapping behind the runtime boundary.
- [ ] Make "lazy parsing" where `build.ini` holds module timestamps for entire project structure (`.ez` files) and parses only files reached for from entry.
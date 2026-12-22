# PLAN: Field access and `const` enforcement

This plan runs before the `Text` phases of [PLAN_TEXT_FINAL.md](PLAN_TEXT_FINAL.md). `Text` shares its character buffers between holders and points literals at read-only memory, so one stray write corrupts another holder or faults. `Text` is safe only if nothing outside it can assign its fields or write a character through them. Two general rules give that, and neither is specific to `Text`:

1. **`const` is checked in conversions**, so a `const C.Char[]` cannot silently become a writable `C.Char[]`.
2. **A field is read-only outside the module family that declares it**, refined by `@hidden`, `@private` and `@public`.

`Text` then declares `var me.string const C.Char[] @toParam`, and `name.string[0] = 'X'`, `name.string = other` and `name.count = 5` are all rejected in user code.

## 1. What the compiler does today

Checked on `43a12d6` with scratch programs. `struct H { var me.items const Int[] }`, `var h H`:

| Code | Today | Wanted |
|---|---|---|
| `h.items[0] = 1`, `h.items[0] += 1` | error | error |
| `var c const Int[] = h.items` then `c[0] = 2` | error | error |
| `var d Int[] = h.items` | **accepted** | error |
| `d = h.items` (plain `Int[]` local) | **accepted** | error |
| `poke(h.items)` where `func poke(p Int[])` | **accepted** | error |
| `func give(h H) Int[] { return h.items }` | **accepted** | error |
| `var p Int* = h.items[0]` | **accepted** | error |
| `ref r Int = h.items[1]` then `r = 5` | **accepted** | error |
| `C.String.memset(h.items, 0, 4)`, `C.Lib.free(h.items)` | **accepted** | error |
| `var f Int[] = Int[]::h.items` (explicit cast) | accepted | accepted in `@unsafe` code only |

So `const` stops a direct write and nothing else. This is the open item in `TODO.md` ("Conversions do not check `const`").

Field access is not enforced at all. [Modules.md](Ez.Design/Specification/Modules.md) has the rule as "planned" and says the compiler does not enforce it. `@hidden`, `@private` and `@public` do not exist in the parser. `@unsafe` exists only on data bindings, not on `func` or `init`.

## 2. `const` rules

`const` protects content, as [TypeMarks.md](Ez.Design/Specification/TypeMarks.md) already says. The missing half is that the protection must survive a conversion.

- **Adding `const` is implicit.** A `T[]` goes to a `const T[]` anywhere.
- **Dropping `const` is never implicit.** It is an error in an initialization, an assignment, an argument, a return, a `ref` or `T*` taken from an element or member reached through `const`, and a receiver of a mutating function.
- **Dropping `const` takes an explicit cast**, `C.Char[]::me.string`, and the cast is allowed only in `@unsafe` code (question A4). This is what `Text`'s own `copy`, `fini` and append shortcut use to reach the header and the buffer.
- **`init` needs no exception for `Text`.** A constructor builds the buffer through a plain local and then assigns it: `var buffer C.Char[] = ...`, write the characters, `me.string = buffer`. Assigning the field is allowed because `const` protects the content and not the binding. An exception for `const` in `init` stays available if another type needs it.
- **C declarations must be right.** A `const` argument passed to a C parameter that is not `const` becomes an error, so library declarations need `const` wherever the C header has it. About half of the 150 `@extern` declarations that take a character pointer have no `const` today, and each needs a look. `free` is correct as it is (C's `free` takes a writable pointer), so freeing a `const` buffer needs the cast.
- The inner-level limit stays (`TODO.md`: a `const` at an inner pointer level cannot be written). It does not affect `Text`.

## 3. Field access rules

As given on 2026-12-22. "Write" is defined in 3.2.

| Field is marked | Declaring module | Child modules | Sibling modules | Everyone else |
|---|---|---|---|---|
| (nothing) | write | write | write | read |
| `@private` | write | write | read | read |
| `@hidden` | write | read | read | read |
| `@public` | write | write | write | write |

- The same table applies to a module-level `var`.
- A type's own functions are in its declaring module, so they are covered by the first column. An `impl` written in another module gets that module's access, not the type's.
- A generic type is checked where it is written, not where it is specialized.

### 3.1 The top level is not a family

A file `Ez-Text.z` is part of the module `Ez`, so `Text` is declared in `Ez`. Every top-level module is a sibling of `Ez`, and that includes the program's own top-level module. Read literally, the default rule would let any program write `Text`'s fields.

Two fixes, and the plan uses both:

- **Top-level modules are not siblings for write access.** Siblings are modules that share a named parent (question A1).
- **`Text` marks `string` and `count` as `@hidden`**, so the answer does not depend on where `Text` sits.

### 3.2 What counts as a write

- An assignment or compound assignment to the field.
- `take` or `free` of the field.
- Passing the field to an `out` parameter, or to a `ref` parameter the function writes.
- An assignment to a member of an inline field (`a.position.x = 1` writes `a.position`).
- A mutating call on an inline field (`world.enemies.add(e)` changes `world.enemies`). `MutationAnalysis` already knows which receivers a function mutates. This bullet decides how much existing code changes, so it is question A3.

A field that holds a heap type is different: `a.child.value = 1` reads `a.child` and writes `value`, which is governed by the module of `child`'s type.

## 4. Phases

Each phase leaves the full suite passing. Each ends with the specification and documentation updated.

### Phase A1: `const` in conversions

- Reject every implicit drop listed in section 2. One check in the place that tests assignment compatibility, used by initialization, assignment, arguments and returns, plus the element and member cases.
- Fix the library's C declarations. Then fix whatever the suite, the examples and the projects (SDL3, Box3D, Rain) report.
- Tests: one `Fail` case per row of the table in section 1, and a `Pass` case for adding `const`.
- Close the `TODO.md` item.

### Phase A2: `@unsafe` on `func` and `init`, and the cast

- Parse `@unsafe` on a function and a constructor. The assignment rules need the same attribute for `me` in an `@unsafe` `init` ([PLAN_ASSIGNMENTS.md](PLAN_ASSIGNMENTS.md), section 10), so it is built once here.
- A cast that drops `const` is an error outside `@unsafe` code.
- Tests: the cast accepted inside, rejected outside.

### Phase A3: count the damage, then the default field rule

- First run the check as a report and count the writes it would reject in the library, the tests, the examples and the projects. If the count is large, look at question A3 again before going on.
- Then enforce the unmarked row of the table, with 3.1 and 3.2.
- Error text names the field, the module that declares it and the fix (a function on the type, or `@public`).
- Tests under `Ez.Tests/Pass/Modules` and `Fail`: write from the declaring module, a child, a sibling, an unrelated module, through an `impl` in another module, and through a mutating call.

### Phase A4: `@hidden`, `@private`, `@public`

- Parse the three attributes on a field and on a module-level `var`. At most one per declaration.
- Tests: one `Fail` and one `Pass` per cell of the table that differs from the unmarked row.

### Phase A5: specification and documentation

- [Modules.md](Ez.Design/Specification/Modules.md): replace the "planned" section with the rules. [TypeMarks.md](Ez.Design/Specification/TypeMarks.md): the conversion rule. The matching documentation pages.

### What `Text` needs

Phases A1 and A2 are required before `Text` phase 4. From A3 and A4 `Text` needs only its two fields to be read-only outside `Ez`, which `@hidden` gives. If A3 turns out to be large, `@hidden` can be built first and the default rule can follow.

## 5. Open questions

Each has a recommendation that the plan assumes.

- **A1.** Are top-level modules siblings for write access? *Recommend no.* Otherwise every program can write every library's unmarked fields.
- **A2.** Does `@hidden` only stop writes from children, or does it also hide the field from reading outside the declaring module? The name suggests the second. *Recommend writes only for now*, since `Text.string` and `Text.count` must stay readable.
- **A3.** Does a mutating call on an inline field count as a write (3.2)? *Recommend yes*, or the rule protects an `Int` field and not a `List` field. Phase A3's count will show the cost.
- **A4.** Is a cast that drops `const` limited to `@unsafe` code? *Recommend yes.* The alternative is to allow it anywhere because it is explicit, which leaves `C.Char[]::name.string` open to any program.
- **A5.** May a constructor defined by an `impl` in another module (an `@autoInit` conversion) assign the type's fields? Under the table it may not, so it has to build the value through the type's own constructors. *Recommend keeping it that way.*

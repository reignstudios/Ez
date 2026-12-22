# PLAN: Field access and `const` enforcement

This plan runs before the `Text` phases of [PLAN_TEXT_FINAL.md](PLAN_TEXT_FINAL.md). `Text` shares its character buffers between holders and points literals at read-only memory, so one stray write corrupts another holder or faults. `Text` is safe only if nothing outside it can assign its fields or write a character through them. Two general rules give that, and neither is specific to `Text`:

1. **`const` is checked in conversions**, so a `const C.Char[]` cannot silently become a writable `C.Char[]`.
2. **A field is read-only outside the module family that declares it**, refined by `@hidden`, `@private` and `@public`.

`Text` then declares `var me.string const C.Char[] @toParam`, and `name.string[0] = 'X'`, `name.string = other` and `name.count = 5` are all rejected in user code, while `name.string` and `name.count` stay readable.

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
- **Dropping `const` takes an explicit cast**, `C.Char[]::me.string`, and the cast is allowed only in `@unsafe` code. This is what `Text`'s own `copy`, `fini` and append shortcut use to reach the header and the buffer.
- **`init` needs no exception for `Text`.** A constructor builds the buffer through a plain local and then assigns it: `var buffer C.Char[] = ...`, write the characters, `me.string = buffer`. Assigning the field is allowed because `const` protects the content and not the binding. An exception for `const` in `init` stays available if another type needs it.
- **C declarations must be right.** A `const` argument passed to a C parameter that is not `const` becomes an error, so library declarations need `const` wherever the C header has it. About half of the 150 `@extern` declarations that take a character pointer have no `const` today, and each needs a look. `free` is correct as it is (C's `free` takes a writable pointer), so freeing a `const` buffer needs the cast.
- The inner-level limit stays (`TODO.md`: a `const` at an inner pointer level cannot be written). It does not affect `Text`.

## 3. Field access rules

As given on 2026-12-22. "Write" is defined in 3.3.

| Field is marked | Declaring module | Child modules | Sibling modules | Everyone else |
|---|---|---|---|---|
| (nothing) | write | write | write | read |
| `@private` | write | write | none | none |
| `@hidden` | write | none | none | none |
| `@public` | write | write | write | write |

- **`@private` hides the field from siblings**, and from everyone further away. The declaring module and its children see and write it.
- **`@hidden` hides the field from everything outside the declaring module**, children included. "None" means the name cannot be used at all, for reading or writing. It may narrow to the declaring file later; that is not needed now.
- **`@public` allows writes from anywhere.** It lifts the read-only restriction and nothing else.
- **The fields of a `struct` and a `union` are `@public` by default.** They are plain data. A field of one can still be marked `@private` or `@hidden`.
- The same table applies to a module-level `var`.
- A type's own functions are in its declaring module, so they are covered by the first column. An `impl` written in another module gets that module's access, not the type's.
- A generic type is checked where it is written, not where it is specialized.
- A type exposes a hidden field by choice, through a function. That function has its own visibility.

### 3.1 Packages

**Modules from different packages are never siblings.** A program's module and the library module `Ez` are both at the top level, but they are in different packages, so the program is "everyone else" to `Ez`: it reads unmarked fields and writes only `@public` ones. Inside one package the sibling rule applies at every level, the top level included.

This is what protects `Text`. Its fields are unmarked: every program can read `name.string` and `name.count`, and only the `Ez` package can write them. They cannot be `@hidden`, because that would hide them from the programs that need to read them.

### 3.2 Compiler-made code

The rules apply to what a user writes. Code the compiler injects to make a feature work is not checked: generated `_copy` and `_fini` functions, the `@toParam` read of `string` in a variadic call, a lowered concatenation, an inlined iterator body. The condition is that the injected code does not hand the hidden value to user code.

### 3.3 What counts as a write

- An assignment or compound assignment to the field.
- `take` or `free` of the field.
- Passing the field to an `out` parameter, or to a `ref` parameter the function writes.
- An assignment to a member of an inline field (`a.position.x = 1` writes `a.position`).
- A mutating call on an inline field (`world.enemies.add(e)` changes `world.enemies`). `MutationAnalysis` already knows which receivers a function mutates. Counting these is what lets `@public` mean the same thing for an `Int` field and a `List` field.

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

- First run the check as a report and count the writes it would reject in the library, the tests, the examples and the projects. This sizes the work; it does not reopen the rule.
- Then enforce the unmarked row of the table, with the package rule (3.1), the exemption for compiler-made code (3.2), the definition of a write (3.3) and the `@public` default for `struct` and `union`.
- Error text names the field, the module that declares it and the fix (a function on the type, or `@public`).
- Tests under `Ez.Tests/Pass/Modules` and `Fail`: write from the declaring module, a child, a sibling, an unrelated module, another package, through an `impl` in another module, and through a mutating call; a `struct` field written from outside (`Pass`).

### Phase A4: `@hidden`, `@private`, `@public`

- Parse the three attributes on a field and on a module-level `var`. At most one per declaration.
- `@private` and `@hidden` also stop reads, so name lookup of a member must apply them, and the error should say the field exists but is not visible here.
- Tests: one `Fail` and one `Pass` per cell of the table that differs from the unmarked row, and a hidden field used by generated code (`Pass`).

### Phase A5: specification and documentation

- [Modules.md](Ez.Design/Specification/Modules.md): replace the "planned" section with the rules. [TypeMarks.md](Ez.Design/Specification/TypeMarks.md): the conversion rule. The matching documentation pages.

### What `Text` needs

Phases A1 and A2 are required before `Text` phase 4, and so is the unmarked row of phase A3 with the package rule. `Text` uses none of the three attributes, so phase A4 can follow later.

## 5. Open questions

Answered on 2026-12-22 and folded in: packages are the boundary for siblings; `@hidden` and `@private` block reading as well as writing, and from outside the family `@private` is the same as `@hidden`; a mutating call counts as a write; a cast that drops `const` needs `@unsafe` code, built in phase A2; `struct` and `union` fields default to `@public`.

- **A1.** The unmarked default is kept broad for now: siblings can write. It may be tightened later so that siblings cannot write each other's fields, with an explicit attribute (tentative `@local` or `@family`) to allow it. Phase A3's count should report sibling writes separately, so the cost of tightening is known.
- **A2.** May a constructor defined by an `impl` in another module (an `@autoInit` conversion) assign the type's fields? Under the table it may not, so it has to build the value through the type's own constructors. *Recommend keeping it that way.*

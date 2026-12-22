# Plan: `Text` and shared immutable `memory` types

> **Proposal only, superseded.** The plan to follow is [PLAN_TEXT_FINAL.md](PLAN_TEXT_FINAL.md). This file is kept for reference and is incorrect in places; section 8 of that file says where.

Status: **draft for review**. Nothing here is implemented. Section 1 is the design as understood, section 2 is the validation pass (flaws and gotchas found), section 3 lists the decisions that need an answer, and section 4 is the implementation plan that follows from the recommended answers.

The attribute is called `@shared` in this document as a placeholder for "`@ImmutableRC` or some such" (question Q1).

## 0. Where things stand today

Checked against the code, not assumed:

- `Ez.Library/Ez-Text.z` declares `memory Text @extern("char")`. In C a `Text` is a plain `char*`.
- `Text` is **not** wreaking havoc. Every ownership path in the compiler skips `@extern` types (`isOwningModifierAllowed() && !hasAttribute<ExternAttribute>()` in `TakeAction`, `Lowering.lowerCleanup`, `TypeDefine.injectFreeMemberCalls`, `Call`). So a `Text` is never freed, never tracked, and `me.name = name` is accepted from a borrowed parameter. It is a raw pointer with a nice name. Nothing leaks either, because every `Text` that exists today is a C string literal or a pointer owned by C.
- The special cases that exist are all about C strings: `TypeName.isTextual()` and `TypeName.isTextPointer()` let `Text`, `Char*` and `Char[]` convert **in both directions**, `Literals.cs` types a text literal as `Ez.Text`, `Lowering.lowerLiteral` prints it as a bare C string literal, and `match` on `Text` lowers to `strcmp` (`Lowering.lowerTextCases`).
- About 20 real uses of `Text` exist outside the bindings (examples, Rain logging, `Ez.Problem`, a few tests). The SDL and Assimp bindings use `Text` only for parameters. No binding declares a `Text` return or a `Text` field of a C struct, which matters for 2.6.
- The "`_fail` sentinel" is `Ez__failed` (a `char` defined once in `Ez.h`, next to `Ez__faulted`).
- `Ez.Library/C/String.z` has `strlen`, `memcpy`, `memset` only.
- Known issue from `TODO.md` that this work removes for `Text`: an `object` cannot own a `memory` field with a flexible array because the generated `_copy` is rejected.

## 1. The design as understood

1. `Text` is a real `memory` type: bare `Text` is a borrow for locals, parameters and returns, and an owner in fields and globals. `in` / `out` / `var` follow the normal single-owner rules.
2. `Text` is immutable. In Ez terms the type is automatically `const` (a flag on the `TypeDefine`).
3. `copy` does not duplicate. It increments a thread-local reference count and yields the same instance as a fresh owner. Dropping an owner decrements. `take` stays a free move, and a `ref` borrow never touches the count.
4. Text literals are immortal read-only globals, exempt from counting. The proposal marks them by pointing `next` at `Ez__failed`.
5. An immortal may be passed where a `ref` borrow is expected, so `foo("ABC")` works. `foo("ABC" + name)` does not (no hidden owners, for now).
6. A dead instance is destroyed when its count reaches zero, deferred to the drain inside a `free { ... }` scope like every other heap type.
7. These are general rules for immutable `memory` types. `Text` uses an attribute that any user `memory` type could use.
8. Wanted but not required now: a zero-overhead `Text` to C string conversion (negative header, NUL-terminated, plus `count`).
9. Undecided: how a value converts to `Text` for concatenation. Leaning towards a hidden conversion function (`func me::Text { ... }`) over a `trait` or a magic function name.

## 2. Validation

Verdict first: **the core design holds.** Borrow by default plus count-on-`copy` gives far less counting traffic than Swift or Objective-C style ARC (calls, returns of borrows and moves are all free), immutability plus construct-only fields rules out cycles, and immortal literals keep the common case at zero cost. The items below are the places where it breaks or costs more than expected as stated. Each has a proposed fix.

### 2.1 Flaw: a counted instance can be revived after it is queued for destruction

`free { ... }` keeps a lost instance alive so borrows stay valid. With deep copy that is harmless. With count-as-copy it is not:

```Ez
free {
	var a = makeText()
	ref r = a
	a = other              # count hits 0, `a`'s old instance goes on Text._lost
	me.name = copy r       # legal: r is a valid borrow until the drain. Count is 1 again.
}                          # drain destroys the instance. me.name dangles.
```

A second variant: revive, then drop again inside the same scope, and the instance is pushed on the lost list twice (list corruption, double free).

**Fix:** the free scope holds a reference instead of the count going to zero.

- Release when the count is 1, a scope is active and the instance is not queued: mark it queued and push it on the lost list. The count stays 1; that reference now belongs to the scope.
- Release otherwise: decrement, and destroy at zero.
- Drain: pop, clear queued, decrement, destroy only at zero. A revived instance simply survives.

Cost: one extra flag test on the release slow path only (count is 1). This needs the count and `next` to be separate words, and a way to tell "queued" (a flag bit in the count word, or a non-nil list terminator so `next != nil` means queued).

### 2.2 Performance: `+=` in a loop inside a `free` scope holds every intermediate alive

```Ez
free {
	var s Text = ""
	for i in 0..n { s += part(i) }
}
```

Each `+=` allocates a new `Text` and drops the old one. Inside the scope the old ones are deferred, so the loop holds O(n²) bytes until the drain, not just O(n²) copying time. This is exactly the "unexpected memory pressure" case, and deferral makes it worse than in a GC or ARC language.

Mitigations, in the order I would do them:

1. A mutable `TextBuilder` (name open) in the library, documented as the tool for loops. Required regardless.
2. Flattened concatenation (2.3), which removes the intermediates of a single expression.
3. Later, optional: when the compiler can prove a `var` local has no live borrow, `s += x` may release the old value immediately (bypassing the lost list) or grow it in place when the count is 1. This needs a local borrow analysis, so it is not in the first plan.

Question Q5 asks whether the deferral is intended for `Text` at all.

### 2.3 Flaw: chained `+` does not compile under the fresh-owner rule, and is quadratic if it did

`a + b + c` parses as `(a + b) + c`. `a + b` is a fresh owner, and it would be the receiver of the second `+`, which [Bindings.md](Ez.Design/Specification/Bindings.md) forbids ("used as a receiver"). So the natural syntax is rejected unless something gives.

**Fix:** the compiler treats a chain of `+` whose left end is a `Text` as one n-ary concatenation: measure every operand, allocate once, copy each. No intermediates exist, so no hidden owners are needed, the fresh-owner rule is intact, and the cost is one allocation and O(total length). `s += a + b` joins the same chain (`s`, `a`, `b`).

Consequences:

- `Text` `+` is a compiler-known operation, not an ordinary operator overload on a `memory` type. That also sidesteps the planned rule that only `struct` allows mathematical operators.
- Operators must be total ([Errors.md](Ez.Design/Specification/Errors.md)), so a failed allocation in concatenation must be `fatal`, not `fail`. The mockup's `func me + (t Text) out Text?` cannot stay.
- `"ABC" + "DEF"` can be folded to one literal at compile time. Then `foo("ABC" + "DEF")` is legal for free.

### 2.4 Performance: the `next == &Ez__failed` immortal marker

It works, but it has three costs that an immortal marker in the count word does not:

- **Relocations.** Every literal's header holds an address, so every literal needs a load-time relocation (all modern executables are position independent) and lives in relocated data instead of pure read-only data. Thousands of literals mean thousands of relocations at startup.
- **Two words on the hot path.** Retain and release read `next` to test immortality, then read and write the count. With the marker in the count word (`refs == 0` means immortal; live instances are always at least 1 under 2.1) retain is `if (refs) ++refs` on a single word, with no address constant.
- **Literal size.** With the marker in the count, literals never need a `next` at all. A literal header is 8 bytes (`refs`, `count`); a heap header is 16 (`next`, `refs`, `count`).

Either way the immortality test must come **before any write**. That is not an optimization: literals are in read-only memory and are shared across threads, so a write would fault or race. Recommendation: put the marker in the count word (Q3).

### 2.5 Layout: the negative header is worth doing now

Proposed layout, with the `Text` pointer addressing the first character:

```
heap:     [ next 8 ][ refs 4 ][ count 4 ][ characters ... ][ NUL ]
literal:            [ refs 4 ][ count 4 ][ characters ... ][ NUL ]
                                         ^ Text pointer
```

Reasons to do it in the first version, not later:

- `Text` to `const C.Char*` stays the identity, exactly as today. With a positive header the conversion is an add, and for `Text?` an add plus a branch to keep `nil` as `nil`.
- `Text` passed through C variadics (`IO.write("%s", name)`) keeps working. With a positive header those calls silently print garbage, because variadic arguments are not type-checked.
- The C type of `Text` can stay `const char*`, so the bindings and `@extern` signatures do not change shape.
- Changing the pointer convention later touches allocation, free, every field access and every literal. It is the "poor foundation" lock-in risk.

Costs and gotchas:

- The compiler needs a notion of "the instance pointer addresses the flexible member; fixed fields are at negative offsets". I would make this a property of `@shared` types that end in a flexible member, or a separate small attribute (Q2).
- **No zero-copy substrings.** A slice has no header and no NUL, so `text.slice(a, b)` must allocate. Parsing code needs a borrowed view type (pointer plus count, stack-only) to avoid that. Not in this plan, but the library API should leave room for it.
- `count` is authoritative; C sees a string cut at the first embedded NUL.
- `refs` and `count` at 32 bits keep the heap header at 16 bytes, which matches `malloc` alignment. That caps a `Text` at 4 GiB and needs the count to saturate into "immortal" on overflow (Q4).

### 2.6 Flaw: `Char*` to `Text` can no longer be implicit

Today `Text`, `Char*` and `Char[]` convert both ways. Once `Text` has a header, treating a C string as a `Text` reads `count` and `refs` from whatever precedes it and corrupts memory on `copy`.

**Fix:** keep `Text` to `const Char*` / `const Char[]` implicit and free. Remove the other direction. A C string becomes a `Text` only through `Text(cstring)` (strlen, allocate, copy). Converting to a non-`const` `Char*` is an error, which depends on closing the known hole in `TODO.md` ("Conversions do not check `const`") at least for `Text`.

Audit result: no binding declares a `Text` return or a `Text` C-struct field today, so nothing currently relies on the reverse direction. Bindings must keep it that way (C strings coming back from C are `const C.Char*`).

Related: a text literal passed straight to a `Char*` target should be emitted as a bare C literal with no header.

### 2.7 Gotcha: every existing `me.name = name` becomes an ownership error

Under the real rules a bare `Text` parameter is a borrow and a `Text` field is an owner, so `init(name Text) { me.name = name }` is rejected ("would leave two owners"). The correct forms are:

```Ez
init(in name Text) { me.name = name }      # caller passes a literal, a fresh Text, or `copy x`
init(name Text) { me.name = copy name }    # callee retains
```

A literal must be accepted wherever a fresh owner is, as well as wherever a borrow is (releasing an immortal is a no-op), so `me.name = "Unknown"` and `Person("Bob")` with an `in` parameter both work with no counting.

Whether assigning a borrowed `Text` to an owner should imply the `copy` is Q6. About 20 sites need migrating either way (`Ez.Problem`, examples, Rain).

### 2.8 Gap: which categories may own a `Text` field

No "Allowed field types" list in [Types.md](Ez.Design/Specification/Types.md) mentions `memory` (there is a Review note). `struct`, `union` and `trait` copy by value and never destruct, so a `Text` owner inside one would be duplicated without a retain and never released. Proposal: owning `memory` fields are allowed in `object`, `entity`, `aspect`, `piece`, `tuple`, `error` and `memory`; not in `struct`, `union` or `trait`. This will surprise people who want a small `struct` with a name in it, so it should be stated loudly in the documentation.

A side benefit: `copy` of an `object` that owns a `Text` just retains it, so object deep copies share their text, and the `_copy` rejection from `TODO.md` goes away for `@shared` types.

### 2.9 Gotcha: implicit conversion to `Text`

`func me::Text { ... }` is a good fit: `Type::value` is already the cast syntax, so this reads as "the cast of `me` to `Text`", cannot collide with a user function, and is callable explicitly as `Text::value`. Three things to settle:

- **It produces an owner.** [TypeMarks.md](Ez.Design/Specification/TypeMarks.md) says "a cast never produces an owner". A conversion that builds text must return a fresh `Text`, so that rule needs an exception for declared conversion functions, with the result following the fresh-owner rules when written explicitly.
- **Implicit use needs a hidden owner.** In `s += thing`, the result of `thing`'s conversion has to live until the concatenation has copied it. That is a compiler-owned temporary. I think this is acceptable as a narrow rule: it exists only inside the lowering of one concatenation, it can never be borrowed by user code, and so it can be destroyed immediately, bypassing the lost list. But it is the first hidden owner in the language, so it is your call (Q7).
- **Numbers should not allocate.** `Int`, `Num`, `Bool` and `Char` are the common case. Their length has a small fixed bound, so the concatenation can format them into a stack scratch buffer and copy from there, with no intermediate `Text`. These would be compiler/runtime built-ins, not `::Text` functions.

Scope of the implicit conversion, recommended: only for an operand of a concatenation whose left end is already a `Text`. Not for arguments (`foo(someInt)` to a `Text` parameter stays an error), and not when the left operand is not text (`1 + 2 + "a"` stays an error rather than guessing). Optional values must be checked first. Formatting options (precision, hex, padding) cannot go through a parameterless conversion and belong to library functions.

### 2.10 Threads: read-only globals must be immortal

The plan says heap types are thread-affine except read-only globals. A literal is immortal, so sharing it is safe. A read-only global that holds a `Text` built at run time is not: another thread's `copy` would write its count. Whatever makes a global read-only must also mark what it holds immortal (and, for a general `@shared` type that owns other `@shared` instances, do so transitively). Nothing to build now, since threads do not exist yet, but the header design must keep an immortal state that can be set at run time. The count-word marker from 2.4 does.

### 2.11 Smaller points

- **Construction of an immutable type.** `init` must be able to write `me.characters`. Rule: an automatically `const` type is writable through `me` inside its own `init` only. All building therefore happens in constructors (`Text(cstring)`, the concatenation primitive, `Text(builder)`).
- **Builder hand-off.** If `TextBuilder` uses the same header layout, turning a finished builder into a `Text` can reuse the allocation instead of copying. Worth keeping possible; not in the first version.
- **Equality and `match`.** `==` on `Text` should compare content (pointer equality as the fast path, then `count`, then `memcmp`). `match` should move from `strcmp` to the same comparison, which is faster and correct with embedded NULs.
- **Allocation.** Every non-literal `Text` is one `malloc`. `memory` has no dead list, so there is no recycling. Size-class freelists in the flex allocator are a possible later optimization; measure first.
- **Literal duplicates.** C compilers will not merge the header-carrying literal structs, so the compiler should emit one per distinct literal per module.
- **Cycles.** Impossible for `@shared` types as long as fields are assigned only in `init` and `init` cannot hand `me` to a field. `Text` has no references at all.
- **C keeping the pointer.** A C function that stores a `char*` past the call outlives the borrow. Same hazard as any pointer passed to C; nothing new.
- **Encoding.** `count` should be bytes of UTF-8, with indexing by byte. `Rune` already exists as `Char8` (Q4).

## 3. Open questions

Each has a recommendation; the implementation plan assumes it.

- **Q1. Attribute name and scope.** `@shared`, `@counted`, `@ImmutableRC`, other? And should the first version accept it on any `memory` type, or only compile it for `Text` plus one test type until it has seen use? *Recommend: general in the compiler, with fields limited at first to value types, a flexible member, and other `@shared` instances.*
- **Q2. Negative header now?** *Recommend yes (2.5), as part of the attribute for types ending in a flexible member.* If a separate attribute is preferred, what should it be called?
- **Q3. Immortal marker.** `next == &Ez__failed` as proposed, or a marker in the count word? *Recommend the count word (2.4): no relocations, one word on the hot path, 8-byte literal headers.*
- **Q4. Sizes and encoding.** 32-bit `refs` and `count` (16-byte heap header, 4 GiB limit) or pointer-sized (24 bytes)? Is `count` bytes of UTF-8? *Recommend 32-bit and bytes.*
- **Q5. Deferral.** When the last owner of a `Text` drops inside a `free { ... }`, is it deferred to the drain like other heap types, or destroyed at once? *Recommend deferred, for one consistent rule that keeps borrows safe, with the fix from 2.1 and a `TextBuilder` for loops.* Destroying at once avoids 2.1 and 2.2 entirely but makes `Text` borrows weaker than every other borrow inside a scope.
- **Q6. Implicit `copy`.** Does `me.name = name` (borrowed `Text` into an owner) imply the retain, or must it be written `copy name`? *Recommend explicit at first: it matches every other owning type and keeps count traffic visible. It is easy to relax later and hard to tighten.*
- **Q7. Conversion to text.** Confirm `func me::Text { ... }` returning a fresh `Text`, the narrow hidden owner inside a concatenation, built-in handling for numbers, and the "left end must already be `Text`" rule (2.9). The alternative that avoids any hidden owner is a sink form, where the conversion writes into a builder the concatenation supplies; it is faster for nested conversions but makes every user conversion more awkward to write.
- **Q8. Concatenation as a compiler-known n-ary operation** (2.3), with allocation failure being `fatal`. *Recommend yes.*
- **Q9. Field rule** (2.8): no owning `Text` in `struct`, `union` or `trait`. Confirm.

## 4. Implementation plan

Each phase ends with its own tests in `Ez.Tests` and leaves the full suite green. Specification files are updated in the phase that changes the rule, and the documentation gets a `Text` page at the end.

### Phase 1: specification

Write the rules before the code, so the open questions are settled in text:

- `Types.md`: the `@shared` attribute under `memory` (automatic `const`, counted, no cycles, field limits), the field rule from 2.8, and remove the two Review notes it answers.
- `Ownership.md`: `copy` of a `@shared` instance retains; drops release; the free-scope rule from 2.1.
- `Memory.md`: header layout, immortal state, lost-list interaction, the negative-header layout.
- `Bindings.md`: an immortal literal binds to a borrow or an owner; everything else unchanged.
- `TypeMarks.md`: one-way `Text` to `const Char*`; conversion functions and the owner exception.
- `Expressions.md`: text concatenation, implicit conversion scope, literal folding.
- `CInterop.md`: C strings in bindings, `Text` in variadics.

### Phase 2: `@shared` on `memory` types (no `Text` yet)

Prove the counting model on a small user type with fixed fields, where failures are easy to read.

- Parser and `Attributes.cs`: the attribute, valid on `memory` only.
- `Ez.z`: a second implicit root beside `Memory` that adds `refs` (or inject the field, as `_lost` is injected).
- `TypeDefine`: the automatic `const` flag, with `me` writable inside `init`. Generate `_copy` as retain-and-return-`me`, and give `_free` the release prologue from 2.1 in front of the existing defer-or-kill dispatch. `_kill` and `Ez__lost_drain` need the "decrement, destroy at zero" step for these types.
- `CopyAction`: allow `copy` on `@shared` memory (it currently requires a value, `object`, `entity` or `tuple`), and skip the flexible-tail rejection.
- `Ez.h`: nothing new is expected beyond what generated code does, unless the drain needs a per-entry flag for counted types.
- Tests: retain and release counts through `copy`, `take`, fields, reassignment, `in`/`out`; revive-inside-a-scope and revive-then-drop (2.1); an `object` owning one and being deep-copied; mutation outside `init` rejected (`Fail`).

### Phase 3: tail-addressed layout

- Lowering of a `@shared` type that ends in a flexible member: the instance pointer addresses the member; fixed fields, allocation, and free adjust by the header size. Contained in `Lowering` (field places, `me(size)` construction, the `freeFlex` call) and the C printer.
- Tests: a user `@shared` byte buffer, fields and elements read back correctly, passed to a C function as a raw pointer.

### Phase 4: the real `Text`

- `Ez-Text.z`: replace the `@extern` declaration with the real type (`count`, `characters[]`), `Text(count)` and `Text(cstring)` constructors (the mockup's second `init` never copies the characters), `count`, comparison.
- Literals: emit one static header-carrying constant per distinct literal per module, immortal; a literal whose target is a `Char` pointer stays a bare C literal. `Literals.cs`, `Lowering.lowerLiteral`, `IrPrinter_C`.
- Binding rule: a literal (and a folded literal expression) is accepted for a borrow and for an owner. `TakeAction` and the fresh-owner checks.
- Conversions: `isTextual` / `isTextPointer` become one-way; `const` enforced for `Text` to `Char*`.
- `match` and `==` on `Text` use count plus `memcmp`.
- Remove the `@extern` exemptions that only existed for `Text` (for example the member-take helper for extern types in `Builder_C-Module.cs`, if nothing else uses it).
- Migrate: `Ez.Problem`, `Ez.IO`, examples, tests, Rain and the bindings (about 20 sites; mostly `in name Text` or `copy`).
- Tests: literals to borrows and owners, immortals never counted, a `Text` built at run time freed exactly once, `Text` to C functions and variadics, `Fail` tests for `Char*` to `Text` and for a fresh `Text` passed to a borrow.

### Phase 5: concatenation

- Resolve: a `+` / `+=` chain whose left end is `Text` becomes one concatenation node. Literal-only chains fold at compile time.
- Lowering: measure, allocate once, copy each operand; allocation failure is `fatal`.
- Tests: chains of 2 to n operands produce one allocation (count them through a test allocator hook or the lost list), `+=`, folding, the `Fail` case `foo("ABC" + name)`.

### Phase 6: conversion to text

- Parser: `func me::Text { ... }` on any type; resolve it as that type's conversion, callable as `Text::value`.
- Built-in formatting of `Int`, `Num`, `Bool` and `Char` operands into a stack buffer inside a concatenation.
- User conversions inside a concatenation through the compiler-owned temporary, destroyed right after the copy.
- Tests: each built-in, a user type, nesting (a conversion that itself concatenates), and `Fail` tests for the cases ruled out in 2.9.

### Phase 7: library and documentation

- `TextBuilder`, then the basics that everything else needs: slicing (allocating), find, starts/ends with, compare, case conversion, number parsing.
- Finish Rain's pending text uses (the `fullPath` fault message in `Rain-Shader.z`, log prefixes).
- `Ez.Design/Documentation`: a `Text` page, and the `struct` field rule called out in `Types.md` and `Ownership.md`.

### Deliberately not in this plan

A borrowed view/slice type, in-place append for uniquely owned text, hashing or interning, size-class recycling of text allocations, builder-to-`Text` hand-off without a copy, and run-time immortalization for read-only globals. Each is noted in section 2 where the design must leave room for it.

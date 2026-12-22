# Plan: `Text` (final) and the assignment rules

Status: **the plan to follow**. Nothing here is implemented yet. It replaces the four proposal files, which stay in the repository as reference only (section 8).

Section 1 is what is decided. Sections 2 and 3 specify `Text` and the assignment rules. Section 4 lists the roadblocks and gotchas found while checking this design. Section 5 is the phased implementation. Section 6 holds the two convenience rules that are deliberately postponed behind a re-evaluation. Section 7 lists the questions still open.

What was checked: statements about the compiler and library were checked against the repository at commit `f2868cb`, three of them with scratch programs (marked "verified"). The `EZTEXT` macro of 2.3 was compiled and run with GCC (`-std=c11 -pedantic`, no warnings); it was not tried with MSVC. Nothing is measured.

## 1. Decisions

1. **`Text` is a `piece`**, modelled like the library collections:

	```Ez
	piece Text {
		var me.string C.Char[]
		var me.count Count
	}
	```

2. **A `ref Text` points at that record**, never at the character buffer. So a buffer is released the moment its last record lets go, with no `free { ... }` deferral. This is what removes the `s += x` memory growth without the user having to know about an inner `free { }`.
3. **The characters of a `Text` are immutable.** Concatenation produces a new value. Mutating a text is banned in safe code. Immutability is what makes sharing a buffer through a count sound, and it matches how text is mostly used. The compiler cannot enforce this yet (roadblock 2), but everything is designed for it.
4. **`TextBuilder` is the mutable tool** for the cases that need one. It owns its buffer alone and is not counted.
5. **Each character buffer has a small header at a negative offset** holding a reference count. `Text` manages it itself, in library code. There is no general-purpose counting and no `@shared` attribute.
6. **The `string` field points directly at a NUL-terminated C string** and is never `nil`, so it is passed to C as it is. (It was called `characters` in earlier drafts; `string` matches the C term.)
7. **A negative count marks a read-only literal.** Literals are emitted with the header in place.
8. **Conversion to text is a constructor**, declared with `impl Text as Foo { init(f Foo) { ... } }` and called implicitly. The cast syntax (`::`) is not used, because a cast never produces an owner and a conversion to text does.
9. **`=` assigns the binding** (option O5 of `PLAN_ASSIGNMENTS.md`): a `var` or `out` holds a value, a `ref` holds an address in every type category, so `=` on a `ref` re-aims it and never stores through.
10. **`x[]` is the "value of" syntax** on both `T*` and `ref`: `x[] = v` stores through, `x[]` reads through. It reuses the `[]` token the lexer already produces.
11. **`piece` and `tuple` can declare `copy`.**
12. **The collections lose their `count` constructors** (done with this plan, see phase 0). `Array` stays zero-filled and is documented as unsafe.
13. **Postponed, to be re-evaluated after using the simple system**: hidden temporary owners (`ref x = "B" + c`) and automatic copies (`me.name = name`). See section 6.

## 2. The `Text` type

### 2.1 Layout

```
buffer:  [ capacity 4 ][ refs 4 ][ characters ... ][ NUL ]
                                 ^ Text.string
record:  { string C.Char[], count Count }          16 bytes
```

- `refs` is a signed 32-bit value:
	- **negative**: a literal. Never counted, never written, never freed.
	- **0**: this record is the only holder.
	- **n > 0**: n other records share the buffer.
- With this encoding the literal test is a sign test and the sole-holder test is a compare with zero.
- `capacity` is the number of characters the buffer can hold, not counting the NUL. It is 0 for a literal. With immutable text it has one use, the append shortcut of 2.2.
- Field order stays as written. Both orders are 16 bytes with no padding, and neither is faster.
- `count` is in the record, so length, emptiness and "lengths differ" never touch the buffer.

### 2.2 The operations

```
retain  (copy):   if refs >= 0 { refs += 1 }
release (fini):   if refs > 0 { refs -= 1 } else if refs == 0 { freeFlex(buffer) }
concat  (a + b):  allocate count(a) + count(b), copy both, refs = 0
```

An increment that overflows 31 bits lands in the negative range and so turns the buffer into an immortal one, which is safe. Do the arithmetic unsigned to avoid C's signed-overflow rule.

**`s += x` means `s = s + x`.** The new value is built, the old buffer is released at once, and the record is updated. A loop of n appends therefore holds at most two buffers at any time. It still copies O(n²) characters in total.

**The append shortcut (accepted, to be benchmarked later).** When `s` is the sole holder (`refs == 0`) and the buffer has room, `s += x` may write `x` after the existing characters and update `count`, growing with `reallocFlex` when needed. No other record can reach that buffer, and any `ref` to `s` sees the new value either way, so no safe code can tell the difference. It makes append loops amortized O(n) with no builder. It lives in `@unsafe` library code behind the `+=` lowering, and it is the only place a `Text` buffer is ever written after construction.

### 2.3 Literals

An expression macro cannot build a literal: a C compound literal inside a function has automatic storage, and the `static` form is C23 and not in MSVC. A declaration macro works:

```c
struct EzTextHeader { uint32_t capacity; int32_t refs; };
struct EzText { char* string; size_t count; };

#define EZTEXT(name, literal) \
	static const struct { struct EzTextHeader header; char string[sizeof(literal)]; } \
		name##_data = { { 0, -1 }, literal }; \
	static const struct EzText name = { (char*)name##_data.string, sizeof(literal) - 1 }
```

- Lowering collects the distinct literals of a module and emits one `EZTEXT(ez_text_N, "...")` each at file scope, before the function bodies. A literal expression then refers to `ez_text_N`. The same literal used twice in a module is defined once.
- **TODO, later:** the same literal in two modules is still defined twice. Making it one definition across the program may need a shared literals translation unit. Not needed for correctness.
- `name##_data` has no pointers, so it is pure read-only data. `name` is the record a `ref` can point at. It carries one load-time relocation.
- `sizeof(literal) - 1` gives the right `count` with escapes and embedded NULs.
- A literal whose target is a `C.Char*` or `C.Char[]` stays a bare C string literal, as today.

### 2.4 Empty text

`Text()` allocates nothing: it points at one static empty literal, so `string` is never `nil` and every `Text` is a valid C string.

The one way to get a zero-filled record is `Array<Text, n>`, whose storage is zeroed. That is why `Array` is unsafe for now (decision 12): it is meant for numeric and nullable items until the compiler can restrict it.

There is no `Text?` owner: an optional piece cannot be an owning field (verified, "Optional inline types require a `ref` local or parameter"). Empty stands in for "none".

### 2.5 Ownership rules in the simple system

`Text` follows the ordinary piece rules, with no exceptions:

| Code | Meaning | Cost |
|---|---|---|
| `func greet(name Text)` | borrow | nothing |
| `var s Text = "ABC"`, `me.name = "Unknown"` | owner pointing at the literal | two stores |
| `ref x = "A"`, `greet("A")` | borrow of the literal's static record | nothing |
| `me.name = copy name` | share the buffer | one increment |
| `init(in name Text) { me.name = name }` | move | 16-byte copy |
| `var s = a + b + c` | one allocation, three copies | |
| `s += x` | `s = s + x`; the old buffer is released at once | a new buffer, or in place with the shortcut |
| `var t Text = foo` | conversion through `impl Text as Foo` | the conversion's cost |
| `me.name = name` (from a borrow) | **error**: write `copy name` or take it `in` | |
| `greet(a + b)`, `ref x = a + b` | **error**: a fresh owner needs an owner. Assign to a `var` first. | |

The last two rows are what section 6 would relax.

### 2.6 Immutability

- Nothing outside `Text`'s own constructors, `copy` and `fini` writes `string`, `count` or the buffer. `Text` has no mutating functions.
- A `var` text can still be reassigned (`s = other`, `s += x`). That replaces the value in the record. It does not change a buffer anyone else holds.
- Because nothing can write through a borrow, a literal's static record can be lent to any function with no further rule.
- Enforcement needs a compiler feature that does not exist yet (roadblock 2). Until it does, the rule holds by convention: the library exposes no mutators, and user code that assigns `text.string` or `text.count`, or writes a character through `text.string`, is wrong.

### 2.7 `TextBuilder`

A separate mutable `piece` (`string`, `count`, `capacity`) with `append`, `reserve` and `clear`. It is a sole owner, has no count, and its `copy` duplicates the characters. If it allocates its buffer with the `Text` header in front, `Text(builder)` can take the buffer over without copying and leave the builder empty. With the append shortcut most code will not need it. It remains the tool for editing in the middle, for reuse of one buffer across many texts, and for formatting.

### 2.8 Conversion to text

```Ez
struct Foo { ... }
impl Text as Foo {
	init(f Foo) { ... }       # Construct a `Text` from a `Foo`.
}

func usage(f Foo) {
	var x Text = Text(f)      # explicit
	var y Text = f            # implicit
	var z Text = Foo()        # implicit
}
```

- `impl Text as Foo` adds a constructor to `Text` from outside `Text`'s module. Today a cross-module `impl` cannot add an `init`. The exception is for `Text`, or for any type marked with a tentative `@autoInit` attribute (construction, not a cast).
- The constructor is visible under the `impl` visibility rule of `PLAN_MODULES.md` (decision 5 there): in the module that wrote it and its children, in modules that say `using` it, and through a named path.
- **Implicit call:** where a `Text` owner is expected and the value's type has a visible conversion, the compiler calls it. That covers a `var` or field of type `Text`, an `in` argument, an `out` return, and an operand of a concatenation whose left end is already a `Text`.
- It is not implicit for a borrowing parameter (`greet(foo)`): the result is a fresh owner with nowhere to live. That case belongs to section 6.
- `Int`, `Num`, `Bool` and `Char` get their conversions from the library. Inside a concatenation the compiler may format them straight into the result, without an intermediate `Text`.
- A reading note: in `impl Type as SomeTrait` the name after `as` is what the type is seen as, and in `@as(Target)` it is the conversion's target. Here it is the source. The plan keeps the syntax as given; question F5 records the mismatch.

### 2.9 C interop

- `Text` to `const C.Char*` and `const C.Char[]`: implicit, and it is the `string` field passed as it is. Nothing is checked on the C side, as with any pointer handed to C.
- `C.Char*` to `Text`: explicit only, `Text(cstring)`, which copies. The two-way conversion of today (`TypeName.isTextual`, `isTextPointer`) must go, since a C string has no header.
- **C variadics.** A variadic slot has no declared type to convert to, so the conversion above does not reach it. A general attribute covers it: `@toParam` marks the member the compiler passes when a value of the type appears in a `...` position. `Text` declares `var me.string C.Char[] @toParam`, so `IO.write("%s", name)` passes `name.string`. The attribute is valid on a field or on a function without parameters, and a type has at most one. Without it, a `Text` in a variadic position would pass a pointer to the record and print garbage silently.

## 3. Assignment rules

### 3.1 `=` assigns the binding

| Binding | Holds | `x = v` |
|---|---|---|
| `var`, `out` | a value or an owned instance | assigns the value, or replaces the owner |
| `ref` and weak `ref`, in every category | an address | re-aims it. Never stores through. |
| `T*` | an address | re-aims it (as today) |
| `me` | the instance; re-aimed only inside an `@unsafe` `init` | in a `struct`, assigns the whole value |
| a place (`a.b`, `list[i]`, `p[]`) | the field, element or pointee | assigns it |

Changes from today:

- A `ref` of an inline type (`struct`, `enum`, `union`, `piece`) is re-aimed by `=`. Today it stores through (introduced with the first `ref` commit, `ce28a1c`, and never specified).
- `r += 1` and the other compound assignments on a `ref` of a value type become errors, for the same reason `r = r + 1` is one. Use `r[] += 1`.
- The null store through an optional inline `ref` (`ref o Point? = nil` then `o = a`) disappears: it is now a rebind.
- Generic code stops changing meaning with its type argument.

### 3.2 `x[]`, the value a reference points at

- `p[]` on a `T*` is the pointee. `p[] = v` stores through, `var v = p[]` reads through, `p[] += 1` updates it.
- Each `[]` crosses exactly one `*` level: for `pp Int**`, `pp[]` is an `Int*` and `pp[][]` is the `Int`.
- **Also on a `ref` of an inline type** (confirmed): `r[] = v` assigns the value `r` points at. This gives one spelling for "write through" on every reference, covers loop variables that are yielded by reference (`for item = list.each() { item[] = 0 }`), and makes `out` parameters of value types a separate, optional feature. For a `ref` to a `piece` it replaces the piece: the old value is dropped, the new one moved in.
- Not on a `ref` of a heap type: an instance is not a value, and the "reconstruct in place" reading is dropped.
- Not on a `T[]`: write `a[0]`. An empty index on an array pointer would be a second spelling of the same thing.
- It cannot collide with a user index operator, which takes exactly one index.
- Implicit reads through `T*` stay (`var v Int = p`), so no existing code breaks. `p[]` is required only for a store, and wherever the choice between the address and the value matters.

Casts, the point to double-check that did turn up an issue:

- `UIntPtr::p` is the address and `UIntPtr::(p[])` is the pointee's value. A cast takes its operand as written and never dereferences on its own. This needs stating in [TypeMarks.md](Ez.Design/Specification/TypeMarks.md), because instance levels are otherwise implicit.
- `UIntPtr::(a[0])` on an array pointer is the **value** of element 0 converted to `UIntPtr`, not its address. An element yields its address only when the target is an instance pointer. The address as an integer is `UIntPtr::(T*::a[0])`.
- The cast syntax is `Type::value`, so "as a pointer" is `T*::p` and `T*::(a[0])`, not `T*(...)`, which is constructor syntax.

## 4. Roadblocks and gotchas

Roadblocks need work before `Text` can exist as designed. Gotchas need a rule, a test or a line of documentation.

### Roadblocks

1. **`piece` and `tuple` cannot declare their own `copy`.** Since `689a3f6`, `copy` of a type that owns raw memory is a compile error, and so is `copy` of any type that owns one in a field. So without a user-written copy, `copy text` is rejected and every `object` with a `Text` field becomes uncopyable. The generated `_copy` of an owner must call the field's user copy. Decided: add it to both (phase 2).
2. **Immutability cannot be enforced yet.** A field of a `piece` is writable from anywhere, and nothing marks a type as read-only outside its own constructors. The feature needed is small in concept: a type flag under which fields are writable through `me` only inside the type's own `init`, `copy` and `fini`, and `@unsafe` code. Until it exists the rule holds by convention (2.6). It should land before user code depends on `Text`, because a write to a shared or literal buffer corrupts other holders or faults.
3. **Cross-module `init` and implicit construction** for `impl Text as Foo` (2.8). Three pieces: an `impl` in another module may add an `init` to `Text`; the `impl` visibility rule of `PLAN_MODULES.md` phase 4, which is not implemented yet; and the implicit call during assignment, argument and operand checking.
4. **Fresh operands inside a concatenation.** `a + foo + b` converts `foo` to a fresh `Text`, which must live until its characters are copied. The compiler holds it in a temporary inside the lowering of that one concatenation and releases it right after. User code can never borrow it. This is a narrow hidden owner, and it is needed in the simple system, not only in section 6. The alternative is to require every operand to be a `Text` already, which makes `"x = " + n` impossible.
5. **`x[]` in expressions.** The lexer already produces `[]` as one token; the expression parser rejects it today (verified, "Unexpected token - ArrayPtr"). Reuse the token as an empty index after an expression.
6. **`@toParam` for C variadics** (2.9). Required before any existing `IO.write` call with a `Text` argument is migrated.

### Gotchas

7. **A `ref` to a record that moves.** `ref r = a; var b = take a; use(r)` compiles (verified again at `f2868cb`), and `r` then reads a stale record. A live `ref` to an `out` local or `in` parameter must block `take` of it.
8. **A `ref` to a list element across growth.** `ref t = names[i]` points into the item array, and `names.add(x)` reallocates it. `free { ... }` does not cover this. Check it inside one function; document it for calls. The same holds for every `List` of inline items today.
9. **A borrow follows the variable, not the value.** A `ref` to `bob.name` sees the new name after `bob.name` is assigned. The characters it saw before are gone, not changed. It is memory-safe, and it is ordinary aliasing, but it is not a snapshot. To keep a value, `copy` it (one increment).
10. **`s += s` with the append shortcut.** Growing in place can move the buffer the right-hand side points into. Read the source after the growth decision. Needs its own test.
11. **Chained `+`.** A fresh owner cannot be a receiver, so `a + b + c` needs the compiler to treat a `+` chain on `Text` as one n-ary operation: measure all operands, allocate once, copy each. It is allowed where the result goes to an owner. Allocation failure there is `fatal`, since operators must be total.
12. **Every `me.name = name` becomes an error** in the simple system (about 20 sites in `Ez.Problem`, the examples and Rain), to be rewritten with `copy` or `in`. This is the cost section 6 would remove.
13. **Global text.** A global initialized with a constructor call is rejected today ("initializer is not constant"). A global initialized with a literal must lower to the static record's contents, which is a constant.
14. **`capacity` and `refs` are 32 bits**, which caps a text at 4 GiB (question F3).
15. **Counts are thread-local.** Immutability means a `Text` could later be shared read-only between threads by making its buffer immortal (a negative count), which the encoding already allows. Counting across threads is not planned.
16. **The four existing stores through a `ref`** in the Astroids example (`updateHits`) and four test lines change spelling under 3.1. The nine `me = value` lines in `struct` code and all indexed assignments are unaffected.

## 5. Implementation plan

Each phase ends with its own tests in `Ez.Tests` and a green suite. The specification changes in the phase that changes the rule, and the documentation follows it.

### Phase 0: collection constructors (done with this plan)

- `List`, `Many` and `Some` no longer have constructors that take a `count` of zeroed items. `List` and `Many` have `init()` and `init(capacity Count)`; neither zeroes memory. `Some` holds no spare memory, so it has only `init()`.
- `Cache` no longer zeroes its storage. `Array` still does, and is documented as unsafe.
- `TODO.md` carries the note on restricting a generic parameter to zeroable types, as a general type-class restriction and not an `Array` rule.

### Phase 1: assignment rules

Independent of `Text`, and first because `Text` code should be written under the final rules.

- `Lowering.lowerAssignment` and `FreeScope.validateRefEscape`: a `ref` re-aims in every category.
- Compound assignment on a `ref` of a value type is an error that suggests `x[]`.
- Parser: the `[]` token after an expression is an empty index. Resolve and lowering: `x[]` as a place and a value on `T*` and on a `ref` of an inline type; one level per `[]`; errors on `T[]`, `Void*` and heap `ref`.
- Casts take the operand as written (3.2).
- Migrate the 8 affected lines. Update `Bindings.md` (`ref`), `TypeMarks.md` ("Pointers bind, they do not store" gains the `x[]` form), `Expressions.md`, and the documentation pages.
- Tests: each row of 3.1 and 3.2, a generic function specialized on a `struct` and on an `object`, the former null store, `Fail` tests for `r += 1` and `a[]` on an array.

### Phase 2: piece prerequisites

- A user-written `copy` member on `piece` and `tuple` (question F1 for the syntax), called by `copy value` and by the generated `_copy` of any owner that holds one. The raw-memory rejection stays for types without one.
- The `take` check of gotcha 7.
- The read-only type flag of roadblock 2, if it is ready. `Text` does not wait for it, but phase 4 should not finish without it.
- Already done and relied on: dropping the old value when a piece field is replaced (`509860f`), the raw-copy rejection (`689a3f6`), collection cleanup and the `[]` and `[]=` operators.
- Tests: a piece that owns a `malloc` buffer and counts frees through `copy`, an object that owns it and is copied, the new `Fail` cases.

### Phase 3: the `Text` piece

- `Ez-Text.z`: the record; the header accessors; `init()`, `init(cstring)`; `fini`; `copy`; the concatenation primitive; comparison; the append shortcut.
- Still named apart from the current `@extern` `Text` until phase 4 switches over, so the suite stays green.
- Tests: sharing through `copy`, release at zero, a literal never counted or freed, allocation and free counts, self-append.

### Phase 4: literals, conversions to C and the switch

- `EZTEXT` in `Ez.h`; per-module literal collection with one definition per distinct literal (`Literals.cs`, `Lowering.lowerLiteral`, `IrPrinter_C`); bare C literals for `Char` pointer targets; literal globals (gotcha 13). Add the cross-module duplicate note to `TODO.md`.
- A literal binds to an owner and to a borrow.
- Conversions become one-way; `@toParam`; `match` and `==` compare `count` then `memcmp`.
- Replace the `@extern("char")` declaration, remove the `@extern` exemptions that existed only for `Text`, and migrate the roughly 20 sites.

### Phase 5: concatenation

- A `+` or `+=` chain whose left end is a `Text` becomes one n-ary node; literal-only chains fold at compile time.
- Only where the result has an owner (`var s = a + b`, `me.name = a + b`, `s += a + b`, an `in` argument, an `out` return).
- Tests: one allocation per chain, folding, two live buffers at most in an append loop, the `Fail` cases `greet(a + b)` and `ref x = a + b`.

### Phase 6: conversion to text

- `impl Text as Foo { init(f Foo) { ... } }`: cross-module `init` for `Text`, visibility through the `PLAN_MODULES.md` rule (its phase 4 must land first), explicit `Text(f)`.
- Implicit construction at the sites listed in 2.8, with the concatenation temporary of roadblock 4.
- Library conversions for `Int`, `Num`, `Bool` and `Char`, and the direct formatting of those inside a concatenation.
- Tests: explicit and implicit forms, a conversion that is not visible (`Fail`), a conversion to a borrowing parameter (`Fail`), nesting.

### Phase 7: library and documentation

- `TextBuilder` (2.7), then find, starts and ends with, case conversion, number parsing, and a borrowed view type (pointer and count) for slices.
- The element-borrow check of gotcha 8.
- `Ez.Design/Documentation`: a `Text` page that states immutability, gotchas 8 and 9, and the `copy` / `in` guidance.

### Phase 8: re-evaluation

Stop here and use the simple system in Rain and the examples. Then decide on section 6 with real code in hand. Things to look at: how many `copy` and "assign to a `var` first" lines were written and whether they read as noise or as useful information, how often a fresh text is wanted as an argument, and whether any mistake was made that the explicit forms caught.

### Phase 9 (only if phase 8 says so): temporary owners and automatic copies

Section 6.

## 6. Postponed: the two convenience rules

Both are independent of the layout and the counting, and both can be added later without breaking a program written under the simple rules.

- **Temporary owners.** `ref x = "B" + c` and `greet("B" + c)` would create a hidden `var` that owns the fresh text, in lowering. For a `ref` declaration it lives as long as the `ref`'s scope. For an argument it lives to the end of the statement, and it is refused when the call returns a borrow, which could point into the temporary. [Bindings.md](Ez.Design/Specification/Bindings.md) ("the compiler never creates hidden temporaries to hold an owner") gains a stated exception.
- **Automatic copies.** Assigning a borrowed `Text` to an owner (`me.name = name`, `var s = name`) would imply `copy`. It is defensible only because the copy is one increment.

If they are adopted, the aim is to make them type attributes and not `Text` rules, with tentative names:

- `@autovar`: a fresh owner of this type bound to a borrow gets a hidden owner.
- `@autocopy`: a borrow of this type assigned to an owner is copied.

`@autocopy` should be accepted only on a type whose `copy` is constant-time, or it hides allocations. The argument for keeping the explicit forms is the one already made: `in`, `out` and `copy` are the fastest spellings and show exactly where memory work happens.

## 7. Open questions

None of these blocks phases 0 to 2. Each has a recommendation that the plan assumes.

- **F1.** The syntax of a user-written copy on a `piece` or `tuple`: a `copy() { ... }` member beside `init` and `fini`, running on the new record with the source available? *Recommend that shape.*
- **F2.** Literal records for borrows: static, as in 2.3, or built on the stack at the use (no relocation, two stores per use)? *Recommend static.*
- **F3.** Header size: 8 bytes with 32-bit `capacity` and `refs` (4 GiB limit), or 16 bytes with pointer-sized fields? *Recommend 8.* For short texts it saves an allocator size class.
- **F5.** `impl Text as Foo` reads against the direction of `impl Type as Trait` and `@as(Target)` (2.8). Keep it, or spell the source differently (for example `impl Text from Foo`)? *No strong recommendation; it is a naming point.*
- **F6.** How immutability will be enforced (roadblock 2): a type flag, or field-level read-only access outside the type? Needed before phase 4 finishes.

Answered on 2026-12-22 and folded in: the append shortcut is accepted; variadics use `@toParam`; the field is named `string`; `x[]` applies to `ref` as well as `T*`; `piece` and `tuple` get `copy`; `Text` is immutable with a separate `TextBuilder`; conversion uses `impl Text as`; the collections lose their `count` constructors.

## 8. The earlier plan files

These stay for reference. Each is a proposal, and each is now wrong in the places listed.

| File | What it proposed | Where it no longer holds |
|---|---|---|
| [PLAN_TEXT.md](PLAN_TEXT.md) | `Text` as an immutable counted `memory` type with a `@shared` attribute | The type category, deferral in `free { ... }`, `@shared`, the `next` header word, conversion through `func me::Text`. Still useful: the C interop and concatenation analysis (2.3, 2.6). |
| [PLAN_TEXT_RC.md](PLAN_TEXT_RC.md) | `Text` as a counted value type, compared with the above | Its recommendation (keep the `memory` design). Still useful: the site-by-site cost table. |
| [PLAN_TEXT_PIECE.md](PLAN_TEXT_PIECE.md) | `Text` as a `piece`, the basis of this plan | Its header encoding (`refs == 0` immortal, `refs == 1` sole holder; now negative and 0), its mutable `Text` that doubles as the builder, its copy-on-write test, its sink-form conversion, the prerequisites it lists as missing that have since landed, its condition on `=>`, and its recommendation to imply `copy` from the start. |
| [PLAN_ASSIGNMENTS.md](PLAN_ASSIGNMENTS.md) | `=` against `=>` and `:=` | Its recommendation (the `=>` split). Section 10 (O5) is what was adopted, with `p[]` added here. |

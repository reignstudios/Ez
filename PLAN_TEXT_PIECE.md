# Plan: `Text` as a `piece` (third alternative)

> **Proposal only, superseded.** The plan to follow is [PLAN_TEXT_FINAL.md](PLAN_TEXT_FINAL.md). This file is kept for reference and is incorrect in places; section 8 of that file says where.

Status: **draft for review, comparison document**. Nothing here is implemented. It stands beside [PLAN_TEXT.md](PLAN_TEXT.md) and [PLAN_TEXT_RC.md](PLAN_TEXT_RC.md) and uses their section numbers as reference points ("A 2.1" is section 2.1 of `PLAN_TEXT.md`, "RC 6a" is section 6, item (a) of `PLAN_TEXT_RC.md`). The assignment question (`=`, `=>`, `:=`) has its own file, [PLAN_ASSIGNMENTS.md](PLAN_ASSIGNMENTS.md).

The three designs are named:

- **Design A, borrow-first** (`PLAN_TEXT.md`). `Text` is an immutable, counted heap `memory` type. A borrow points at the buffer. Deferral in `free { ... }` keeps borrows safe.
- **Design B, value-first** (`PLAN_TEXT_RC.md`). `Text` is a value backed by a counted buffer. The compiler decides where the count moves.
- **Design C, piece-first** (this file). `Text` is a `piece`, like `List`: an inline record (`characters`, `count`) that owns a raw character buffer. A `ref Text` points at the record, never at the buffer. The buffer is not on any lost list.

What is checked and what is not: statements about the Ez compiler and library were checked against the repository, and four of them with small scratch programs whose generated C I read (section 2). The scratch programs were compiled to C but not run. Statements about other languages are from memory. No cost in this file is measured.

## 0. Verdict first

1. **The idea holds, and it does solve the memory-pressure problem the way you expect.** Because every safe reference points at the record and not at the buffer, the buffer can be freed or grown the moment its record lets go of it. No deferral is needed, so A 2.1 (revive) and A 2.2 (the O(n²) hold) cannot occur. `s += x` appends in place.
2. **It is not free of hazards. It moves them.** In A the danger is "the buffer died under a borrow", and `free { ... }` covers it. In C the danger is "the record moved or died under a borrow": an element of a growing `List<Text>`, or a local that was moved with `take`. `free { ... }` does not cover those, because the storage involved is a raw array or a stack slot. This is the same weakness every `List<struct>` has today. It needs two local compile-time checks (3.2, 3.3).
3. **"Exactly like `List`" is not a finished pattern yet.** Verified: the library collections have no `fini`, `add` is a stub, the compiler-generated `copy` of a piece duplicates a raw pointer without duplicating the buffer, and replacing a piece held in a field does not drop the old one. `Text` would be the first piece to complete the pattern. That is good for `List`, but it is prerequisite work (3.1).
4. **Your counted-internals idea fits C better than it fits A or B, and it needs no proofs.** Put the count in the buffer header. `copy` of a `Text` increments it. A write tests "am I the only holder" and copies the buffer first when not. Safety comes from that run-time test (one load and compare per mutating call), so the compiler never has to prove anything. The "select locations" then become pure optimizations (moves, skipped tests), and the fallback to a real copy happens exactly once, at the first write to a shared buffer (section 4).
5. **Design C with a counted buffer gives B's run-time behaviour with A's source rules.** Buffers are freed at once and counted only on `copy` and drop (as in B), and nothing is inferred (as in A). The price is a 16-byte `Text` instead of an 8-byte pointer, one extra load to reach the characters through a borrow, and borrows that see later changes to the variable they point at.
6. **Recommendation: Design C with the counted, copy-on-write buffer, on two conditions.** A piece must be able to declare its own `copy`, and a `ref` must be re-aimable (see [PLAN_ASSIGNMENTS.md](PLAN_ASSIGNMENTS.md)). This replaces my recommendation in `PLAN_TEXT_RC.md` section 6. The reason is in section 7.

## 1. Design C as understood

1. `Text` is a `piece`. It is stored inline in its owner (a local, a field, a global, an element), borrowed by default as a parameter and a return, and moved with `in`, `out` and `take`.
2. A `ref Text` (and a plain `Text` parameter) is a pointer to that record. Reading the characters through it is two loads: record, then buffer.
3. The record owns one raw buffer from `Ez.RAM`. The buffer is released by `Text`'s `fini`. It is never registered with a `free { ... }` scope.
4. `Text` is mutable, so it is also the "TextBuilder". Appending grows the buffer in place.
5. Wanted: sharing of the buffer between several `Text` records through a count, in some form (section 4).

### 1.1 Layout used in the rest of this file

```
buffer:   [ refs 4 ][ capacity 4 ][ characters ... ][ NUL ]
literal:  [ 0    4 ][ 0        4 ][ characters ... ][ NUL ]     static, read-only
piece:    { characters Char[], count Count }                    16 bytes; a `ref Text` points here
```

- The buffer is A's buffer with `next` removed (the layout RC 6c arrived at) and `capacity` in the place of `count`. `count` moves into the record.
- `refs == 0` means immortal (literals). `refs == 1` means this record is the only holder and may write. Anything else means shared.
- `characters` is never `nil`: an empty `Text` points at one shared static empty literal. So every `Text` is a valid NUL-terminated C string, and `Text` to `const C.Char*` is one field load.
- A literal has no pointers in its header, so it sits in pure read-only data with no load-time relocation (the concern of A 2.4).
- Without counting (option S0 in section 4) the header is only `capacity`, or `capacity` moves into the record.

## 2. What was checked

| Claim | How | Result |
|---|---|---|
| A default (plain) piece parameter can mutate the caller's piece | `Ez.Tests/Pass/Ownership/PieceLocals.z` (`bump`) | True. Borrowed pieces are writable unless `const`. |
| Replacing a piece **local** builds the new value first, drops the old, then commits | scratch program, generated C | True: `init(&tmp, a.count + 2); free(&a); a = tmp;`. So `s = Text(s, "x")` is safe. |
| Replacing a piece held in a **field** drops the old one | scratch program, generated C | **False**: `h->buf = tmp;` with no drop. Matches the open item in `TODO.md` ("Inline owners held in a field still store without a drop"). The old buffer would leak. |
| `copy` of a piece duplicates what it owns | scratch program, generated C | **False for raw pointers**: the generated `_copy` copies the pointer, and both records are then finalized. With a `fini` that frees the buffer this is a double free. |
| A fresh piece can be stored through a `ref` | scratch program | Rejected: "The owned result of `Buf` must be assigned to an owning binding". |
| A `ref` to an `out` piece local is invalidated when the local is taken | scratch program, generated C | **Not checked by the compiler**: `ref r = a; var b = take a; show(r)` compiles, and `r` points at the stale record. |
| An optional piece can be an owning field (`var me.name Text?`) | scratch program | Rejected: "Optional inline types require a `ref` local or parameter". |
| The library collections are complete pieces | `Ez.Library/Ez-List.z`, `Ez-Some.z`, `Ez-Many.z`, `Ez-Array.z`, `Ez-Cache.z` | None declares a `fini`. `add` and `removeAt` are stubs. |
| `MutationAnalysis` knows which functions mutate a parameter | `Ez.Compiler/Syntax/Actions/MutationAnalysis.cs` | It tracks receivers (`me`) only. |
| A reassigned target is built in a temporary first | [CallingConventions.md](Ez.Design/Specification/CallingConventions.md), "Destinations" | True, so an argument that aliases the target is read before the target is overwritten. |

## 3. Validation: flaws and gotchas

### 3.1 Prerequisites: the piece machinery `Text` needs does not exist yet

Four gaps, all verified in section 2. Each is general piece work that `List` needs too.

- **A piece cannot declare its own `copy`.** The generated one is field-by-field, which is wrong for any piece that owns a raw buffer. **Fix:** allow a `copy` body on a `piece` (and probably `object`), beside `init` and `fini`. Until a piece declares one, `copy` of a piece that has a raw pointer field and a `fini` should be a compile error, not a double free.
- **Replacing a piece field does not drop the old value.** **Fix:** the open `TODO.md` item. Without it every `me.name = ...` after the first leaks a buffer.
- **No optional owning piece.** `var me.title Text?` is rejected. For `Text` this is acceptable: an empty text is free (it points at the static empty literal), so "no text" is `count == 0`. If `nil` must be distinguishable from empty, `characters == nil` can serve as the `nil` state later without growing the record.
- **Collections do not destroy or copy their elements.** A `List<Text>` needs `List.fini` to finalize each element and `List.copy` to copy each. Out of scope here, but `Text` in a collection is not usable before it.

### 3.2 Flaw: a borrow of a record that moves

A `ref Text` is only as stable as the storage of the record. Three ways the record moves:

- **`take` or an `in` move of a local.** Verified: `ref r = a; var b = take a; use(r)` compiles. `r` then reads a stale `characters` pointer, which dangles as soon as `b` grows or drops. In Design A the same code is harmless, because moving an owner moves a pointer and the instance stays where it is. **Fix:** a function-local check: a live `ref` to an `out` local or `in` parameter blocks `take` of it (or the `ref` is dead after the `take`). The state needed is already in `TakeAction`.
- **Growth or removal in a container.** `ref t = names[i]` points into the item array. `names.add(x)` reallocates it. A scope does not help, since the array is raw storage. In A, `names[i]` yields the element's own pointer, which survives the reallocation. **Fix:** the general rule every growable collection of inline elements needs: no mutating call on a collection while a `ref` to one of its elements is live. It can be checked inside one function with `MutationAnalysis`. It cannot be checked through a call, so the documentation must state it.
- **ECS storage.** A `Text` in an `aspect` moves when a slot is swap-removed. Entity destruction is deferred inside a scope, so this is covered there and not outside, as today.

This is the real cost of Design C. It is the cost `List<struct>` already carries, now applied to the most common type in a program.

### 3.3 Gotcha: a borrow follows the variable, not the value

```Ez
func rename(p Person, name Text)
{
	p.name = Text("Sir ", name)   # new value is built first, then the old buffer is freed
	IO.write("%s", name)          # prints "Sir Bob" when called as rename(bob, bob.name)
}
```

In A this example is a use-after-free outside a `free { ... }` (`PLAN_TEXT_RC.md` section 2). In C it is memory-safe everywhere, because `name` points at the field and the field is still there. But the parameter changed under the function. That is ordinary aliasing, the same as passing a `List`, and it is the semantic price of freeing buffers at once.

Consequences:

- A function cannot assume a borrowed `Text` is stable across a call that might write its source. An iterator over characters must re-read `count` and `characters` each step, unless the compiler proves the body does not mutate the text.
- A mutable `Text` must not be used as a map key while the map holds it by reference. The map must own its keys.
- Self-aliasing in the library: `s += s`, or appending a view of `s` to `s`, must read the source after growth has been decided and from the right buffer. A classic, and a required test.

### 3.4 Gotcha: literals and mutating callees

`foo("ABC")` needs a record for the literal. Two ways:

- A static constant record per distinct literal per module (16 bytes and one relocation each; nothing executed at the call).
- A record materialized on the stack at the call (two stores; no data, no relocation).

Either way the callee must not write it. With a static record a write faults. With a stack record a write would allocate a buffer that nothing frees. Because a plain piece parameter is writable today, something must stop this:

- **Inferred (recommended first):** extend `MutationAnalysis` from receivers to borrowed piece parameters. A literal, or any `const Text`, binds to a parameter only if the callee does not mutate it. Function values, `trait` functions and `@extern` functions have no body to analyse, so they must say `const Text`.
- **Declared:** a plain `name Text` parameter is read-only and `ref name Text` is the writable borrow. This mirrors `struct` (plain cannot affect the caller, `ref` can) and makes the rule visible in the signature, but it changes how every piece parameter reads, `List` included. It is your call (question P4).

A literal bound to an owner (`me.name = "Unknown"`) costs nothing: the record points at the static buffer, and dropping it is a test of `refs`.

### 3.5 Performance gotchas

- **Size.** A `Text` field is 16 bytes, not 8. An object with four names is 32 bytes larger. In exchange `count` is read without touching the buffer, so comparing texts of different length, or testing for empty, never leaves the record.
- **Double load through a borrow.** A borrowed `Text` reaches its characters in two dependent loads. The record is usually hot (a stack slot, or the object being worked on), so this is small, but it is not zero, and A has one load.
- **Reloads.** Because a borrowed `Text` may change, the C compiler must reload `characters` and `count` after any opaque call or any store through a `Char` pointer. A's immutable buffer lets the Ez compiler keep them in locals.
- **Returns and moves.** A fresh `Text` is returned through a hidden destination (16 bytes written), and `in` moves copy 16 bytes. A returns a pointer in a register.
- **The uniqueness test** (with counting): one load of the header and a compare per mutating call. Not per character when appending a whole operand.
- **A hidden O(n) at the first write to a shared buffer.** `s += x` copies `s` once if `s` is shared or a literal. It is the copy the program would otherwise have made at the `copy`, moved to the write.
- **No substring views of type `Text`.** A slice has no header, so, as in A 2.5, parsing code needs a separate borrowed view type (pointer and count).

What C gains that A and B cannot have: amortized O(n) append with one live buffer, no lost-list registration for text, immediate release, and room for a small-text optimization later (a record that stores up to 15 bytes inline and allocates nothing). The last one is only possible because the record is inline. It would make the conversion to a C string a branch, so it should be measured before it is chosen, but the library should not expose `characters` as a public field, to keep it possible.

### 3.6 C interop

- `Text` to `const C.Char*` and `const C.Char[]`: implicit, one field load. The reverse is explicit (`Text(cstring)` copies), as in A 2.6.
- **C variadics.** `IO.write("%s", name)` passes whatever `name` lowers to. In A that is the character pointer and it just works. In C it is a pointer to the record, and `printf` prints garbage. The compiler must lower a `Text` argument in a variadic position to its `characters`, as a compiler-known conversion. This is a required rule, not a nicety.
- A `const C.Char*` taken from a `Text` is invalidated by the next write to that text, like `c_str()` in C++. Raw pointers are unsafe by category, so this is a documentation point.

### 3.7 Concatenation, temporaries and conversions get simpler

- **Chained `+` (A 2.3).** Still a compiler-known n-ary operation, but with a mutable target the lowering is plain: `s += a + b + c` reserves once and appends three times, with no intermediate. `var s = a + b` constructs with the summed capacity, then appends. Literal-only chains fold at compile time.
- **Temporaries (RC 6b).** `foo("ABC" + name)` needs a holder for the fresh text. In C it is a stack record, finalized at the end of the statement. There is no lost list involved and nothing to revive, so the two limits of RC 6b reduce to one: not when the call returns a borrow.
- **Conversion to text (A 2.9).** The "sink" form that `PLAN_TEXT.md` Q7 called awkward becomes the natural one: a conversion appends to a `Text` it is given. `s += thing` calls it with `s` as the sink. No fresh owner, no hidden owner, and nested conversions append to the same buffer. Numbers are formatted straight into reserved tail space, without a scratch buffer.

### 3.8 Threads

Counts stay thread-local, as in A 2.10. Literals are immortal and shareable. C is weaker than A in one way: an immutable A text can be made immortal and shared read-only between threads, while a mutable C text can only be sent (when unique) or deep-copied. If cross-thread sharing of run-time text becomes important, that would be a reason to keep an immutable type beside this one.

## 4. Counted internals: the options

Your question: can `me.name = name` share the internal buffer through a count in select places, and fall back to a copy when safety cannot be proven or memory pressure threatens?

The key observation is that **in Design C a count on the buffer is safe everywhere without any proof.** An uncounted pointer to a buffer never exists in safe code. Every safe reference goes through a record, and every record holds a count. A `ref Text` is uncounted, but it points at a record, not at the buffer. So "the count reached zero" really means nobody can reach the buffer, and it can be freed at once. This is the property B has to establish by analysis and A cannot establish at all (RC section 4: in A "count is 1 proves nothing"). C has it by construction.

That turns "fall back to copy when it cannot be proven safe" into a run-time rule that is always correct, and leaves the compiler only optional work.

| Option | `copy` of a `Text` | Write to a `Text` | Language support needed |
|---|---|---|---|
| **S0, none** | allocate and copy characters | in place | piece `copy` body |
| **S1, immortal literals** | S0, but free for a literal | first write to a literal copies it | S0 plus the literal header |
| **S2, counted buffer, copy-on-write** (recommended) | increment `refs` | in place when `refs == 1`, else copy first | same as S1; the count is written in `Ez-Text.z` |
| **S3, a general `@shared` buffer type** | generated retain | generated uniqueness test | the `@shared` attribute of `PLAN_TEXT.md` phase 2, plus a "unique" test |

### 4.1 S2 in detail

- **Retain** (`copy`): `if (refs != 0) ++refs`. **Release** (`fini`): `if (refs != 0 && --refs == 0) freeFlex(buffer)`.
- **Write:** `if (refs != 1 or count + n > capacity) makeRoom(n)`. `makeRoom` grows in place when the record is the only holder, and otherwise allocates a new buffer, copies, and releases its share of the old one.
- **Where the count moves:** on `copy` and on dropping an owner. That is A's list exactly. Borrows, calls, returns of borrows and moves are free.
- **Memory pressure:** nothing is ever held for a drain. The worst case is the transient old-plus-new during a growth or an un-share, which any builder has. The inner-loop `s += x` example costs at most one un-share on the first pass and then appends in place.
- **The one pattern that stays expensive:** taking a snapshot and then writing, in a loop (`names.add(copy s); s += "x"`). Each pass copies `s`. That is inherent: the program asked for n different texts.

### 4.2 Where the compiler can help (the "select locations")

None of these is needed for correctness. Each removes work S2 would otherwise do at run time.

1. **Moves instead of counts.** A fresh `Text`, an `in` parameter, or a local at its last use is moved into the owner. The existing implied-`take` rules already cover the first two.
2. **Implied `copy` on a store (RC 6a).** With S2, `me.name = name` from a borrow costs one increment, so it can be implied. With S0 it would hide an allocation and a copy, so it must stay explicit. **S2 is what makes the easy spelling honest.**
3. **Skipping the uniqueness test** for a local that was built in this function and never copied or lent to a mutating call. Later, and only if a profile asks for it.

### 4.3 Is this general-purpose? `List` and other pieces

Partly. Copy-on-write works for `Text` because its elements are `Char` values and every write goes through `Text`'s own functions, so there is one place to put the test.

- **`List<value>`** (numbers, structs): the same scheme works, with the test in `add`, `removeAt` and element assignment. But handing out a writable `ref` to an element must un-share first, and today every element borrow is writable. A read-only loop over a shared list would then copy it. This needs read-only element borrows to be distinguishable before it is worth doing.
- **`List<owner>`** (objects, pieces with owned fields): un-sharing must deep-copy every element, and the last release must destroy every element. Since a mutable borrow of an element lets the caller change an object both lists can see, every such borrow must un-share. The hidden cost is large and hard to see. **Not recommended.** A list of owners should stay single-owner with an explicit deep `copy`.

So my advice is: **make it `Text`-specific now, written by hand in the library** (this matches the `TODO.md` note that sharing should come from "an internal ref-count written in the resource code itself, not from a language feature"). If a second and third type repeat the pattern, lift it into S3. S3 has one design problem to solve first: a `@shared` instance that can be borrowed needs deferral again (A 2.1 and its fix). The way to keep it undeferred is a rule that a `@shared` instance is never borrowed, only held by counted owners inside a piece, which is exactly the shape of S2.

## 5. Site by site: A, B2 and C

"C" is Design C with S2. "pair" is one increment and one decrement.

| Site | A | B2 | C + S2 |
|---|---|---|---|
| Pass a local, parameter or field to a function | free | free, or pair if the callee may write the source | free |
| Pass a literal | free | free | free (static record) or two stores (stack record) |
| Read characters through a borrow | one load | one load | two loads |
| Read `count` | touches the buffer | touches the buffer | record only |
| Return a field as a borrow (getter) | free | retain | free |
| Store a borrowed `Text` in a field | retain | retain | retain |
| Store a fresh or dying `Text` in a field | move (8 bytes) | move | move (16 bytes) |
| Drop an owner | decrement; deferred inside a scope | decrement; freed at once | decrement; freed at once |
| `s += x` in a loop | new buffer each pass; all held until the drain | new buffer each pass, or in place if unique | in place, amortized |
| `foo("ABC" + name)` | error, or a deferred temporary (RC 6b) | value temporary | stack temporary |
| Borrow of a list element across `add` | safe | counted | **dangles** unless checked (3.2) |
| Borrow across a write to its source | stale but valid inside a scope; dangling outside | counted | valid, sees the new value |
| `Text` field size | 8 bytes | 8 bytes | 16 bytes |
| `Text` in a `struct` | no | no (RC 3.1) | no (a `struct` cannot hold a `piece`) |
| Separate builder type needed | yes | no | no |
| Compiler analysis required | none | large | two local checks and one summary |

## 6. `PLAN_TEXT.md` and `PLAN_TEXT_RC.md` items under Design C

| Item | Under C |
|---|---|
| A 2.1 revive after queueing | Gone. Nothing is queued. |
| A 2.2 `+=` holds O(n²) bytes | Gone, and the time becomes amortized O(n). |
| A 2.3 chained `+` | Still compiler-known, with a simpler lowering (3.7). |
| A 2.4 immortal marker | Count word, as recommended there. |
| A 2.5 negative header | Kept for the buffer. The `Text` value itself is now the record. |
| A 2.6 `Char*` to `Text` not implicit | Same. |
| A 2.7 every `me.name = name` breaks | Same as A with RC 6a: implied with S2, explicit `copy` with S0. |
| A 2.8 no `Text` in `struct` | Same. Already the rule for every `piece`. |
| A 2.9 conversion needs a hidden owner | Gone. Conversions append to a sink (3.7). |
| A 2.10 immortal read-only globals | Same for literals. Weaker for run-time text (3.8). |
| RC 6a implied retain on store | Kept, with S2. |
| RC 6b statement temporaries | Kept, simpler. |
| RC 6c drop `next` from the header | Automatic. |
| RC R7 borrow held across a write, outside a scope | Safe for `Text` in C. Unchanged for other heap types. |

New under C: record-move hazards (3.2), aliasing semantics (3.3), the literal and mutation rule (3.4), the variadic rule (3.6), and the piece prerequisites (3.1).

## 7. What I would do

**Design C with S2**: `Text` as a 16-byte piece over a counted, copy-on-write buffer, written in the library.

Why this replaces "keep A, take three things from B":

- **Your own test decides it again.** `PLAN_TEXT.md` already said a mutable builder is "required regardless" (A 2.2). So under A every program gets two text types, and the user builds text in one and converts to the other. That builder is the thing people would write themselves. C is that builder, and S2 gives it back the one thing A had over a plain builder: sharing a name between ten objects without ten copies. The remaining overhead is the uniqueness test on a write and the 16-byte record, both of which a hand-written C version would have too.
- **It removes the two A flaws that came from deferral** (A 2.1, A 2.2) at the root, not with fixes, and removes the first hidden owner (A 2.9).
- **It keeps what made me prefer A over B**: the count moves only at `copy` and drop, nothing depends on an optimizer, and there is one ownership model.
- **The buffer format is still shared.** A literal in C is byte-for-byte a literal in A with RC 6c applied, so choosing C does not lock out an immutable counted `memory` type later.

What C costs, stated plainly: borrows of list elements and of moved locals need compiler checks that A does not need (3.2), a borrowed `Text` is an alias and not a snapshot (3.3), and `Text` fields double in size.

The two conditions:

1. **A piece can declare `copy`.** Without it there is no correct `copy` of a `Text` at all (3.1).
2. **A `ref` can be re-aimed.** Today a `ref` of an inline type can only be stored through, and a fresh owner cannot be stored through it, so a `ref Text` local would be frozen at its declaration. Picking "the longer of two texts" in a loop needs a rebind. See [PLAN_ASSIGNMENTS.md](PLAN_ASSIGNMENTS.md), where this design is the strongest argument for the `=` and `=>` split.

What would change my mind back to A: real code that mostly keeps text in collections and borrows elements while the collection changes, a threading model that wants immutable run-time text shared between threads, or a measurement showing the second load through a borrow matters in Rain.

## 8. Open questions

- **P1.** Counting: S0, S1 or S2? *Recommend S2. The header should carry `refs` from the first version even if S0 ships first, since the layout is hard to change later.*
- **P2.** `copy` on a `piece`: the syntax of a user-declared copy (a `copy() { ... }` body beside `init` and `fini`?), and should the generated copy be an error for a piece with a raw pointer field and a `fini`? *Recommend yes to both.*
- **P3.** Implied `copy` when a borrowed `Text` is assigned to an owner (RC R4)? *Recommend yes with S2, no with S0.*
- **P4.** Literals and read-only borrows (3.4): inferred from the callee, or declared (plain parameter read-only, `ref` parameter writable)? *Recommend inferred first. The declared form is cleaner but changes all piece parameters.*
- **P5.** Literal records: static (one relocation each) or built on the stack at the call? *Recommend static, and measure.*
- **P6.** Is "empty" enough, or must `Text?` exist as an owning field (3.1)?
- **P7.** Sizes: 64-bit `count` in the record with 32-bit `refs` and `capacity` in the header (4 GiB limit on capacity), or all pointer-sized (16-byte header)? *Recommend the 8-byte header, as A Q4.*
- **P8.** The two borrow checks of 3.2 (a `ref` across `take`, and a `ref` to an element across a mutating call): compile errors from the start? *Recommend yes. They are also right for `List<struct>` today.*
- **P9.** Keep the door open for a small-text optimization (do not expose `characters` as a field)? *Recommend yes.*

## 9. Implementation plan

Each phase ends with tests in `Ez.Tests` and a green suite. Specification files change in the phase that changes the rule.

### Phase 0: piece prerequisites (no `Text` yet)

- Drop the old value when a piece or tuple field is replaced (`Lowering.tryLowerReplace` and the `previousDrop` facts; the open `TODO.md` item).
- User-declared `copy` on `piece`: parser, `TypeDefine` (use it in place of the generated `_copy`), `CopyAction`. Reject the generated copy for a piece with a raw pointer field and a `fini`.
- The `take` check: a live `ref` to an `out` local or `in` parameter blocks moving it (`TakeAction`).
- The rebind operator from [PLAN_ASSIGNMENTS.md](PLAN_ASSIGNMENTS.md), at least for `ref` locals.
- Tests: a piece that owns a `malloc` buffer and counts its frees, through local and field replacement, `copy`, `take`, and the two new `Fail` cases.

### Phase 1: specification

- `Types.md`: `copy` as a piece member; the `Text` entry moves from `memory` to `piece`.
- `Ownership.md`: user `copy`; what `copy` of a `Text` means.
- `Bindings.md`: literals bind to an owner and to a non-mutating borrow; statement temporaries.
- `TypeMarks.md`: one-way `Text` to `const Char*`; the variadic rule.
- `Expressions.md`: text concatenation and conversion.

### Phase 2: the `Text` piece

- `Ez-Text.z`: the record, `init(count)`, `init(cstring)`, `fini`, `copy`, `reserve`, `append`, comparison, with the S2 header.
- Tests: growth, un-share on write, self-append, counts of allocations and frees, a `Text` field in an object that is deep-copied.

### Phase 3: literals and conversions

- Literals: one static header-carrying buffer per distinct literal per module (`Literals.cs`, `Lowering.lowerLiteral`, `IrPrinter_C`); a literal whose target is a `Char` pointer stays a bare C literal.
- Binding: literal to owner, and to a borrow under the rule chosen in P4 (`MutationAnalysis` for parameters).
- Conversions: `isTextual` and `isTextPointer` become one-way; `Text` in a variadic position lowers to its characters; `match` and `==` use `count` and `memcmp`.
- Remove the `@extern` exemptions that existed only for `Text`. Migrate about 20 sites.

### Phase 4: concatenation and temporaries

- `+` and `+=` chains as one n-ary node; literal folding; reserve-then-append lowering.
- Statement temporaries for fresh `Text` arguments and receivers, with the `Fail` case for a call that returns a borrow.

### Phase 5: conversion to text

- The sink-form conversion function on any type, used by concatenation; built-in formatting of `Int`, `Num`, `Bool` and `Char` into reserved space.

### Phase 6: library and documentation

- Find, starts and ends with, case conversion, number parsing, a borrowed view type for slices.
- Complete `List` on the same pattern (`fini`, `copy`, `add`, the element-borrow check).
- `Ez.Design/Documentation`: a `Text` page that states the aliasing rule of 3.3 and the element-borrow rule of 3.2.

### Deliberately not in this plan

S3 (`@shared` as a language feature), copy-on-write for `List`, the small-text optimization, an immutable shareable text for threads, and skipping uniqueness tests by analysis.

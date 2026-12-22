# Plan: `Text` as a ref-counted value type (alternative to `PLAN_TEXT.md`)

> **Proposal only, superseded.** The plan to follow is [PLAN_TEXT_FINAL.md](PLAN_TEXT_FINAL.md). This file is kept for reference and is incorrect in places; section 8 of that file says where.

Status: **draft for review, comparison document**. Nothing here is implemented. It stands beside [PLAN_TEXT.md](PLAN_TEXT.md) and uses the same section numbers of that file as reference points ("A 2.1" means section 2.1 of `PLAN_TEXT.md`).

The two designs are named:

- **Design A, borrow-first** (`PLAN_TEXT.md`). `Text` is an owning `memory` type. Bare `Text` borrows. The count moves only on `copy` and on dropping an owner.
- **Design B, value-first** (this file). `Text` is thought of as a value, like a `struct`. Every `Text` binding conceptually holds its own text. The immutable counted buffer underneath is an implementation detail, and the compiler decides where the count moves.

Both share the same buffer: immutable, thread-local count, immortal literals, negative header, NUL-terminated. The difference is only **who decides where the count moves, and what keeps an uncounted pointer safe**.

What is checked and what is not: statements about the Ez compiler, runtime and specification were checked against the repository. Statements about other languages (Swift, Nim, Lobster, Koka, Rust) are from memory and were not re-checked. No cost in this file is measured; section 7 proposes a cheap measurement.

## 0. Verdict first

1. **Design B is sound and can be made fast, but its speed comes from compiler inference, not from the design.** Lowered naively it counts on every pass, every local and every return. To get close to A it needs three analyses (section 2), and when one of them gives up the result is a silent slowdown, not a compile error.
2. **Your instinct is right, and the place can be named exactly.** After all cheap elisions, B still counts in three places where A does not: returning a `Text` that was read from a field (getters), holding a `Text` read from a field, global or collection across a call that might overwrite that slot, and iterating a collection of `Text` with an opaque loop body. These are precisely the places where A's borrow is only safe because of `free { ... }` deferral. So the real trade is: **at a read from a mutable heap slot, A defers destruction, B counts.** Nothing else separates them at run time.
3. **B does not deliver its headline promise cheaply.** "It is a value type" suggests a `Text` can sit in a `struct`. It cannot, unless `struct` stops being trivially copyable, which is a far larger change than `Text` (section 3.1).
4. **B genuinely fixes several A problems**: the revive flaw (A 2.1), the O(n²) memory hold (A 2.2), the chained `+` rejection (A 2.3), the migration of every `me.name = name` (A 2.7), the hidden-owner exception for conversions (A 2.9), and the header shrinks to 8 bytes.
5. **Recommendation: keep A as the core and take three things from B** that cost nothing beyond what you would write by hand (section 6). A can be relaxed towards B later without breaking programs. B cannot be tightened back to A.

## 1. Design B as understood

1. `Text` follows the binding rules of a `struct`: a plain parameter, local, field or return is "a `Text`". No `in`, `out`, `copy` or `take` is needed, and `ref s Text` is a reference to the variable, as it is for a `struct`.
2. Assigning, passing, storing and returning a `Text` are all "copies" in the model. A copy never duplicates characters; at most it increments the count. A `Text` going away at most decrements it.
3. The buffer is destroyed when its count reaches zero. In this design that happens **at once**, not at a free-scope drain (reasons in 1.2).
4. Literals are immortal and never counted.
5. The compiler removes count operations wherever it can prove a holder is covered by another holder.

### 1.1 Three levels of B

How much B costs depends entirely on how much elision the compiler does, so the levels need names:

- **B0, naive.** Every copy retains, every binding releases at scope exit. This is what "value type backed by a count" means with no optimizer. Unacceptable: passing a name through five functions touches its header ten times.
- **B1, guaranteed parameters.** A parameter is passed without a retain; the caller promises the value lives for the whole call. A return carries one count to the caller. This is a calling convention, not an analysis, and removes the largest class of traffic. Swift uses this convention by default.
- **B2, inferred borrows.** On top of B1, a local that merely aliases something longer-lived is not counted, and a store of a value at its last use is a move. This needs a liveness pass and per-function write summaries (section 5).

B2 is the level at which B is comparable to A. Nim (cursor and sink inference), Lobster (its author reports roughly 95% of count operations removed at compile time) and Koka (Perceus) show it is achievable. They also show it is a real piece of compiler, not a week of work.

### 1.2 Why B does not use the lost list

In A, an uncounted borrow is kept safe by `free { ... }` deferral: the buffer cannot die before the drain. In B every holder either owns a count, or was proven by the compiler to be covered by one that does. Neither needs deferral, so a `Text` can be freed the moment its count reaches zero.

Consequences: no `next` word (the header is `refs` + `count`, 8 bytes, identical for heap and literal), no lost-list registration for `Text`, no revive flaw, and no memory held until a drain. The price is that every elision must be a proof. There is no safety net under a wrong one.

## 2. Where the count moves, site by site

This table is the core of the comparison. "pair" is one increment and one decrement of a thread-local word, each preceded by the immortal test.

| Site | A | B0 | B1 | B2 |
|---|---|---|---|---|
| Pass a local or parameter to a function | free | pair | free | free |
| Pass a literal | free | test | free | free |
| Return a fresh `Text` (constructor, concatenation) | move | move | move | move |
| Return a parameter or a field (`func name() Text { return me.name }`) | free (borrow return) | retain | retain | retain, unless inlined or a borrowed return is inferred |
| Local alias of a parameter or local (`x = name`) | free with `ref` | pair | pair | free, unless the source is reassigned while the alias lives |
| Local read from a field, global or element, used across calls | free with `ref` | pair | pair | free only if no call in between may write that slot; else pair |
| Pass a field straight to a call (`log(me.name)`) | free | pair | pair | free only if the callee provably does not write that slot; else pair |
| Loop over a collection of `Text` | free | pair per element | pair per element | free only if the body provably does not modify the collection |
| Store a borrowed `Text` in a field | retain (written `copy`) | retain, release old | same | same |
| Store a fresh or dying `Text` in a field | move | retain then release | move | move |
| Temporary (`foo("ABC" + name)`) | compile error | allocate, free | same | same |
| `Text` inside a `struct` that is copied | not allowed | retain per copy | same | same |
| Scope-exit cleanup code | owners only | every `Text` local, every exit path | same | counted locals only |

Reading the B2 column: the rows that still say "retain" or "pair" are the irreducible cost. They are all **reads out of a mutable heap slot** (or returns that carry such a read to the caller). The same rows in column A say "free", and in each of them A's safety comes from deferral, not from proof.

One of those A cells deserves a warning of its own. As far as I can tell from [Ownership.md](Ez.Design/Specification/Ownership.md) ("outside any scope, a lost instance is destroyed immediately") and the note in `TODO.md` ("check what holds outside a `free` scope"), an A borrow of this kind is unprotected when no `free { ... }` is active:

```Ez
func rename(p Person, name Text)
{
	p.name = Text("Sir ", name)   # drops the old p.name
	IO.write("%s", name)          # reads `name` again
}

rename(bob, bob.name)             # `name` borrows the buffer the first line drops
```

Under A this is safe only inside a `free { ... }`. Under B2 the call site retains, because the summary of `rename` says it writes `Person.name`. That pair is exactly the "injected stack counting somewhere undesirable" you expected, and it is also the only thing making this code correct everywhere. The hazard in A is not new to `Text`; every heap type has it today.

## 3. Validation of Design B: flaws and gotchas

### 3.1 Flaw: "value type" does not reach `struct`

The strongest reason to want B is that a `Text` could go where values go, above all into a `struct`. It cannot, as `struct` stands. [Types.md](Ez.Design/Specification/Types.md) defines `struct`, `union` and `trait` as "never destructs", copied as plain data. A counted `Text` inside one would be duplicated without a retain and forgotten without a release.

The options:

- **Keep the field rule of A 2.8** (no `Text` in `struct`, `union`, `trait`). Then B is "a value type, except in the value categories", which undercuts the mental model that motivates it.
- **Give `struct` copy and drop glue when it contains a counted field.** This breaks an invariant the rest of the language relies on: arrays of structs moved with `memcpy`, structs in `union`, `@extern` structs handed to C, GPU structs, and generic code that assumes a `struct` type argument needs no cleanup. Every one of those needs a "trivial or not" check. This is the cost C++ and Swift pay for non-trivial value types, and it is much larger than `Text` itself.

A has the same restriction, but it does not promise otherwise. In B the restriction is the first thing a user hits.

### 3.2 Performance: B's speed is a property of the optimizer

- **Silent regressions.** In A, a missing `copy` is a compile error. In B, an elision the compiler could not prove is a retain you never see. Refactors change it: caching `me.name` in a local across a call, routing a call through a function value, or adding a write to a function three calls down (which changes the summary of every caller) can each add pairs with no change in the source that uses the `Text`.
- **The C compiler cannot help.** Ez lowers to C. A C compiler will not remove a retain and release separated by an opaque call, because it cannot know the callee leaves the count alone. All elision must happen in the Ez compiler.
- **Opaque calls defeat the summaries.** Function values, `trait` calls and callbacks have no known callee. The existing flow summaries in `TakeAction` already model this as `unknownWrites`. Each such call forces a pair around every field-sourced `Text` that is live across it.
- **A reporting flag is required**, not optional: something like `-reportCounts` that lists every retain site the compiler emitted and why. Without it, B's cost cannot be reasoned about from source.

### 3.3 Performance: what one pair actually costs

A thread-local, non-atomic pair is cheap in isolation (load, test for immortal, add, store, twice). The real costs are indirect:

- **Cold header writes.** A retain writes the buffer's header. Code that only passes a `Text` along, and never reads its characters, would otherwise not touch that cache line at all. A borrow in A is a register copy.
- **Literals still pay the test.** Most `Text` values in engine code are literals. In B every non-elided site tests for immortal even though it never counts. In A a literal passed around is never looked at.
- **Cleanup on every exit.** Each counted local needs a release on fall-through, `return`, `break`, `fail` and `fault` paths. That is code size and branch-predictor load in `Lowering.lowerCleanup` output, in functions that under A have no cleanup at all for their borrowed texts.
- **Optimization barriers.** A store through a pointer between two loads stops the C compiler from keeping values in registers across it.

None of this is catastrophic. It is a steady few percent spread everywhere, which is harder to find and remove than one slow function.

### 3.4 Flaw: the same-call aliasing hole

With guaranteed parameters the caller promises the value outlives the call. Two cases break the promise without the caller noticing:

- The argument is read from a slot the callee can overwrite (the `rename(bob, bob.name)` example in section 2).
- The same variable is passed by value and by `ref` in one call (`swapIn(s, ref s)`), and the callee assigns through the `ref`.

**Fix:** the caller retains around the call in both cases. The second can be detected locally. The first needs the write summary, and falls back to "always retain" for unknown callees. Swift has the same hole and closes it the same way, plus its exclusivity rule.

### 3.5 Flaw: returns cannot be elided by a convention

`func name() Text { return me.name }` must give the caller something that stays valid after `me.name` is reassigned. In B that means a retain in every getter and every `list.get(i)`. The ways out are inlining small getters, or inferring "this function returns a borrow of something reachable from its parameters" and applying the held-across-a-write rule at the caller. The second is borrow inference on returns. At that point the compiler contains A's borrow rules in inferred form, without the user being able to see or state them.

### 3.6 Gotcha: lifetime rule and `fini`

B must define when a counted local is released: at scope exit (lexical) or after its last use. Last use frees memory sooner and enables moves, but for a general `@shared` type with a `fini` it makes the finalizer's timing depend on the optimizer. Swift has this problem. For `Text` (no `fini`, no owned fields) the difference is unobservable.

**Fix if B is chosen:** value semantics only for `@shared` types that have no `fini` and own nothing that has one. Those can use last-use release freely.

### 3.7 Gotcha: cascading release

A release that reaches zero frees at once. For `Text` that is a leaf operation. For a general `@shared` type that owns other `@shared` instances (a shared list or tree), freeing the head recurses down the structure and can overflow the stack on a long chain. A's lost list drains iteratively inside a scope. B would need an explicit work list in the release path for such types.

### 3.8 Gotcha: generics need a third kind of type argument

Generic code is specialized today for two behaviours: value types (plain copy, no cleanup) and owning types (`take`, `free`). A value-semantics `Text` is neither: `var x T = other` must retain and scope exit must release. Every specialization with `T = Text` needs the counted lowering, and constraint checking needs the new kind. Under A, `List<Text>` is just another list of owners and works the way `List<SomeObject>` does today.

### 3.9 Gotcha: two ownership models in one language

Every other heap type in Ez is single-owner with explicit `copy`, `take`, `in` and `out`. B makes `Text` the one type where ownership is implicit. If `@shared` with value semantics is open to user types, it becomes a second, implicit memory model next to the explicit one, and engine code will drift towards it because it is easier (the `shared_ptr` pattern). The Rain note in `TODO.md` already takes a position against that for resources: "sharing will come from an internal ref-count written in the resource code itself, not from a language feature."

### 3.10 Threads: B bets harder on thread-local counts

Both designs need thread-local counts and immortal read-only globals (A 2.10). The difference is exposure. If counts ever had to become atomic, A would pay at `copy` and drop sites only. B would pay at every non-elided site, which is the well-known cost profile of Swift and `shared_ptr`. B also makes it easier to carry a `Text` into another thread by accident, since nothing in the source marks a copy.

### 3.11 Smaller points

- **`Text?`.** Retain and release need a `nil` test before the immortal test: two branches per operation instead of one.
- **Spec conflict.** [Bindings.md](Ez.Design/Specification/Bindings.md) says "the compiler never creates hidden temporaries to hold an owner". B makes every intermediate `Text` a compiler-managed holder. It is defensible ("a `Text` is a value, not an owner") but it is a second meaning of "value" in the specification.
- **`free { ... }` coverage.** [Ownership.md](Ez.Design/Specification/Ownership.md) says a scope covers every Ez-managed heap instance. `Text` under B would be the exception.
- **Compile time.** B2 adds a liveness pass per function and a wider fixed point over the call graph.

## 4. What Design B fixes, mapped to `PLAN_TEXT.md`

| `PLAN_TEXT.md` item | Under B |
|---|---|
| A 2.1 revive after queueing | Gone. Nothing is queued. |
| A 2.2 `+=` in a loop holds O(n²) bytes | Gone. Each old value is freed at once. Time is still O(n²) without the append trick below. |
| A 2.3 chained `+` rejected | Gone. Intermediates are ordinary values. The n-ary flattening is still wanted for speed. |
| A 2.4 immortal marker | Same answer (marker in the count word). |
| A 2.5 negative header | Same, and simpler: one 8-byte header for heap and literal. |
| A 2.6 `Char*` to `Text` not implicit | Same. |
| A 2.7 every `me.name = name` breaks | Gone. All existing sites compile unchanged. |
| A 2.8 no `Text` in `struct` | Same restriction, but now it contradicts the model (3.1). |
| A 2.9 conversion functions need a hidden owner | Gone. A conversion returns a `Text` like any value. |
| A 2.10 immortal read-only globals | Same, with more exposure (3.10). |

Two extra things B makes natural:

- **In-place append.** With value semantics nobody can observe a `Text` being modified if its count is 1 and no elided alias is live, so `s += x` can grow the buffer in place. If allocations are rounded up to a power of two, the capacity is implied by `count` and no header field is needed, giving amortized O(n) for `+=` loops. In A the count does not include borrows, so "count is 1" proves nothing without a separate borrow analysis (A 2.2, item 3).
- **Sharing by default.** Putting the same name in ten objects never needs a thought.

## 5. Implementation details of Design B

What B needs beyond the shared parts of `PLAN_TEXT.md` (phases 3, 4 and 5 there are common to both designs):

- **A "counted value" kind** on `TypeDefine`: struct-like binding rules, pointer-sized representation, retain on copy and release on drop in `Lowering`. `CopyAction`, `TakeAction` and the fresh-owner checks treat it as a value.
- **Guaranteed parameter convention** (B1): no code, only the rule that arguments are not retained, plus the two caller-side exceptions of 3.4.
- **Write summaries** (B2). `TakeAction` already builds a per-function `FunctionFlow` with `writes` (globals), `unknownWrites` and `mayDestroy`, closed over the call graph by a fixed point. B needs the same shape extended with "may write a `Text` slot", keyed by field (`Person.name`), with collections treated as one slot per collection type. `MutationAnalysis` already answers "does this method change its receiver".
- **Liveness and alias pass** (B2): for each `Text` local, whether it is counted or an alias, its last use, and whether a may-write of its source lies inside its lifetime. `TakeAction` has the path-sensitive state for owners (`OwnershipState`); this is a second client of similar machinery.
- **Cleanup**: `Lowering.lowerCleanup` releases counted locals on every exit path.
- **Generics**: the counted kind per specialization (3.8).
- **Runtime**: `retain` and `release` inline functions in `Ez.h`; no lost-list involvement.
- **Tooling**: the `-reportCounts` output of 3.2.

Order if B were chosen: B1 first with every local counted (correct, measurable), then the summaries, then alias elision, then last-use moves. Each step is an optimization on a correct base, which is the one implementation advantage B has over A: it can ship correct and slow, then improve.

Rough size relative to `PLAN_TEXT.md`: A's phases 2 and 6 become smaller (no lost-list fix, no hidden-owner rule), and a new analysis phase about as large as the rest of the plan together is added.

## 6. What I would do

**Keep Design A as the core. Take three things from Design B.**

Your own test decides it. The count itself is the feature you would end up building anyway: shared immutable names without duplication. Both designs provide it. What B adds on top is *implicit* counting, and nobody hand-writes that; in C you would retain exactly where you store a string you were lent, which is what A's `copy` is. B's extra run-time cost buys the removal of a few compile-time rules. That is the same shape as your garbage collector example, at a far smaller scale: A is the "90% alternative that costs a few extra comptime rules".

The other reasons, in order of weight:

1. **Cost is visible in A.** A `Text` operation counts only where an owner is created or dropped. In B the cost depends on what the optimizer could prove.
2. **B's main promise fails at `struct`** (3.1), unless `struct` changes for other reasons.
3. **A can be relaxed into B later; B cannot be tightened into A.** Almost every A program stays valid if value semantics are added afterwards (`copy` becomes redundant, `in` becomes a hint). The reverse breaks every program. The buffer layout is the same either way, so choosing A now does not lock B out.
4. **One ownership model** (3.9), and less exposure if the threading model changes (3.10).

What I would take from B, each because it costs only what you would have written by hand:

- **(a) Implied retain on a store into an owner. This reverses my Q6 recommendation in `PLAN_TEXT.md`.** For a `@shared` type, `me.name = name` from a borrow has exactly one legal meaning, so demanding the word `copy` is ceremony. The store into a field is already visible, and the cost is one increment there. `copy name` stays legal, and `in name Text` stays the way to move a fresh `Text` in with no count at all. The teachable rule becomes: *a `ref` or parameter `Text` never counts; binding a `Text` to a `var` or a field may.* This removes the migration of A 2.7.
- **(b) Statement temporaries for fresh `@shared` values. This widens Q7.** Allow a fresh `Text` as an argument or receiver, held by the compiler until the end of the statement: `foo("ABC" + name)`, `log(thing::Text)`. You would have written a one-line local anyway. Two limits keep it safe: only for `@shared` types without a `fini`, and not when the call returns a borrow (the result could alias the temporary, the classic C++ dangling-temporary bug). It is a deliberate, narrow exception to "no hidden owners".
- **(c) Drop the `next` word from the header.** B shows the only layout difference is the intrusive lost-list link. A can keep deferral and still use an 8-byte header by deferring `@shared` instances on a side stack of pointers (the scope's marker becomes a stack index) with a "queued" bit in the count word. For many short strings this halves the allocation (a 3-character name fits a 16-byte block instead of 32), and literals and heap texts get one layout.

What I would not take: by-value locals and returns, `Text` in `struct`, and immediate destruction inside a free scope. On the last one I stay with Q5 as written: deferral is how every Ez borrow is kept safe, and B's analysis confirms the alternative at those sites is counting. The in-place append and the power-of-two capacity trick are worth keeping in mind for `TextBuilder` and for a later proven-unique `+=`.

What would change my mind towards B: `struct` gaining copy and drop glue for an unrelated reason, real Ez code turning out to be littered with `copy` and ownership errors on `Text` despite (a) and (b), or the measurement in section 7 showing that B2's residual traffic is negligible in Rain.

## 7. A cheap measurement before deciding

Both designs can be estimated from one build, once phase 2 of `PLAN_TEXT.md` exists:

- Run-time counters in a debug runtime: retains, releases, deferred drops, peak bytes on the lost list.
- Compile-time site counts printed by the compiler: how many `Text` bindings are parameters, locals, returns (B0 traffic), and how many reads of a `Text` field, global or element are live across a call whose summary may write it (B2's residual traffic).

Run it on Rain and the examples. If the second number is near zero, B2 is nearly free there and the choice is purely about ergonomics and compiler effort. If it is not, the table in section 2 has real weight.

## 8. Open questions

- **R1.** Is `Text` inside a `struct` part of what you want from "value type"? If yes, the real question is whether `struct` may become non-trivial (3.1), and that should be decided before either design.
- **R2.** If B: only `Text`, or every `@shared` type? *Recommend only types with no `fini` and no owned non-shared fields (3.6).*
- **R3.** If B: is a silent retain acceptable with a `-reportCounts` flag as the only visibility, or must the compiler warn where it could not elide?
- **R4.** If A: accept the Q6 reversal (implied retain on store, 6a)?
- **R5.** If A: accept statement temporaries for fresh `@shared` values (6b), as a stated exception in [Bindings.md](Ez.Design/Specification/Bindings.md)?
- **R6.** If A: side-stack deferral for an 8-byte header (6c), or keep the intrusive `next` for uniformity with other heap types?
- **R7.** Independent of both: should a borrow read from a field and held across a write be made safe outside `free { ... }` (section 2)? Today it is not, for any heap type.

## 9. Changes to `PLAN_TEXT.md` if the recommendation is accepted

No new phases. Three edits to that plan:

- Phase 1 and phase 4: binding a borrowed `@shared` value to an owner implies the retain (Q6 reversed). The "migrate about 20 sites" item mostly disappears.
- Phase 2: the header loses `next`; the lost list for `@shared` types is a side stack, with the queued bit in the count word (this also carries the A 2.1 fix).
- Phase 5 and phase 6: statement temporaries replace the narrow hidden owner of A 2.9, and `foo("ABC" + name)` moves from the `Fail` tests to the `Pass` tests, with a `Fail` test for a temporary passed to a call that returns a borrow.

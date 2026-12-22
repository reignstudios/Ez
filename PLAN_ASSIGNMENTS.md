# Plan: `=`, `=>` and `:=` (value assignment and reference rebinding)

> **Proposal only, superseded.** The plan to follow is [PLAN_TEXT_FINAL.md](PLAN_TEXT_FINAL.md). This file is kept for reference and is incorrect in places; section 8 of that file says where.

Status: **draft for review**. Nothing here is implemented. This file covers one question: should Ez separate "assign a value" from "re-aim a reference", and with which spelling. It refers to the three `Text` designs by letter:

- **A**, borrow-first: [PLAN_TEXT.md](PLAN_TEXT.md).
- **B**, value-first: [PLAN_TEXT_RC.md](PLAN_TEXT_RC.md).
- **C**, piece-first: [PLAN_TEXT_PIECE.md](PLAN_TEXT_PIECE.md), with its sharing options S0 and S2.

What is checked: the behaviour of `=` today was checked in the compiler source and with scratch programs whose generated C I read (they were not run). The site counts in section 4 are a rough text search, not a compiler report.

## 0. Verdict first

1. **`=` already means two things today, chosen by the category of the type.** On a `ref` of an inline type it stores through. On a `ref` of a heap type, on a `ref` field and on a `T*` it rebinds. Neither group can do the other thing at all.
2. **That rule has four real holes**, one of them a null-pointer write the compiler accepts today (section 1.1).
3. **Recommendation: the split, `=` for values and `=>` for references.** `=` writes the value the name denotes. `=>` changes what a `ref`, a weak reference or a `T*` points at. It is one rule with no dependence on the type's category, it closes all four holes, and it supplies the missing `*p = x`.
4. **`:=` as an opt-in store is the weaker choice.** Whole-value stores through a reference are not as rare as they look: `ref` parameters of value types exist mainly to be stored through. And under `:=`, `+=` would store while `=` rebinds (section 3.3).
5. **The split is neutral for Design A, natural for Design B and required for Design C.** So it does not prejudge the `Text` decision, and it should be decided first.
6. **The clean combination is C with S2 plus the split**: every `=` on a `Text` is O(1) and frees the old buffer at once, every `=>` is one pointer store, and `+=` appends in place. Nothing is ever held for a drain (section 6).

## 1. What `=` does today

| Target of `x = v` | Today | The other meaning |
|---|---|---|
| `var` of a value type | stores | n/a |
| `var` owner (`object`, `memory`, `piece`, ...) | replaces: builds the new value, drops the old, commits | n/a |
| `ref` local or parameter of an inline type (`struct`, `enum`, `union`) | **stores through** (`*r = v`) | cannot rebind after its declaration |
| `ref` to a `piece` | stores through, but a fresh owner is rejected ("must be assigned to an owning binding") | cannot rebind |
| `ref` local of a heap type (`object`, `memory`, `entity`) | **rebinds** | no value store (an instance is not a value) |
| `ref` field (tuple), weak `ref x T!` | binds | n/a |
| `T*` | **rebinds**; reads dereference implicitly | no store-through (`p = 7` is an error; open in `TODO.md`) |
| `T[]` | assigns the array pointer; elements are reached by index | n/a |
| Declaration (`ref r = a`, `var p Int* = a`) | always binds | n/a |

Sources: `Lowering.lowerAssignment` ("Assigning to a `ref` field binds the borrow; assigning to a `ref` local stores through it"), `FreeScope.validateRefEscape` (`rebinds = local.isRef() && !local.isIndirectRef()`), [TypeMarks.md](Ez.Design/Specification/TypeMarks.md) ("Pointers bind, they do not store"), and `Ez.Tests/Pass/Ownership/Bindings.z` (`countRef = countRef + 5`).

### 1.1 The holes

1. **An optional inline `ref` can be declared `nil` and then never bound.** Verified in generated C:

	```Ez
	ref o Point? = nil
	o = a              # lowers to (*_o) = _a, a write through a null pointer
	```

	The compiler accepts this. There is no way to write the intended rebind.
2. **A `ref` of an inline type cannot be re-aimed.** "Keep a reference to the best one so far" cannot be written for structs or pieces. `best = candidate` overwrites the first candidate instead.
3. **A `T*` cannot be stored through** as a whole value. Reads dereference implicitly and writes do not, which is the asymmetry behind the open `TODO.md` item.
4. **Generic code changes meaning with its type argument.** Inside a generic, `ref cur T` followed by `cur = other` stores when `T` is a `struct` and rebinds when `T` is an `object`. This follows from the lowering rule above. I did not write a test for it.

## 2. The options

- **O1, status quo with patches.** Keep `=` category-directed. Add a store-through spelling for pointers (`p[] = x` was floated) and fix hole 1 by forbidding assignment to an optional inline `ref`. Holes 2 and 4 stay.
- **O2, the split.** `=` always writes a value. `=>` always re-aims a reference.
- **O3, opt-in store.** `=` on a `ref` or `T*` always rebinds. `:=` writes through.
- **O4, both explicit.** On a `ref` or `T*` target a bare `=` is an error, and the writer chooses `=>` or `:=`. Plain variables and fields keep `=`.

## 3. Analysis

### 3.1 O2 in detail

The rule in one sentence: **a name denotes a value, and `=` writes that value; `=>` changes which value a reference name denotes.** A `ref`, a weak reference and a `T*` are the bindings whose name stands for something stored elsewhere (they are dereferenced implicitly), so they are exactly the bindings that accept `=>`.

| Target | `x = v` | `x => v` |
|---|---|---|
| `var` of a value type | stores | error |
| `var` owner | replaces (drop old, move in) | error |
| `ref` of `struct`, `enum`, `union` | stores through (as today) | **rebinds (new)** |
| `ref` of `piece`, `tuple` | **replaces through: drops the old value, moves the new one in (new)** | **rebinds (new)** |
| `ref` of a heap type | error with a hint to use `=>` | rebinds (today's `=`) |
| `ref x T?`, weak `ref x T!` | as the row above for its type; the target must be checked first | rebinds; `x => nil` |
| `ref` field of a tuple | as its type | binds (today's `=`) |
| `T*` | **stores through (new)**: `p = 7` is legal | rebinds (today's `=`) |
| `T[]` | assigns the array pointer (unchanged) | error |
| `me` in a `struct` function | stores | error |

Notes:

- **`T[]` keeps `=`.** [TypeMarks.md](Ez.Design/Specification/TypeMarks.md) already separates the two pointer kinds on this line: instance levels are implicit, array levels are explicit. A `T[]` name is not dereferenced, so it denotes the pointer itself, an ordinary value. This keeps every `me.items = RAM.allocFlex(...)` as it is.
- **Compound assignment needs no change.** `r += 1` and `r = r + 1` both store, on every binding kind.
- **`=>` has a fixed cost**: one pointer store (two words for a weak reference). It never copies, drops or counts. `=` has the cost of the type's value assignment. The source shows which one is happening.
- **`=` never hides more than O(1)**, apart from dropping the old value. Deep copies stay explicit (`x = copy y`). An implied copy is allowed only where it is O(1): value types, and counted buffers (RC 6a, C with S2).
- **Ownership rules attach to `=` only.** `=>` never transfers ownership, so `TakeAction`'s fresh-owner and implied-`take` rules need not consider it, and the free-scope escape check (`validateRefEscape`) can key on the operator in place of working out from the type whether an assignment rebinds.
- **Owning and non-owning stores become visible in constructors**: `me.child = child` (owns) beside `me.parent => parent` (weak). In an ownership-centred language that is worth having at a glance.

### 3.2 What O2 costs

- **Rebinding a heap `ref` changes spelling.** `node = node.next` becomes `node => node.next`, and weak fields become `me.prev => link.prev`. This is the "standard expectations" cost. It is always a compile error with a fix-it, never a silent change, because `=` on a heap `ref` has no meaning under O2.
- **`T*` changes meaning silently.** `p = local` rebinds today and would store through under O2, and both compile. This must be staged: first a release where `=` on a `T*` target is an error that asks for `=>`, then the store meaning.
- **Declarations.** `ref r = a` binds, then `r = b` stores. C++ references have the same shape and people live with it, since the keyword `ref` is on the line. The strict alternative is `ref r => a` in declarations too (question Q2).
- **The token.** `=>` is unused in Ez today, and distinct from `>=`. It is the token many languages use for lambdas and match arms, so choosing it here spends it.

### 3.3 Why not `:=` (O3)

O3 gives the common spelling to rebinding, which is right for heap references. It goes wrong in three places:

- **`ref` parameters of value types.** `func addToInt(ref target Int, delta Int) { target = target + delta }` is what a `ref Int` parameter is for. Under O3 that `=` would try to rebind `target` to a temporary and must become `:=`. For inline types, storing through is the common case, not the rare one. The search in section 4 agrees: among assignments to `ref` locals and parameters, stores and rebinds are about equal, before counting `me`.
- **`+=` and `=` disagree.** `target += delta` can only mean a store. Under O3 `target = target + delta` means something else.
- **A `struct` reference changes meaning silently.** `r = b` copies today and would rebind under O3. O2's silent case (`T*`) can be staged behind an error; this one is on the most ordinary kind of binding.

O3 also leaves the generic problem half solved: `cur = other` would always rebind, which is consistent, but `me = value` and plain variables still store with `=`, so the same operator still means "bind" or "store" depending on whether the name is a reference.

O4 is the safest transition and the noisiest end state. I would use it as the staging step for `T*` and nothing more.

`:=` also reads as "declare" to Go users and as plain assignment to Pascal users, so it carries more baggage than `=>` for this job. If `=>` is unacceptable as a token, the same O2 rule works with another rebind spelling.

## 4. Size of the change

A text search of the 379 `.z` files in the repository for assignments (after the declaration) to `me`, `ref` locals and parameters, `ref` fields and `T*` variables. Revised on 2026-12-22: the first version of this section missed `me = value` and some rebinds.

Stores through a reference (unchanged under O2, respelled under O3):

- 9 whole-value stores to `me` in `struct` code (`me = me.normal()` five times in `Math-Quat.z`, three `init` bodies in `Math-Mat4x4.z`, one in `Rain-View.z`).
- 4 stores through out-style `ref` parameters in the Astroids example (`impact = origin + travel * closest`), and 4 in tests (`Bindings.z`, `IndexOperator.z`, `NumericRefMismatch`).
- Not counted: assignments through a `ref` result, such as `list[i] = x` and `box[0] += 2`, which use the library's `func me[](index) ref Item`.

Rebinds (respelled `=>` under O2, unchanged under O3):

- about 8 to `ref` locals of heap types (`link = link.next` in `Ez-Chain.z` and `Ez-Stack.z`, `sphere = s` in the RayTrace example, weak locals in Rain examples and tests);
- about 18 to `ref` fields (`me.peer = nil`, `me.prev = link.prev`, `me.ship = ship`);
- about 4 to `T*` variables.

So O2 changes roughly 30 lines of existing Ez code and O3 roughly 17, with a silent case in each. Neither is a large migration. The decision should be made on the rule, not on the edit count.

## 5. How each option meets each `Text` design

| | O1, today | O2, `=` and `=>` | O3, `=` and `:=` |
|---|---|---|---|
| **A** (immutable heap `memory`) | Works. `t = other` on a borrow rebinds. Nothing can be stored through, since the text is immutable. | Works. Borrows are re-aimed with `=>`. `me.name = name` reads as a value assignment, which gives the implied retain of RC 6a a principled meaning: assigning an immutable value and sharing it are the same thing. | Same as today. `:=` has no use on `Text`. |
| **B** (counted value) | Works like a `struct`. A `ref s Text` cannot be re-aimed. | The natural fit: everything is `=`, and `=>` covers the rare re-aimed `ref`. | Fights the model: an out-style `ref s Text` parameter needs `:=` for the thing B says is ordinary. |
| **C** (piece) | **Does not work.** A `ref Text` cannot be re-aimed (hole 2) and a fresh `Text` cannot be stored through it (verified rejection), so a `ref Text` local is frozen at its declaration. If the store were allowed, `best = candidate` would silently overwrite a caller's text. | **Required.** `=` replaces the text in the slot, freeing the old buffer at once. `=>` re-aims the reference. Both meanings are needed and both are common. | Works, but a plain `Text` parameter is a borrow, so `name = other` would re-aim a parameter while the same line on a `var` replaces a value. The two look identical. |

Effect on memory behaviour:

- No option changes A's deferral. A 2.1 and A 2.2 are properties of the design, not of the operator.
- Under C the operator is what makes the fast path the visible one. `=` is where a buffer can be released or a count can move. `=>` and plain borrows never touch a buffer.
- One point for C under O2: assigning to a plain `Text` parameter writes the caller's text. That is consistent (`=` writes), but it surprises people who expect a parameter to be a local. It is the same question as P4 in `PLAN_TEXT_PIECE.md`: if plain piece parameters were read-only and `ref` parameters writable, `name = "x"` on a plain parameter would be an error with a clear message.

## 6. Combinations

Looking for "easy to use" together with "maximum performance without memory spikes":

1. **C with S2, plus O2. The one I would pick.**

	| Statement | Meaning | Cost |
	|---|---|---|
	| `me.name = name` | the field now holds that text | one increment; the old buffer is released at once |
	| `me.name = "Unknown"` | same, from a literal | two stores |
	| `me.name = Text(a, b)` | same, from a fresh text | a 16-byte move |
	| `best => candidate` | the reference now points at another text | one pointer store |
	| `s += x` | append | in place, amortized; one copy first if `s` was shared |
	| `foo(name)`, `return me.name` | borrow | nothing |

	Every line is the obvious spelling, none hides more than O(1) except the documented first write to a shared buffer, and no text buffer ever waits on a lost list. Peak memory is the live text plus at most one transient buffer during a growth. The reason it works as a combination: S2 makes the implied copy cheap enough to be implied, and O2 makes the one remaining distinction (value or reference) visible.

2. **C with S0, plus O2.** The absolute fastest writes (no count, no uniqueness test) and the same no-spike property, but `copy` must be written out and each one allocates. Right only if sharing turns out to be rare. It can be the first shipped step of combination 1 if the buffer header reserves `refs` from the start.

3. **A with the `PLAN_TEXT_RC.md` recommendations, plus O2.** Sound and easy to read, with the cheapest borrows of all (one load, 8-byte fields). It keeps deferral, so loops that build text need the separate builder type and a `free { ... }` per iteration to avoid the spike. The operator choice does not help there.

4. **B, plus O2.** The most uniform source, at B's cost in compiler analysis and unseen counting.

Combinations with O3 are workable for A and awkward for B and C, for the reasons in section 5.

## 7. What I would do

Adopt O2, and decide it before the `Text` design:

- It fixes four existing holes that have nothing to do with `Text` (1.1).
- It is the only option under which all three `Text` designs stay open, and Design C needs it.
- Stage it: `=>` accepted first, then `=` on a heap `ref` or `T*` becomes an error with a fix-it (the O4 step), then `=` on `T*` gains the store meaning.

If you prefer to keep `=` for rebinding heap references because of what readers expect, the next best is O1 with a rebind operator added only for inline references and a store operator for `T*`. That keeps every existing line working, but it keeps the category-directed rule and the generic problem, and under Design C a `Text` borrow and an object borrow would then assign differently with the same operator.

## 8. Open questions

- **Q1.** O2, O3, or O1 with patches?
- **Q2.** Declarations: keep `ref r = a` (initialization always binds), or require `ref r => a` so that `=` never binds a reference anywhere? *Recommend keeping `=` in declarations.*
- **Q3.** Is `=>` the token, given that it would no longer be available for lambdas or match arms?
- **Q4.** `=` on a heap `ref`: a plain error, or should `r = copy other` mean "overwrite the instance in place"? *Recommend an error. Nothing needs the in-place form yet.*
- **Q5.** Replacing a `piece` through a `ref` (`r = Text("x")`): allow it, as section 3.1 assumes? It is the store-through that is rejected today, and Design C depends on the answer.
- **Q6.** Should a plain piece parameter be read-only, with `ref` as the writable form (P4 in `PLAN_TEXT_PIECE.md`)? It decides whether `name = "x"` on a parameter is legal.

## 9. Implementation sketch (if O2 is chosen)

- **Lexer and parser:** a `=>` token at the precedence of `=`, as a statement-level operator.
- **Resolve:** `=>` requires a `ref`, weak or `T*` target and an addressable source of a compatible type (the existing pointer-binding checks: `Fail/PointerBindLiteral`, `Fail/PointerBindTemporary`). `=` on a heap `ref` or weak reference reports the fix-it. `=` on an optional `ref` requires the validity check that member access already requires.
- **Lowering:** `lowerAssignment` chooses store or bind from the operator, not from `isIndirectRef`. The `ref`-field special case becomes the `=>` path.
- **Ownership:** `=` through a `ref` to a `piece` or `tuple` uses the replace path (`tryLowerReplace`) on the target the reference points at. `=>` skips `TakeAction` entirely.
- **Free scopes:** `validateRefEscape` applies to `=>` (and to declarations).
- **Staging for `T*`:** an error release before the meaning changes (3.2).
- **Specification:** [Expressions.md](Ez.Design/Specification/Expressions.md) (operator table), [Bindings.md](Ez.Design/Specification/Bindings.md) (`ref`), [TypeMarks.md](Ez.Design/Specification/TypeMarks.md) ("Pointers bind, they do not store" is replaced), and the documentation pages `Basics.md` and `Ownership.md`.
- **Tests:** `Pass` tests for each row of the table in 3.1, including a generic function specialized on a `struct` and on an `object`; `Fail` tests for `=` on a heap `ref`, `=>` on a `var`, and the null store of 1.1. Migrate the roughly 30 existing lines.

## 10. Addendum (2026-12-22): O5, `=` assigns the binding

Raised in review after the finding that store-through on inline `ref` bindings was never an intended rule (it dates from the first `ref` commit, `ce28a1c`, and is stated nowhere in the specification).

**The rule:** `=` assigns the binding named on the left, and the binding keyword says what that is.

| Binding | What it holds | `x = v` |
|---|---|---|
| `var`, `out` (any category) | a value or an owned instance | assigns the value, or replaces the owner |
| `ref`, weak `ref`, in every category | an address | re-aims it. Never stores through. |
| `out` parameter (new for value types) | the caller's slot | assigns the caller's value |
| `me` | the instance itself; never re-aimed outside an `@unsafe` `init` | in a `struct`, assigns the whole value |
| a place expression (`list[i]`, `a.b`) | the element or field | assigns it |

Consequences:

- No new operator. Holes 1, 2 and 4 of section 1.1 close. Hole 3 (a whole-value store through `T*`) still needs a spelling, but it is confined to unsafe code.
- Writing a caller's value type from a callee moves from `ref` parameters to `out` parameters. Today `out` is rejected on a `struct` (`Fail/OutStructType`), so this is new work, related to the open `TODO.md` item on explicit `out` parameters.
- `r += 1` on a `ref` of a value type must be an error for the same reason `r = r + 1` is, or the two disagree.
- `=` on a heap `ref` keeps today's meaning. The "reconstruct in place" reading is dropped.
- Migration: the 4 out-style stores in the Astroids example, 4 test lines, and nothing else. The 9 `me = value` lines and indexed assignments keep working.

Assessment: this meets the consistency goal at lower cost than O2 and answers the three objections to O3 in section 3.3 (`out` covers the parameter case, compound assignment is made to agree, and the silent `struct` case exists only in tests). Under Design C it supplies the rebind that design needs, so section 5's "required" for O2 should read "requires a consistent rebind", which O5 also provides. `=>` would then add no meaning, only emphasis, and should not be added as an optional second spelling.

Open under O5: whether an `out` parameter must be assigned on every path (the Astroids function writes two of its four conditionally and reads one back), and the spelling for a store through `T*`.

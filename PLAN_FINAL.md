# Ez error handling: final plan (overview)

Supersedes `PLAN_NEW.md` and `PLAN_CALLING.md` (removed; their content is folded in here). `PLAN_DRAFT.md` stays as the original design.

Nothing in these files has been built or run. Compiler findings come from reading `Ez.Compiler`; ABI statements come from the published Windows x64, SysV AMD64 and ARM64 rules.

| File | Covers |
| --- | --- |
| `PLAN_FINAL.md` | Direction, roadmap, decisions needed |
| `PLAN_FINAL_1_IR.md` | Phase 1: the IR and the backend rewrite |
| `PLAN_FINAL_2_CALLING.md` | Phase 2 and the failure ABI: receivers, destinations, the four failure forms, error transport |
| `PLAN_FINAL_3_ERRORS.md` | Phases 3 to 5: `fail`, fallible `init`, `error` types, `fault`, operators, Rain |

---

## 1. Direction

1. **Build an IR now.** The AST stays the resolved, editor-facing project model and is never mutated by lowering. A new lowering pass generates a small structured IR from it. Backends print the IR. This replaces the "rewrite the AST" idea from the previous draft.
2. **Fix the total calling conventions on the way.** Struct `me` becomes a reference. `piece`, `tuple` and `aspect` values are constructed in place through a destination, so ownership moves pass pointers instead of copying stack storage.
3. **Use `PLAN_DRAFT.md`'s four failure forms.** `[Direct]`, `[Result]`, `[OutParam]` and `[Sentinel]`, chosen per function by result category and a per-target ABI rule. The success value always travels the way it would in a total function.
4. **Error handling lands after the IR**, in this order: `fail` and `!?`, fallible `init`, then `error` types with `fault` and `!!`.

### Why the convention changed back

The previous draft returned an `EzError*` from every fallible function and passed the result through a hidden destination. On the success path that is equal to `PLAN_DRAFT.md` for no-result and large-value functions, and worse for the two most common cases:

| Result | `PLAN_DRAFT.md` | Previous draft |
| --- | --- | --- |
| None | status in return register | same cost |
| Large inline value | destination + status | same cost |
| Small value | value and status in the return register (where the ABI allows) | value stored to memory and reloaded |
| Heap pointer or borrow | pointer in the return register | pointer stored to memory and reloaded |

So the value transport is `PLAN_DRAFT.md`'s. The error itself only moves on the failure path, and it goes on `PLAN_DRAFT.md`'s pending list (`Ez__fault`), which costs nothing on the success path. Details in `PLAN_FINAL_2_CALLING.md`.

---

## 2. Roadmap

Each phase ends with `Ez.Tests\Run-All.bat` passing and the Rain examples building.

| Phase | Work | Detail |
| --- | --- | --- |
| 0 | Groundwork: verify and fix operator associativity and precedence; add tests that pin evaluation order and cleanup counts for current behaviour. | section 3 below |
| 1 | IR, lowering pass, C printer. Existing C signatures unchanged. Old writer removed at the end. | `PLAN_FINAL_1_IR.md` |
| 2 | Total conventions: struct `me` by reference, in-place construction, defined evaluation order. | `PLAN_FINAL_2_CALLING.md` |
| 3 | `fatal`, `fail`, `!?`, effect analysis, failure forms, fallible `init` with field tracking. | `PLAN_FINAL_3_ERRORS.md` |
| 4 | `error` category, `fault`, `!!`, propagation, entry-point reporting. | `PLAN_FINAL_3_ERRORS.md` |
| 5 | `??`, condition normalization, Rain migration. `??` is independent and can move earlier. | `PLAN_FINAL_3_ERRORS.md` |
| 6 | Measured tuning per target; shader backend on the same IR. | `PLAN_FINAL_2_CALLING.md`, section 7 |

Phases 1 and 2 change no language semantics except struct `me`. Unblocking ECS `init` happens in phase 3.

---

## 3. Phase 0: groundwork

- **Operator parsing.** `parseNode` loops while the next operator's precedence is `>=` the minimum, and `parseBinaryOperator` parses its right side with the same precedence. That reads as right-associative: `a - b - c` would parse as `a - (b - c)`. `+` and `-` also share a level with comparisons. The current C writer prints operands flat, so the C compiler re-parses the text and hides this for built-in operators. Overloaded operators emit nested calls and may already be wrong. **Done:** confirmed for overloaded operators (`va - vb - vc` gave 9 instead of 3) and fixed; see `Pass\Numerics\OperatorGrouping.ez`.
  - Add tests: `a - b - c`, `a / b / c`, `a + 1 < b`, and a chain of overloaded struct operators.
  - Fix the parser if they fail. The IR preserves tree shape, so this must be right before phase 1.
- **Test layout.** Split `Ez.Tests\Pass` into one folder per related category, since Ez parses every module in a folder. Keep each folder's `.ez` cache between runs; `-rebuild` remains available to check the cache. Record suite time before and after.
- **Baseline tests.** Add tests for behaviour the IR must keep: evaluation order of call arguments with side effects, skipped right operands of `and`/`or`, and cleanup counts on `return` and `break` (counting `fini` calls).
- **Regression signal.** Generated C will differ after phase 1, so the signal is the test suite, the Rain examples, and these new tests.

---

## 4. Decisions needed

Recommendations first. Each links to the section with the reasoning.

1. **Error transport: pending list (`Ez__fault`) plus a status in the return value.** Recommended. *Decided:* Use recommended - Other bit-tricks remain available as options for future problems, but aren't the most optimal way to handle sentinel pointers right now.
2. **One fault in flight; `next` used as a stack.** A handler only sees the error raised by the call it guards. Cleanup code must be total, but may raise and handle its own faults internally (`PLAN_FINAL_2_CALLING.md`, section 5). *Decided:* Use semantic analysis to prevent conditions which would allow for "double-up" of the same error kind -- Do this later when we harden around what's working.
3. **Struct `me` semantics.** Always a reference; assigning `me.x` in a method changes the caller's value. Calling a mutating method on a `const` binding or a temporary is an error. "Mutating" is inferred from the body (`PLAN_FINAL_2_CALLING.md`, section 2). *Decided:* accepted as written. `const` is meant to lock down API boundaries, not to permeate project code. Syntax for an intentionally `const` `me` is deferred until it becomes pertinent.
4. **Default return of `piece` and `tuple`.** *Decided:* borrowed by default, for parameters and returns alike; moving them requires explicit `in`/`out`. `SPEC.md` ("Function Parameters & Return Bindings") now says so, matching `PLAN_DRAFT.md`.
5. **`in` on `piece`.** *Decided:* `tuple` and `piece` both allow `in`/`out` (`Ez.Examples/CUB/CUB1.ez` depends on it; `SPEC.md` is incomplete here). Today an `in`/`out` of a `tuple`/`piece` is a shallow value-copy move, and phase 2 keeps that. The end goal is size-dependent: large types use an owning-reference move chosen by the calling-convention rules, with internal configuration (possibly a per-type attribute) so the two can be A/B benchmarked. Moving one owning `tuple`/`piece` into another place is always a shallow value move, whether the source is a local copy or an owning reference (`someGlobal.myPiece = take localPiece`); the source is invalidated either way.
6. **Operator precedence.** One left-associative level for `!?`, `??` and `!!`, so each handler covers everything on its left (`PLAN_FINAL_3_ERRORS.md`, section 2).
7. **`fault "text"`.** *Decided:* not supported; it was left over from an earlier design. `fault` always takes an error value and is the only way to raise one. `fail` is always an empty action with no payload.
8. **Raw C resources under implicit propagation.** *Decided:* Hand-written frees leak when a call in between faults. *This is expected behavior*. All hand-written C code remains as-is written and owner responsible for cleanup. We need to cleanup any Rain Shaders init code which may make this memory mistake by wrapping loads in them in a `memory`/`object` types with `fini` now.
9. **Generic functions.** One inferred effect per generic function (union over specializations) first; per-specialization later if it forces needless handlers.
10. **Inferred effects and the build cache.** A body change in one module can change a C signature that other modules call. How `build.ini` invalidates dependents was not checked. Must be settled before phase 3. -- *Decided:* Use `-rebuild` arg for sanity when result of build state is uncertain.

---

## 5. Deferred

- Rename `@extern(...)` (`ExternAttribute`) to `@C(...)` (`CAttribute`), leaving room for per-backend overrides later (`@GLSL(...)`, `@HLSL(...)`). `@C` means "this symbol must match C's design". On a function, an empty `@C` selects the C calling convention while keeping Ez's name mangling, and `@C("name", size, align)` gives exact interop details. On a field, local or global, an empty `@C` lowers to the Ez name as the exact symbol. Not scheduled; do it at whichever phase suits, at the latest when Ez conventions start to differ from C's for ordinary functions.
- Explicit `out t T` parameters. Phase 2's destination machinery is what they would use.
- Re-raising a caught error; `!!` handlers that produce a value.
- Source file and line in errors.
- Effect declarations for traits, function values and `@extern`. Until then, effectful functions cannot be used through them.
- Chaining errors ("caused by") through `next`.
- Thread-local `Ez__fault` (a plain global until threading exists).

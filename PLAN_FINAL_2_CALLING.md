# Phase 2 and the failure ABI: calling conventions

Part of `PLAN_FINAL.md`. Sections 1 to 3 are phase 2 (total functions). Sections 4 to 6 define the failure forms that phase 3 switches on. Section 7 is later tuning.

Principle: **the success value travels the same way whether or not the function can fail.** Failure only adds a status.

---

## 1. How values travel

| Result | Transport | Reason |
| --- | --- | --- |
| None | nothing | |
| Primitive, `enum`, small `struct`/`union` | return register | Stays out of memory. |
| Large `struct`/`union` | destination | C would use a hidden pointer anyway; an explicit one lets Ez build in place. |
| `piece`, `tuple` (constructed or `out`) | destination, always | Owned inline storage is built once where it will live. Moves pass a pointer. |
| `aspect` `init` | destination, always | The destination is the reserved ECS SoA slot. Aspects never exist anywhere else. |
| `object`, `memory`, `entity` | pointer in return register | Size of the instance is irrelevant. |
| Borrow (`ref T`, default-borrow results) | pointer in return register | |
| Weak reference (`T!`) | as a 2-word value: destination | Multiword; no spare pointer value. |

"Small" is a per-target rule in the target profile, not a fixed byte count:

| Target | A struct is returned in registers when |
| --- | --- |
| Windows x64 | its size is exactly 1, 2, 4 or 8 bytes |
| SysV AMD64 (Linux, macOS x64) | up to 16 bytes, by field class |
| ARM64 | up to 16 bytes |

Unverified targets use the Windows rule, which is the most conservative.

### Destinations

- For an inline type, the destination *is* `me`. `T__init(T* me, args)` already exists; construction at a place calls it directly. The by-value wrapper `T(args)` for inline types is no longer needed.
- For other functions returning a large value, the destination is a trailing hidden parameter: `void f(args..., T* ez_result)`.
- Parameter order everywhere: receiver, declared parameters, hidden destination.
- The destination may be passed directly only when it is fresh: a new local declaration, a temporary, a not-yet-assigned field of `me` inside `init`, or an ECS slot. Any other target (a live variable, a global, a field reached through a borrow) is built in a temporary and committed afterwards. This keeps `x = f(x)` correct and preserves the old value if the call fails.
- No `restrict` until Ez can prove the aliasing contract.

### What this buys (your "less stack movement" point)

| Case | Today | Phase 2 |
| --- | --- | --- |
| `var s = Shader(...)` | wrapper builds a local `me`, returns a copy | built in `s` |
| `me.shader = Shader(...)` inside `init` | copy into the field | built in the field |
| Aspect `init` | not expressible | built in the SoA slot |
| Passing an owned `tuple` to an `in` parameter | pointer (already) | pointer; unchanged |
| Returning an owned `tuple` up three calls | up to three copies | one construction, pointer passed down |

The C compiler cannot be relied on to remove the wrapper's copy, because `me`'s address is passed to `__init`.

---

## 2. Receivers and parameters

### Struct `me` by reference

Today a struct method receives `struct T me` by value, so assigning `me.x` inside a method changes a copy.

- `me` becomes a reference for every type category. In the IR it is a place operand.
- A method that assigns `me`, or calls a mutating method on `me`, is *mutating* (inferred, like effects).
- Mutating methods need a writable receiver: not a `const` binding, not a temporary.
- Non-mutating methods accept any receiver; a temporary receiver is stored in a temporary first.
- C prints `T* me` or `const T* me`. Shader backends print `inout`/`in`.

This is not slower for typical math structs on Windows x64: any struct larger than 8 bytes (a `Vec3` is 12) is already passed as a pointer to a caller-made copy. By-reference removes that copy. Structs of 8 bytes or less with non-mutating methods can stay by value as a later optimization.

### Parameters

| Mode | Transport | Notes |
| --- | --- | --- |
| Primitive, `enum`, `struct`, `union` | by value | Large ones may later pass by `const` pointer when not mutated (already allowed by `SPEC.md`). |
| Borrow (`ref`, default for reference types) | pointer | |
| `in object` | owning pointer | |
| `in tuple`, `in piece` (both allowed; `Ez.Examples/CUB/CUB1.ez` depends on it) | pointer to the caller's storage | The callee owns the contents from entry. The caller treats its storage as moved-from. |
| Hidden destination | pointer | section 1 |

Phase 2 keeps today's shallow value-copy move for `in`/`out` of `tuple` and `piece`. The pointer transport in the table is the planned size-dependent optimization for large types and will sit behind an internal option (possibly a per-type attribute) for A/B benchmarks. A move from one owning place into another is always a shallow value move, whatever the source's transport.

`in` arguments are consumed on entry whether or not the callee later fails. The callee cleans them up on its failure path.

---

## 3. Phase 2 checkpoints

- Struct method mutation visible to the caller; mutating call on `const` or temporary rejected.
- Nested constructors build in place (inspect generated C for `Shader` inside a pipeline type).
- `x = f(x)` and assignment to a global read by the callee stay correct.
- Argument evaluation order tests from phase 0 still pass.
- Suite and Rain pass. Compare Rain frame times before and after as a sanity check, not a target.

### Status

Done:

- Struct `me` by reference, mutating-method inference, rejection on `const` and temporary receivers.
- `init` of an inline type (`struct`, `union`, `piece`, `tuple`) calls `T__init` on the storage directly. A new local and a field of `me` inside `init` (when the assigned value does not use `me`) are built in place; every other target is built in a temporary and committed afterwards. Test: `Pass/Types/ConstructInPlace.ez`.
- Hidden trailing destination (`T* ez_result`) for `func` results that are a `piece`, a `tuple`, a weak reference, or a `struct`/`union` not returned in a register (Windows rule for now: size other than 1, 2, 4 or 8 bytes). `return T(args)` builds in the destination; a call passes a new local directly and uses a temporary for any other target. `@extern` functions and types keep C's convention. Test: `Pass/Types/ReturnDestination.ez`.

Still open in phase 2:

- The by-value wrapper `T(args)` is still emitted for inline types, although calls no longer use it.
- The register rule is hard-coded to Windows x64; it moves into the target profile when a second target is verified.

Found on the way, both older than phase 2 and not fixed yet:

- A global whose initializer is a constructor call (`var shared Pair = Pair(1, 2)`) is rejected with "initializer is not constant".
- A global is emitted in C at its position in the source, so a function above it that uses it fails to compile in C ("undeclared"). Globals need to be declared before all function bodies.

---

## 4. The four failure forms

Status type: `typedef unsigned char EzStatus;` with `0` success, `1` fail, `2` fault. The success test is "is it zero".

| Form | Used when the result is | C signature | Success test |
| --- | --- | --- | --- |
| `[Direct]` | none | `EzStatus f(args)` | `status == 0` |
| `[Result]` | a value where `{ T item; EzStatus status; }` is register-returned on the target | `struct EzResult_T f(args)` | `r.status == 0` |
| `[OutParam]` | any other inline value; all `piece`/`tuple`/`aspect` construction; weak references | `EzStatus f(args, T* ez_result)` | `status == 0` |
| `[Sentinel]` | a single pointer: `object`, `memory`, `entity`, borrow, raw pointer | `T* f(args)` | pointer is not a failure value |

Applied to `PLAN_DRAFT.md`'s examples, with corrections:

| Function | Form |
| --- | --- |
| `func me.grab(in t T)`, any function with no result | `[Direct]` |
| `init` of `piece`, `tuple`, `aspect`: `EzStatus T__init(T* me, args)` | `[OutParam]` |
| `func get() LargeStruct` | `[OutParam]` (`PLAN_DRAFT.md` labelled it `[Result]`) |
| `func get() Int`, `func get() Bool`, enum results | `[Result]` on all targets |
| `func get() Int64`, `Num64` | `[Result]` on SysV and ARM64; `[OutParam]` on Windows x64 |
| `init` of `object`, `entity`, `memory` (the wrapper) | `[Sentinel]` |
| `func me.link() ref T`, borrowed results | `[Sentinel]` |

On Windows x64, `[Result]` only applies to payloads of 4 bytes or less (`Int`, `Num`, `Bool`, enums, small structs), because the pair must total 8 bytes. That still covers a lot of real code.

### `[Sentinel]` failure values

| Callee | Failure value | Check |
| --- | --- | --- |
| One escaping effect, result cannot be `nil` | `NULL` | `if (!p)` |
| Otherwise | `&Ez__failed` for fail, `&Ez__faulted` for fault | compare with one or both addresses |

- The two sentinels are real objects defined once in the runtime translation unit and declared `extern` in `Ez.h`. A `static` in the header would give every module its own pair.
- A real object's address cannot equal any valid pointer, including raw C pointers, so this form is safe for `T*` results too. `(void*)-1` is avoided: it is implementation-defined in C.
- Most constructors are the first row, which is the cheapest check there is.
- The caller checks before dereferencing, registering ownership or running cleanup on the pointer.

### Rules for all forms

- The result is usable only on success. A failed `[Result]` payload is zero-filled and never read. A failed destination is uninitialized from the caller's view; the callee has already cleaned up anything it built there.
- The form is fixed per function signature and effect. Declarations, definitions and all callers must agree. A total function used where a fallible one is expected needs a wrapper; this only matters once traits and function values carry effects.
- `@extern` functions keep their declared C ABI.
- Status values, sentinels, `EzResult_T` and destinations never appear in Ez source.

---

## 5. Error transport

The error moves only on the failure path, so it goes where the success path never looks: a pending list, as in `PLAN_DRAFT.md`.

```c
extern struct EzError* Ez__fault;   /* thread-local once threading exists */
```

| Event | Code |
| --- | --- |
| `fault x` | `x->next = Ez__fault; Ez__fault = x;` then scope cleanup, then return the fault status |
| Propagation | scope cleanup, return the fault status. The list is not touched. |
| Handler entry | `e = Ez__fault; Ez__fault = e->next;` The handler now owns `e` and destroys it on exit. |
| Typed handler, no match | error stays on the list; propagate |
| `fail` | never touches the list |

Why a stack and not a single slot: scope cleanup runs while an error is pending. Cleanup must be total, but code it calls may raise a fault and handle it internally. With push and pop, that inner fault sits above the pending one and is removed again, so the pending error survives. A single slot would be overwritten.

Why the status says "fault" instead of testing the list: during that same cleanup, a call that plainly fails would otherwise be misread as a fault because the list is non-empty.

Semantics: one error per fault. The `next` field also serves the per-type freelist once the error is destroyed. Chaining several errors for one fault ("caused by") is possible later with the same field.

Cost summary:

| Path | Cost |
| --- | --- |
| Success | one test and an untaken branch per fallible call; no memory traffic for register results |
| `fail` | the branch plus cleanup |
| `fault` | allocation of the error, two writes to raise, two to catch |

---

## 6. Alternative: tagged pointers for `[Sentinel]`

Instead of sentinel objects plus the pending list, a pointer-returning function could return the error in the same word, marked by its lowest bit.

```c
uintptr_t r = (uintptr_t)Mesh(args);
if (r & 1) {                       /* failed */
	struct EzError* e = (struct EzError*)(r - 1);
	/* e == &Ez__fail means plain fail; anything else is the owned error */
}
struct Mesh* mesh = (struct Mesh*)r;
```

It works because every heap instance and every error is at least pointer-aligned, so bit 0 of a real pointer is always zero.

| | Sentinel objects (recommended) | Tagged pointer |
| --- | --- | --- |
| Success check, result cannot be `nil` | `test rax, rax` | `test al, 1` |
| Success check, result may be `nil` | load address, compare (once or twice) | `test al, 1` |
| Carries the error | no; uses `Ez__fault` | yes |
| Raw C pointers, borrows of byte-aligned data | supported | not supported: bit 0 may be set legitimately |
| Portability | plain pointer comparisons | pointer-to-integer casts; breaks on strict-provenance targets such as CHERI |
| Number of mechanisms | one for all forms | a second one beside the status forms |

Recommendation: sentinels. The tagged form only wins for nullable pointer results, and the pending list is needed anyway for `[Direct]`, `[Result]` and `[OutParam]`. It can be revisited in phase 6 for nullable results if measurements show the extra compare matters.

---

## 7. Later tuning (phase 6)

Each item is measured on Rain and checked in generated assembly before it becomes default.

- Small non-mutating struct receivers by value.
- Large non-mutated struct parameters by `const` pointer.
- `restrict` on destinations where aliasing is proven impossible.
- Tagged pointers for nullable `[Sentinel]` results.
- Folding single-use temporaries back into expressions in the C printer.
- Per-specialization effects for generic functions.

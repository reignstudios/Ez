# Calling conventions (C backend)

Part of the [Ez language specification](../Overview.md).

> **Review:** this chapter was written from the calling-convention plans when they were removed, and has not been reviewed as specification text. Remove this note once the chapter has been read through.

Nothing here is visible in Ez source: status values, sentinels, `EzResult_T` and destinations never appear there. It describes how the C backend lowers calls, and `@C` functions and types always keep C's own convention.

Principle: the success value travels the same way whether or not the function can fail. Failure only adds a status.

## Evaluation order

- Receiver, then arguments, left to right, each evaluated once.
- The right side of `and` / `or` is evaluated only when needed.

## How values travel

| Result | Transport |
|---|---|
| None | nothing |
| Primitive, `enum`, small `struct`/`union` | return register |
| Large `struct`/`union` | destination |
| `piece`, `tuple` (constructed or `out`) | destination, always |
| `aspect` `init` | destination, always: the reserved ECS SoA slot |
| `object`, `memory`, `entity` | pointer in return register |
| Borrow (`ref T`, default-borrow results) | pointer in return register |
| Weak reference (`T!`) | return registers where a `struct` of its size is returned by value (two words; three for a trait), otherwise destination |

"Small" is a rule of the target, named by `Returns` in `[ABI]` of the target profile ([Modules.md](Modules.md), "The target profile"):

| `Returns` | A `struct` or `union` is returned by value when | A value with its status (`[Result]`) when the value is | Used for |
|---|---|---|---|
| `Windows64` | its size is exactly 1, 2, 4 or 8 bytes | 4 bytes or less | Windows x64 |
| `Registers16` | its size is 16 bytes or less | such that the pair is 16 bytes or less: up to 15 bytes, less the padding its alignment adds | System V x64 (Linux, macOS), ARM64 |
| `Primitives` | never | never | a target whose convention is not known |

- **The rule is a speed choice and not a correctness one.** A value that is not returned by value goes through a destination, and both are correct C on every target; the C compiler follows the platform's convention either way. A rule that does not match the platform costs a copy and never a wrong result.
- The sizes are those the compiler computes from the target profile. `Registers16` does not look at the classes of the fields. On Linux x64 that is exact: GCC and Clang return every `struct` of 16 bytes or less in registers, whatever its fields (measured with `Ez.Utils/Probe/Returns.sh`). On a target where a shape is returned in memory after all, the C compiler handles it.
- A weak reference with a status is always `[OutParam]`: the pair is more than two words.

### Destinations

- For an inline type, the destination is `me`: construction at a place calls `T__init(T* me, args)` directly.
- For other functions returning a large value, the destination is a trailing hidden parameter: `void f(args..., T* ez_result)`.
- Parameter order everywhere: receiver, declared parameters, hidden destination.
- The destination is passed directly only when it is fresh: a new local declaration, a temporary, a not-yet-assigned field of `me` inside `init`, or an ECS slot. Any other target is built in a temporary and committed afterwards. This keeps `x = f(x)` correct and preserves the old value if the call fails.
- No `restrict` until Ez can prove the aliasing contract.

## Parameters

| Mode | Transport |
|---|---|
| Primitive, `enum`, `struct`, `union` | by value |
| Receiver (`me`) | pointer, for every category ([Functions.md](Functions.md)) |
| Borrow (`ref`, default for reference types) | pointer |
| `in object` | owning pointer |
| `in tuple`, `in piece` | shallow value-copy move today; a pointer to the caller's storage is planned for large types |
| Hidden destination | pointer |

- A move from one owning place into another is always a shallow value move; the source is invalidated either way.
- `in` arguments are consumed on entry whether or not the callee later fails. The callee cleans them up on its failure path.

## Failure forms

Status type: `typedef unsigned char EzStatus;` with `0` success, `1` fail, `2` fault.

| Form | Used when the result is | C signature | Success test |
|---|---|---|---|
| `[Direct]` | none | `EzStatus f(args)` | `status == 0` |
| `[Result]` | a value where `{ T item; EzStatus status; }` is register-returned on the target | `struct EzResult_T f(args)` | `r.status == 0` |
| `[OutParam]` | any other inline value; all `piece`/`tuple`/`aspect` construction; weak references | `EzStatus f(args, T* ez_result)` | `status == 0` |
| `[Sentinel]` | a single pointer: `object`, `memory`, `entity`, borrow, raw pointer | `T* f(args)` | pointer is not a failure value |

On Windows x64, `[Result]` only applies to payloads of 4 bytes or less, because the pair must total 8 bytes.

### `[Sentinel]` failure values

| Callee | Failure value | Check |
|---|---|---|
| One escaping effect, result cannot be `nil` | `NULL` | `if (!p)` |
| Otherwise | `&Ez__failed` for fail, `&Ez__faulted` for fault | compare with one or both addresses |

The two sentinels are real objects defined once in the runtime translation unit and declared `extern` in `Ez.h`.

### Rules for all forms

- The result is usable only on success. A failed `[Result]` payload is zero-filled and never read. A failed destination is uninitialized from the caller's view; the callee has already cleaned up anything it built there.
- The form is fixed per function signature and effect. Declarations, definitions and all callers must agree.

## Error transport

The error moves only on the failure path, on a pending list:

```c
extern struct EzError* Ez__fault;   /* thread-local once threading exists */

struct EzErrorKind { const char* name; void (*free)(struct EzError*); };
struct EzError { const struct EzErrorKind* kind; struct EzError* next; };
```

| Event | Code |
|---|---|
| `fault x` | `x->next = Ez__fault; Ez__fault = x;` then scope cleanup, then return the fault status |
| Propagation | scope cleanup, return the fault status. The list is not touched. |
| Handler entry | `e = Ez__fault; Ez__fault = e->next;` The handler now owns `e` and destroys it on exit. |
| Typed handler, no match | the error stays on the list; propagate |
| `fail` | never touches the list |

- The list is a stack because scope cleanup runs while an error is pending, and code it calls may raise and handle a fault of its own.
- A typed handler compares `e->kind == &SetupError__kind`. A catch-all, a replacement fault and the entry point destroy an error through its descriptor without knowing its type.
- One error per fault. The `next` field also serves the per-type freelist once the error is destroyed.

## Inlining

- **A function that only its own module calls is written `static inline`.** The word matters to the C compiler: GCC inlines a function declared `inline` up to a far larger size than one that is not (200 against 30 instructions at `-O3`). A function other modules call is written without it and keeps its symbol; `-flto` (`/GL` and `/LTCG` for MSVC) inlines it between modules in the optimized build modes.
- **`@inline`** ([Functions.md](Functions.md), "`@inline`") is written with a macro of `Ez.h`:
	- `EZ_INLINE_LOCAL` for a function of one module: `static inline __attribute__((always_inline))` for GCC and Clang, `static __forceinline` for MSVC.
	- `EZ_INLINE_SHARED` for one that other modules call, on its definition only: `extern inline __attribute__((always_inline))` for GCC and Clang, which keeps the symbol of the function (C99). Calls in its own module are always replaced. Calls from another module are replaced in a build with `-flto`, and are ordinary calls in a build without it. MSVC has no such form for a function with a symbol, so the macro is empty there and the linker decides.
- **`InlineLimit`** in `[C]` of the entry module's configuration file ([Modules.md](Modules.md), "Configuration files") is the size up to which the C compiler inlines a function that is not `@inline`. It is given to every module and to the link: `--param max-inline-insns-single` and `--param max-inline-insns-auto` for GCC, `-inline-threshold` for Clang. The two count differently, so one number does not mean the same for both. MSVC has no such limit and ignores it; `-O3` there passes `/Ob3`.

## Later tuning

Each item is to be measured before it becomes the default.

- Small non-mutating struct receivers by value.
- Large non-mutated struct parameters by `const` pointer.
- `restrict` on destinations where aliasing is proven impossible.
- Tagged pointers (lowest bit) for nullable `[Sentinel]` results.
- Folding single-use temporaries back into expressions in the C printer.
- Per-specialization effects for generic functions.

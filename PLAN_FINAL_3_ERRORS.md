# Phases 3 to 5: error handling

Part of `PLAN_FINAL.md`. Depends on the IR (`PLAN_FINAL_1_IR.md`) and the conventions (`PLAN_FINAL_2_CALLING.md`).

---

## 1. Source semantics

| Outcome | Meaning | Handling |
| --- | --- | --- |
| Success | Call completed; result available. | A successful optional result may still be `nil`. |
| `fail` | Expected failure, no payload. | Must be handled at the call site with `!?`. Use `!? fail` to pass it on. |
| `fault <error>` | Recoverable failure carrying one owned error. | Handle with `!!`; otherwise it propagates after scope cleanup. |
| `fatal <message>` | Unrecoverable. | Prints to stderr and calls `abort()`. No cleanup, no finalizers. |

- `fail` never carries a value. `fault` requires an error value and is the only way to raise one; there is no `fault "text"` shorthand and no built-in message error.
- *Total* means no `fail` or `fault` can escape. A total function may still call `fatal`.
- A function may both fail and fault. `!?` never catches a fault; `!!` never catches a fail.
- Must be total: `fini`, operator overloads, `iter` bodies, global initializers, and `struct`/`union` initializers. A function that *returns* a struct may fail; use one as a factory when building a struct can fail.
- Cleanup never lets a fault escape. Code called from cleanup may raise and handle faults internally.
- A `for` body consuming an iterator may exit with `fail`/`fault`; it runs the same yield cleanup as `return`.

---

## 2. Operators

- `a ?? b`: evaluates `b` only when `a` succeeded with an invalid value (`false`, `nil`, or a stale weak reference). The right side is a value or a path-ending statement; on a `Bool` a value must be a `Bool`.
- `a !? b`: evaluates `b` only when `a` failed.
- `a !! e SetupError { ... }`: runs when `a` faulted with exactly that error type. Clauses are tried in source order; an unmatched fault propagates.
- `!! { ... }`, `!! fatal ...` and `!! fault ...` catch every fault and must come last. A replacement fault destroys the old error after the new one is built.
- The right side of `!?` is a value, a path-ending statement (`return`, `break`, `fail`, `fault`, `fatal`), or a block that ends the path.
- A `!!` handler in a value position must end the path. In statement position it may fall through.
- The binding `e` is borrowed for the handler body and cannot escape. The error is destroyed when the handler exits.
- A variable declared from a handled expression is initialized only where every surviving path produced a value.

### Precedence (decision 6)

One level for `!?`, `??` and `!!`, left-associative, above assignment and below `or`. Each handler applies to everything on its left.

| Source | Meaning |
| --- | --- |
| `a !? b ?? c` | `(a !? b) ?? c` |
| `a ?? b ?? c` | `(a ?? b) ?? c`; `c` still runs only when needed |
| `x = load(p) + 1 !? 0` | `x = ((load(p) + 1) !? 0)` |
| `a ?? b !? c` | `(a ?? b) !? c`; write `a ?? (b !? c)` to handle only `b` |
| trailing `!!` chain | covers the whole expression before it |

### Syntax notes

- Block handlers inside an `if` or `for` condition clash with the body brace. Require parentheses there.
- Reserving `!?` and `!!` rules out a future suffix `x!` operator. Prefix `!x` stays.
- `T?` and `T!` are read only directly after a type name, so they do not collide.

### Conditions

One shared test for "is valid", used by `if x`, `!x`, `x == nil`, `x != nil` and `??`:

| Type | `x` means |
| --- | --- |
| `Bool` | is true |
| Optional (`T?`) | is not `nil` |
| Weak (`T!`) | pointer is not null and the generation matches |

---

## 3. Effect analysis

- Two bits per function: `mayFail`, `mayFault`. Computed to a fixed point over direct calls, including recursion.
- `!?` removes the incoming fail and keeps the effects of its right side. A typed `!!` keeps `mayFault`. A catch-all removes it unless the handler itself faults.
- Aliases and forwarding initializers take the effect of their target.
- The effect picks the failure form (`PLAN_FINAL_2_CALLING.md`, section 4), so it is part of the function's ABI.
- Effectful functions cannot be used through traits, function values or `@extern` yet.
- Diagnostics show the cause: "`f` may fault because it calls `g` (file:line)".
- Ownership analysis records a cleanup list at every call that can fail, at `fail`, and at `fault`, the same way it does for `return`. `ReturnFlow` treats `fail`, `fault` and `fatal` as path-ending.

---

## 4. Lowering examples

```Ez
var count = parse(text) !? 0            # [Result]
var mesh = Mesh(device, path) !? fail   # [Sentinel], result cannot be nil
```
```c
struct EzResult_Int32 ez_t0 = parse(_text);
int32_t _count = ez_t0.status ? 0 : ez_t0.item;

struct Mesh* _mesh = Mesh(_device, _path);
if (!_mesh) { /* scope cleanup */ return 1; }
```

```Ez
var x = setup()                         # [OutParam], may fault
	!! e SetupError { IO.write("Setup: %s\n", e.message) return }
	!! fatal "crash"
```
```c
struct T _x;
if (setup(&_x)) {
	struct EzError* ez_e0 = Ez__fault;
	Ez__fault = ez_e0->next;
	if (ez_e0->kind == &SetupError__kind) {
		struct SetupError* _e = (struct SetupError*)ez_e0;
		/* handler body */
		ez_e0->kind->free(ez_e0);
		/* scope cleanup */
		return;
	}
	fputs("crash\n", stderr);
	abort();
}
```

Implicit propagation of a fault is: scope cleanup, then return the caller's own failure value. The pending list is untouched.

---

## 5. Fallible `init` (phase 3)

Needs only `fail`. This is what unblocks the ECS work and the constructors in Rain that currently return half-built values.

### Field tracking

Inside a fallible `init`, owning fields of `me` are tracked like locals:

- At each failure exit, exactly the owning fields assigned on every path to that point are cleaned up.
- An owning field assigned on only some paths to a failure exit is a compile error, as for locals today.
- Non-owning fields (numbers, structs, raw pointers) are not tracked.

This reuses the existing exit-frame machinery and delivers part of the "tracking initialized fields" work `SPEC.md` lists as deferred.

### Failure sequence

| Storage | Form | On failure |
| --- | --- | --- |
| `piece`, `tuple` | `[OutParam]` | Clean up initialized owning fields. The destination stays uninitialized for the caller. |
| `aspect` | `[OutParam]` into the SoA slot | Clean up fields. The enclosing entity `init` fails; the row is never published. |
| `object` | `[Sentinel]` | Clean up fields. The wrapper puts the storage on the type's dead list and increments `genID`, in case `me` was stored weakly during `init`. |
| `entity` | `[Sentinel]` | Clean up fields and aspect values. The wrapper removes the reserved slot with the existing swap-remove. |
| `memory` | `[Sentinel]` | Before `me(size)`: nothing to release. After: release the allocation. |

- `fini` does not run for an instance whose `init` failed.
- Base call `me(args)`: if the base fails, the derived fields assigned so far are cleaned up. If the derived `init` fails after the base succeeded, the base is fully destroyed, including its `fini`.
- An `all` loop that runs inside an entity `init` could observe the half-built entity. Unsupported for now; document it.

### Call site

```Ez
var pipe = Pipeline(context, shaders) !? {
	SDL.log("Could not create pipeline: %s", SDL.getError())
	return false
}
```

---

## 6. Error types (phase 4)

- A dedicated `error` category: heap-allocated, single owner, no weak references, no `genID`, no inheritance beyond the implicit root `Ez.Error`.
- Ordinary allocator and the per-type freelist heap types already have. Failing to allocate an error is fatal.

```Ez
error SetupError
{
	var me.issue Int
	var me.message Text
	init(issue Int, message Text) { ... }
}
```
```c
struct EzErrorKind { const char* name; void (*free)(struct EzError*); };
struct EzError { const struct EzErrorKind* kind; struct EzError* next; };
```

The header points at a per-type descriptor instead of holding an integer `kind`:

- A typed handler compares `e->kind == &SetupError__kind`.
- A catch-all, a replacement fault and the entry point can destroy an error without knowing its type.
- The entry point can print the error's type name. File and line come later.

Entry point: an unhandled fault prints the error type, destroys the error, runs normal Ez cleanup and exits nonzero. A `fail` escaping the entry point is a compile error.

---

## 7. Checkpoints

| Phase | Tests |
| --- | --- |
| 3 | `fatal` in a subprocess. Unhandled `fail` rejected. Fallback value, fallback block, `!? fail` relay. Recursion and nested calls. Each failure form at least once, including a nullable `[Sentinel]` result. Assignment to a live owner keeps the old value on failure. Evaluation order with a failing middle argument. |
| 3 (`init`) | Partial-init cleanup counts for `piece`, `tuple`, `object`, `entity`, `memory`. Base-call failure in both directions. `fini` not run. Entity count restored. Stale weak reference after failed `init`. |
| 4 | All three outcomes from one function. Typed and catch-all handlers. Unmatched propagation through two frames. Replacement fault. A fault raised and handled inside cleanup while another is pending. Unhandled fault at the entry point. |
| 5 | `??` chains, conditions on optional and weak values, precedence cases from section 2. |

---

## 8. Rain migration (phase 5)

| Today | After |
| --- | --- |
| `Context.setup() Bool` after a trivial `init` | fallible `init`, or `setup()` that fails |
| `piece Shader` `init` returns early with `gpuShader = nil` | `init` fails; no half-built `Shader` exists |
| `if pipe == nil { ...; C.Lib.exit(n) }` | `!? { ... }` or `!! fatal ...` |
| Manual `SDL.free` on each early return | wrapper type with `fini` (decision 8) |

Order: `Shader`, then pipeline and mesh creation, then `Context`, then the examples. Verify teardown on a forced failure of each.

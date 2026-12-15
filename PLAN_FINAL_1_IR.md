# Phase 1: IR and backend rewrite

Part of `PLAN_FINAL.md`. Goal: the same language and the same C signatures as today, produced through an IR. No error handling yet.

---

## 1. Why

| Problem today | Where | What the IR gives |
| --- | --- | --- |
| The C writer prints each expression straight to text. Nothing can be emitted "before" the expression being written. | `Builder_C-Call.cs`, `Builder_C-BinaryOperator.cs` | Calls become statements with temporaries, so a failing call can be checked anywhere. |
| C leaves operand and argument evaluation order unspecified, and Ez inherits that. | same | Order is fixed by the lowering pass. |
| Pointer depth, upcasts, weak conversions and `&`/`*` marks are recomputed at every use site. | `writePointerMarks`, `writeUpcastNode`, `getResolvedPointerDepth` | Computed once during lowering and stored in the IR. |
| Generic and `def` specialization is backend state. | `activeGenerics`, `activeFunctionValues` | One IR function per specialization. |
| Struct `me` is passed by value. | `isPointerWhenPassed` is false for `struct` | Receivers are explicit operands (phase 2 changes them). |
| Shader backends would have to duplicate all of this. | | Backends only print. |

---

## 2. Roles

| Layer | Owns | Does not do |
| --- | --- | --- |
| AST (existing) | Names, types, bindings, ownership and definite-assignment rules, effects, diagnostics. The editor-facing model. | Is not modified by lowering. No synthetic nodes. |
| Lowering (new) | Turns one resolved function into IR: order, temporaries, conventions, cleanup placement, iterator expansion, specialization. | Reports no language errors, except "not supported on this target". |
| IR (new) | Small, concrete, typed description of what runs. | Has no generics, overloads, implicit conversions or ownership rules. |
| Backend | Prints IR as C (later GLSL, HLSL). Drives the C compiler. | Makes no semantic decisions. |

One addition to the AST side: ownership analysis must record a cleanup list at every point a function can exit. It does this for `return` and `break` today (`ExitFrame.collect`). Phase 3 adds calls that can fail.

---

## 3. IR shape

Structured, not a flow graph. C, GLSL and HLSL all want structured control flow, and GLSL has no `goto`.

Plain data: each node is a kind tag plus fields, walked with `switch` statements. No visitors or virtual dispatch, so it ports directly to Ez later.

### Containers

| Item | Contents |
| --- | --- |
| `IrModule` | Concrete types with layouts, globals, functions, imported symbols. |
| `IrFunction` | Symbol name, parameters with passing mode, return form, locals (including temporaries), body. |
| `IrType` | Primitive, named aggregate, pointer to a type, weak reference. Always concrete. |

### Places (things with storage)

| Place | Example |
| --- | --- |
| `local` | a variable, parameter or temporary |
| `global` | a module variable |
| `field(place, field)` | `me.window`; includes the `base` step for upcasts |
| `element(place, value)` | `items[i]` |
| `target(value)` | the storage a pointer or borrow refers to |

C prints a place as an lvalue, and passes it as a pointer. A shader backend prints a passed place as an `inout` argument.

### Values (no side effects, no calls)

Constants, `read(place)`, `addressOf(place)`, primitive unary and binary operations, comparisons, casts, weak-validity tests.

### Statements

| Statement | Notes |
| --- | --- |
| `assign(place, value)` | |
| `call(function, arguments, result place or none)` | Every call is a statement. Overloaded operators are calls. |
| `if(value, then, else)` | |
| `loop(body)` | Conditions become `if ... break` inside. |
| `block(label, body)`, `break(label)`, `continue` | Labelled blocks serve loops and inline iterator expansion. |
| `return(value or none)` | |
| `drop(place, mode)` | Cleanup: `_free` or `_kill`. |
| `freeScope(body)` | Depth increment, body, drain. |
| `abort(message)` | For `fatal` (phase 3). |

Every statement keeps its source token for diagnostics and, later, error provenance.

---

## 4. Lowering rules

- **Order.** Receiver, then arguments, left to right, each evaluated once. A call inside a larger expression goes to a temporary. Earlier operands in the same statement also go to temporaries if a later call could change what they read.
- **Short-circuit.** `a and b` / `a or b` stay as value operations when `b` has no calls. Otherwise they become `if` statements, so the right side is never hoisted out of its branch.
- **Loop conditions.** `for cond { }` becomes `loop { if !cond { break } ... }` when `cond` needs statements.
- **Temporaries.** Struct values are copied. Borrows are held as pointers. Owned values (`piece`, `tuple`, `out` objects) are held in owning temporaries that the consumer takes.
- **Cleanup.** The lists computed by ownership analysis become `drop` statements before each `return`, `break` and scope end.
- **Iterators.** `for x = iter(...)` is expanded here: the iterator body is inlined, `yield` becomes the loop body, the iterator's `return` becomes a `break` to a labelled block.
- **ECS.** `all` loops become plain loops over the entity or aspect arrays.
- **Specialization.** Generic types and `def` parameters are substituted while lowering, producing one concrete IR function each.
- **Constructors.** The storage wrapper and `__init` are both IR functions, as today.

### Generated C readability

Every nested call gets a temporary, so the C becomes longer:

```c
/* Ez: x = f(a) + g(b) */
int32_t ez_t0 = f(_a);
int32_t ez_t1 = g(_b);
_x = ez_t0 + ez_t1;
```

The C compiler removes these. If readability matters, the printer can fold a temporary back into its single use when no other call sits between them. Deferred.

---

## 5. Target profile

Lowering takes a description of the target:

| Setting | C | Shader (later) |
| --- | --- | --- |
| Pointers and heap | yes | no |
| Labelled break / `goto` | yes | no |
| Recursion | yes | no |
| Register-return size rule | per platform (phase 2) | not applicable |
| Fallible functions | yes | no |

Code that needs something the profile lacks is rejected with a diagnostic at the Ez source location. Shader work itself is phase 6; the profile exists from the start so nothing in the IR assumes C.

---

## 6. Migration

The old writer and the IR path can coexist, because both emit C functions with the same signatures.

| Step | Lowered through the IR | Check |
| --- | --- | --- |
| 1a | IR types, C printer, a debug dump of the IR as text. | Printer unit-level sanity on hand-built IR. |
| 1b | Functions using only locals, arithmetic, `if`, `for`, direct calls. Everything else falls back to the old writer per function. | Suite passes with both paths active. |
| 1c | Field access, pointers, upcasts, weak references, `as` conversions. | |
| 1d | Ownership: `take`, `copy`, `free`, `free { }`, scope cleanup. | Cleanup-count tests from phase 0. |
| 1e | Constructors, base `me(args)` calls, `memory` allocation, exit finalizers. | |
| 1f | Generics and `def` specialization. | |
| 1g | Iterators and `all` loops. | |
| 1h | Remove the fallback and the old expression writer. | Suite and Rain. |

Risks, highest first:

1. **Iterator expansion.** Today it is interleaved with writing (`Builder_C-iter.cs`, `activeYield`). It needs a clean restatement over labelled blocks.
2. **Generics.** The binding logic (`getBoundTypeName`, `getEmissionBindings`) must move from emission time to lowering time without changing which specializations exist.
3. **Per-module output and caching.** Header versus source emission and `isUsedByOtherModules` must produce the same file layout so `build.ini` caching keeps working.

File layout: `Ez.Compiler\Lowering\` for the IR types and the pass; `Builder_C*.cs` shrinks to the printer and compiler driver.

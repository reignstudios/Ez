# Construction and finalization

Part of the [Ez language specification](../SPEC.md).

## Constructors and base initialization (planned)

### Shared Rules
- **Construction**: `Type(args)` obtains storage, runs the selected `init`, and returns the initialized instance. The internal initializer receives existing storage and does not return a value.
- **Base call**: Inside an initializer, `me(args)` selects an initializer overload on the immediate base. It initializes that base subobject of the same instance.
- **Required call**: A derived initializer must invoke exactly one base initializer per construction when the base exposes initializers. Compiler-managed headers without a source initializer require no explicit call.
- **Implementation status**: Inline and fixed-size heap constructors use a storage wrapper and an internal initializer with explicit base calls. Concrete `memory` constructors obtain storage at the `me(size)` call site. Control-flow enforcement and tracking initialized fields are deferred.

### Inline Storage (`struct`, `piece`, `tuple`)
- **Construction**: The constructor wrapper creates an inline value, passes its address to the initializer, and returns the initialized value.
- **Base call**: Passes the address of the embedded base subobject. No heap allocation is involved.

### Fixed-Size Heap Storage (`object`, `entity`)
- **Construction**: The wrapper obtains storage for the concrete type, including freelist reuse or fresh allocation as applicable, then invokes the initializer. Entity registration belongs to the storage setup for the concrete instance.
- **Base call**: Passes the address of the embedded base subobject. It can occur anywhere in the initializer and does not allocate or register a second instance.

### Variable-Size Heap Storage (`memory`)
- **Construction**: The `Memory` base constructor allocates `sizeof(Memory) + size` bytes and initializes the header. The concrete constructor treats that allocation as storage for its own type and runs its initializer on it.
- **Base call**: Only `Memory` takes a required `size C.Size` parameter. Concrete constructors choose their own parameters and may compute the size in local variables before calling `me(size)`. The call evaluates its argument once and assigns the allocated storage to `me`. Accessing `me` before allocation, or omitting or repeating the call on an execution path, is currently unchecked and unsafe.

> **Review:** the heading says "planned", but the "Implementation status" bullet and the test suite show most of this in use. "Tracking initialized fields" is listed as deferred, while fallible `init` now tracks owning fields ([Errors.md](Errors.md)).

## Named initializers

- `init fromX(x Int) { ... }` declares a named initializer, called as `T.fromX(x)`. The same declaration can forward a call with `= T(x, 123)`.
- `init unit = T(1, 0)` declares a parameterless initializer accessed as `T.unit`. Each access constructs a value.
- An initializer alias can call another named initializer in the same type without qualification, as in `init unit = assume(1, 0)`.

## Finalizers

- Normal program termination finalizes live entities and owning globals in linked modules, including their owned fields. Shutdown invokes finalizers without reclaiming storage. Fatal termination can bypass finalization.

- A non-extern `object`, `memory`, `entity`, `aspect`, `piece`, or `tuple` can declare one `fini() { ... }` body. It receives `me` and takes no arguments or return value. Other value types (`enum`, `union`, `struct`, `trait`) never destruct and cannot declare one.
- Finalizers run during destruction, before owned fields are dropped, the entity is removed, or storage is recycled. The concrete destructor runs finalizers from the derived type to its bases. An owner's finalizer runs before those of its fields.
- When each kind is finalized:
	- `object`, `memory`: when the owner is destroyed. A deferred `free` runs the finalizers when the deferred destruction is processed.
	- `entity`: when it is killed, just before its aspects are destroyed and its slot is removed. A deferred `free` runs the finalizer when the deferred destruction is processed.
	- `aspect`: along with its owning `entity`, after the entity's own finalizer and before the slot is removed.
	- `piece`: at the end of its lifetime. An owning field is always finalized with its enclosing owner. An owning local is finalized at scope exit, or when it is replaced by assignment, only if it holds a valid value.
	- `tuple`: at the scope exit of a valid owning `var` local, or on an explicit `free`. A tuple whose ownership was transferred (`take`, `in` argument, `out` return) is finalized by its final owner only.
- A local is valid once its construction has succeeded and until its ownership is taken. A local that is unset, or whose `init` failed, is not finalized.
- `piece` and `tuple` storage is inline and cannot wait on a lost list, so their finalizers run at the drop point even inside a `free { ... }` scope. Only their owned heap fields are deferred.
- A failing `init` does not run the finalizer of the instance being built. Fields and aspects it had already built are complete values and are finalized as they are dropped.
- Cleanup after partial initialization or failure is part of the future error-handling design.

> **Review:** the last bullet calls cleanup after partial initialization "part of the future error-handling design". That design now exists; see "Fallible `init`" in [Errors.md](Errors.md).

# Construction and finalization

Part of the [Ez language specification](../Overview.md).

## Constructors and base initialization

### Shared Rules
- **Construction**: `Type(args)` obtains storage, runs the selected `init`, and returns the initialized instance. The internal initializer receives existing storage and does not return a value.
- **Base call**: Inside an initializer, `me.base(args)` selects an initializer overload on the immediate base. It initializes that base subobject of the same instance.
- **Delegating call**: Inside an initializer, `me(args)` selects another unnamed initializer of the same type and runs it on the same instance. An initializer cannot select itself. A `memory` type cannot delegate yet.
- **`base` is a protected name**: no member (field or function) can be named `base`. `me.base` is only valid as the call `me.base(args)` inside an `init`: it cannot be read, assigned, taken, freed, copied or re-aimed. A type without a written base type has no `me.base`, except a `memory` type (`me.base(size)`).
- **Required call**: A derived initializer must invoke exactly one base initializer per construction when the base exposes initializers. Compiler-managed headers without a source initializer require no explicit call.
- **Implementation status**: Inline and fixed-size heap constructors use a storage wrapper and an internal initializer with explicit base calls. Concrete `memory` constructors obtain storage at the `me.base(size)` call site. Owning fields of `me` are tracked through an `init`, including on its failure exits ([Errors.md](Errors.md)). Enforcing the required base call on every execution path is deferred.

### Inline Storage (`struct`, `piece`, `tuple`)
- **Construction**: The constructor wrapper creates an inline value, passes its address to the initializer, and returns the initialized value.
- **Base call**: Passes the address of the embedded base subobject. No heap allocation is involved.

### Fixed-Size Heap Storage (`object`, `entity`)
- **Construction**: The wrapper obtains storage for the concrete type, including freelist reuse or fresh allocation as applicable, then invokes the initializer. Entity registration belongs to the storage setup for the concrete instance.
- **Base call**: Passes the address of the embedded base subobject. It can occur anywhere in the initializer and does not allocate or register a second instance.

### Variable-Size Heap Storage (`memory`)
- **Construction**: The `Memory` base constructor allocates `sizeof(Memory) + size` bytes and initializes the header. The concrete constructor treats that allocation as storage for its own type and runs its initializer on it.
- **Base call**: Only `Memory` takes a required `size C.Size` parameter. Concrete constructors choose their own parameters and may compute the size in local variables before calling `me.base(size)`. The call evaluates its argument once and assigns the allocated storage to `me`. Accessing `me` before allocation, or omitting or repeating the call on an execution path, is currently unchecked and unsafe.

## Named initializers

- `init fromX(x Int) { ... }` declares a named initializer, called as `T.fromX(x)`. The same declaration can forward a call with `= T(x, 123)`.
- `init unit = T(1, 0)` declares a parameterless initializer accessed as `T.unit`. Each access constructs a value.
- An initializer alias can call another named initializer in the same type without qualification, as in `init unit = assume(1, 0)`.

## Finalizers

- Normal program termination finalizes live entities and owning globals in linked modules, including their owned fields. Shutdown invokes finalizers without reclaiming storage. Fatal termination can bypass finalization.

- A non-extern `object`, `memory`, `error`, `entity`, `aspect`, `piece`, or `tuple` can declare one `fini() { ... }` body. It receives `me` and takes no arguments or return value. Other value types (`enum`, `union`, `struct`, `trait`) never destruct and cannot declare one.
- Finalizers run during destruction, before owned fields are dropped, the entity is removed, or storage is recycled. The concrete destructor runs finalizers from the derived type to its bases. An owner's finalizer runs before those of its fields.
- When each kind is finalized:
	- `object`, `memory`: when the owner is destroyed. A deferred `free` runs the finalizers when the deferred destruction is processed.
	- `error`: when the error is destroyed, which is when the handler that caught it exits ([Errors.md](Errors.md)).
	- `entity`: when it is killed, just before its aspects are destroyed and its slot is removed. A deferred `free` runs the finalizer when the deferred destruction is processed.
	- `aspect`: along with its owning `entity`, after the entity's own finalizer and before the slot is removed.
	- `piece`: at the end of its lifetime. An owning field is always finalized with its enclosing owner. An owning local is finalized at scope exit, or when it is replaced by assignment, only if it holds a valid value.
	- `tuple`: at the scope exit of a valid owning `var` local, or on an explicit `free`. A tuple whose ownership was transferred (`take`, `in` argument, `out` return) is finalized by its final owner only.
- A field whose type is a generic parameter (`var me.item Item`) is dropped with its owner whenever the specialization stores an owning type there, exactly as a field declared with that type would be. It is not yet finalized at normal program termination when it is reached through an owning global.
- A local is valid once its construction has succeeded and until its ownership is taken. A local that is unset, or whose `init` failed, is not finalized.
- `piece` and `tuple` storage is inline and cannot wait on a lost list, so their finalizers run at the drop point even inside a `free { ... }` scope. Only their owned heap fields are deferred.
- A failing `init` does not run the finalizer of the instance being built. Fields and aspects it had already built are complete values and are finalized as they are dropped.
- Cleanup after a failed `init` is specified under "Fallible `init`" in [Errors.md](Errors.md).


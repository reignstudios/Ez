# Construction and finalization

Part of the [Ez language specification](../Overview.md).

## Constructors and base initialization

### Shared Rules
- **Construction**: `Type(args)` obtains storage, runs the selected `init`, and returns the initialized instance. The internal initializer receives existing storage and does not return a value.
- **Base call**: Inside an initializer, `me.base(args)` selects an initializer overload on the immediate base. It initializes that base subobject of the same instance.
- **Delegating call**: Inside an initializer, `me(args)` selects another unnamed initializer of the same type and runs it on the same instance. An initializer cannot select itself. A `memory` type cannot delegate yet.
- **`base` is a protected name**: no member (field or function) can be named `base`. `me.base` is only valid as the call `me.base(args)` inside an `init`: it cannot be read, assigned, taken, freed, copied or re-aimed. A type without a written base type has no `me.base`, except a `memory` type (`me.base(size)`).
- **Required call**: The base part is built exactly once per construction. See "Full setup" below for what that asks of an initializer. Compiler-managed headers without a source initializer require no call.
- **Implementation status**: Inline and fixed-size heap constructors use a storage wrapper and an internal initializer with explicit base calls. Concrete `memory` constructors obtain storage at the `me.base(size)` call site. Owning fields of `me` are tracked through an `init`, including on its failure exits ([Errors.md](Errors.md)).

### Inline Storage (`struct`, `piece`, `tuple`)
- **Construction**: The constructor wrapper creates an inline value, passes its address to the initializer, and returns the initialized value.
- **Base call**: Passes the address of the embedded base subobject. No heap allocation is involved.

### Fixed-Size Heap Storage (`object`, `entity`)
- **Construction**: The wrapper obtains storage for the concrete type, including freelist reuse or fresh allocation as applicable, then invokes the initializer. Entity registration belongs to the storage setup for the concrete instance.
- **Base call**: Passes the address of the embedded base subobject. It can occur anywhere in the initializer and does not allocate or register a second instance.

### Variable-Size Heap Storage (`memory`)
- **Construction**: The `MemoryBase` base constructor allocates `sizeof(MemoryBase) + size` bytes and initializes the header. The concrete constructor treats that allocation as storage for its own type and runs its initializer on it.
- **Base call**: Only `MemoryBase` takes a required `size C.Size` parameter. Concrete constructors choose their own parameters and may compute the size in local variables before calling `me.base(size)`. The call evaluates its argument once and assigns the allocated storage to `me`. Using `me` before the call, and omitting or repeating the call on a path, are compile errors ("Full setup").

## Full setup

Storage is not zeroed when an instance is constructed, and a reused slot still holds what the previous instance left. So every field is given a value by a real write, either by the `init` or by the compiler.

- **The rule**: At every exit of an `init` that is not a failure (the end of the body and every `return`), every field the type declares is set up, and the base part is built exactly once.
- **Per field**: At such an exit a field is assigned on every path that reaches it, on no path, or on some paths.
	- Every path: nothing is added.
	- No path: the field's default is written. A field whose type has no default is a compile error that asks for an assignment.
	- Some paths: a compile error. Assign the field on every path or on none.
- **Defaults**:

	| Type of the field | Default |
	|---|---|
	| A number | zero |
	| `Bool` | `false` |
	| An `enum` | its first value |
	| `T?`, `T!`, a raw pointer | `nil` |
	| Any other type | its `init()`: the unnamed initializer without parameters, written or compiler-written |

	- A type whose every `init` takes arguments has no default.
	- An `init()` that can fail is not a default: the field must be assigned, so that the failure is handled where it is visible.
	- A `ref` or `out` field has no default, unless its type is `T?` or `T!`.
	- An external (`@C`) type has a default only when an `init()` is written for it.
	- A flexible array is storage, not a value, and a field marked `@unset` is left as it is on purpose (padding in an external layout); both are exempt from the rule.
- **Assigned as a whole**: A field is assigned as a whole (`me.place = Place3D(x, y)`) before it is read, before one of its parts is assigned (`me.place.x = x`), and before it is passed to a function. Doing any of these first is a compile error, also when the field has a default: the default is written only where the `init` leaves the field alone. After the assignment the parts can be changed freely.
- **Order**: Defaults written at one point are written in declaration order, after the base part.
- **Compiler-written `init()`**: A `struct`, `piece`, `object`, `entity` or `aspect` that declares no `init` gets `init() { }`, so every field takes its default. A type that declares any `init`, named ones included, gets none. An `init` in an `impl` of the type's own module counts as declared; an `@autoInit` conversion another module adds does not. External types never get one. When a field has no default, the type has no `init()`: constructing it as `Type()`, or leaving a field of that type to its default, is a compile error that names the type and the field.
- **Base part**: An `init` that calls `me.base(args)` on no path has the base type's `init()` run for it. When the base type has no `init()`, that is a compile error asking for the call. A call on some paths only, or twice on one path, is a compile error. A field the base type declares belongs to the base part: reading or assigning it builds the base part first, so `me.base(args)` comes before any use of an inherited field.
- **`memory`**: `me.base(size)` runs exactly once on every path, before any use of `me`.
- **Delegating call**: `me(args)` runs an `init` that sets up every field and the base part. It comes first: no field is assigned and no base call runs before it, and it runs at most once on a path. A later assignment to a field replaces the value and drops the old one.
- **Using `me` as a whole**: Calling a function on `me`, passing `me`, or storing it needs a complete instance. The defaults still pending are written before the statement that holds the use, and from there every field is set up. A field without a default that is not assigned by then is a compile error, as is a field assigned on some paths only. When the use sits inside a branch or a loop, the defaults of the fields that statement does not assign are written before the whole statement.
- **Failure**: A default written before a later `fail` counts as assigned, so the failure exit cleans it up ([Errors.md](Errors.md)).
- **Generic fields**: A field whose type is a generic parameter takes the default of the type each specialization binds it to. A specialization that binds it to a type without a default, in a type whose `init` leaves the field to its default, is a compile error that names both.
- **Exempt**: A `union` (its fields share storage), and a named initializer that forwards (`init unit = T(1, 0)`), which builds through another initializer.
- **No matching `init`**: `Type(args)` with arguments no `init` of the type takes is a compile error that lists the constructors the type has.
- **`all` loops**: An entity is in its storage while its `init` runs, so an `all` loop in that `init` can reach it. A loop that can (its entity parameter is the type or a base of it, or the type holds every aspect the loop asks for) is a use of `me` as a whole: the pending defaults are written before the loop. A loop inside a function the `init` calls is not covered yet, and sees whatever the `init` has set up so far.

## Named initializers

- `init fromX(x Int) { ... }` declares a named initializer, called as `T.fromX(x)`. The same declaration can forward a call with `= T(x, 123)`.
- `init unit = T(1, 0)` declares a parameterless initializer accessed as `T.unit`. Each access constructs a value. A function is called on it as on any value: in `T.unit.scaled(2)` the argument is `scaled`'s.
- An initializer alias can call another named initializer in the same type without qualification, as in `init unit = assume(1, 0)`.

## Finalizers

- Normal program termination finalizes live entities and owning globals in linked modules, including their owned fields. Shutdown invokes finalizers without reclaiming storage. Fatal termination can bypass finalization.

- A non-extern `object`, `memory`, `error`, `entity`, `aspect`, `piece`, or `tuple` can declare one `fini() { ... }` body. It receives `me` and takes no arguments or return value. Other value types (`enum`, `union`, `struct`, `trait`) never destruct and cannot declare one.
- Finalizers run during destruction, before owned fields are dropped, the entity is removed, or storage is recycled. The concrete destructor runs finalizers from the derived type to its bases. An owner's finalizer runs before those of its fields.
- **The order of fields**: after the finalizers, the owning fields of the type are dropped from the last declared to the first, as locals are at the end of a scope, and then those of its base in the same way, up to the first base. So a field may hold what was made from a field declared before it, or from a field of a base ([`@needs`](#needs-a-value-made-from-another)).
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

## Order at program end

When a program ends normally, the entities that are alive and the owning variables of its modules are finalized. The order is fixed:

- **Live entities first**, those of every module, before any variable.
- **Then the variables, in rounds.** A variable whose type needs another ([`@needs`](#needs-a-value-made-from-another)) is finalized before every variable of that type, in whichever modules the two are.
	- The round of a variable is that of its type. A type that needs nothing has round 0. A type that needs others has one more than the highest of them: with a buffer that needs a device, and a device that needs an instance, the three have rounds 2, 1 and 0.
	- The highest round goes first, and round 0 last. A program without `@needs` has one round.
- **In a round**, and among the entities, the order is by module and then by declaration:
	- **Between modules:** a module is finalized before the modules it uses. A module uses another when it names a type, a function or a variable of it. So the program's own module goes first, and a library last, after everything that may hold what it made.
		- Where two modules use each other, directly or through others, this rule does not order them: they keep the order of the build. A module made from a generic module and the module that gave it its types are such a pair.
		- "Module" here is a module made from a file. A module written inside it (`module Name { }`) goes with its file.
	- **In one module:** its variables from the last declared to the first, as locals are at the end of a scope. A variable of a type (`var count Int` in a type) is a variable of the type's module.
- **A `fini` reaches only what is still there.** A variable that needs the type of the value being finalized is already gone, and so is every entity.

## `@needs`: a value made from another

`@needs(Type)` on a type says that a value of it is made from a `Type` it does not own, and must be destroyed before it. A GPU buffer and the device it was made on are the usual case: the buffer keeps a raw pointer to the device, and releases itself there.

```ez
object Device { ... }
object Buffer @needs(Device) { ... }        # Keeps a raw pointer to its device.
object Mesh { var me.vertices Buffer }      # Needs `Device` too: it holds a `Buffer`.

var mesh Mesh                               # Finalized before `device`, wherever each is declared.
var device Device
```

- **Written on** an `object`, `memory`, `piece`, `tuple`, `struct`, `error` or `entity`, after its name. The type named is another type that has fields, written plainly. A type may have several.
- **A type that holds one needs the same.** A type needs `Type` when it is marked, when its base does, or when an owning field of it does, through any number of fields and type arguments (`List<Buffer>`). A `ref`, a weak reference and a raw pointer own nothing, so they add no need.
	- **Met inside the type.** The need of a field is met, and the type does not have it, when the type holds the `Type` itself where it is destroyed later: in an owning field declared before that field, or in a field of a base ([Finalizers](#finalizers), the order of fields). An optional field (`Type?`) does not count, since it may be `nil`.

		```ez
		object App { var me.device Device  var me.mesh Mesh }       # Needs nothing: the mesh goes first.
		```
- **What it does: it orders the end of the program.** A variable of a module, or of a type, is finalized before every such variable of a type it needs, and so is an entity that is alive ([Order at program end](#order-at-program-end)). The two may be in any modules and declared in any order, so a library may keep what it made from a value that the program holds, and the other way round.
- **The order of two variables is never an error.** Two types that need each other are not ordered by it.
- **Not ordered:** a local, a field and an argument, which end before what they were made from in ordinary code. Two cases the order cannot mend are errors:
	- **Fields in the wrong order.** A type has a field that needs `Type`, and holds the `Type` where it is destroyed first: in a field declared after that field, or in a field of its own while the field that needs it is one of its base. The error is at the type, on the field that holds the `Type`, and says which to declare first. "Holds" is through any number of owning fields, bases and type arguments, and an optional field counts.

		```ez
		object App { var me.mesh Mesh  var me.device Device }       # Error: declare `device` before `mesh`.
		```
	- **Nothing to be made from.** A variable of a module, or of a type, needs `Type`, is finalized at the end of the program, and no other such variable of the program holds a `Type`. What it was made from was then a local or an entity, which ends before any variable does. The error is at the variable. It is found for a program, not for a library on its own.
- **Not known:** which `Type` a value was made from when a program has two. The value goes before both.
- Nothing is done while the program runs. At its end the same finalizers run, in this order.

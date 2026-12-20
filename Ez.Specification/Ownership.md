# Ownership operations

Part of the [Ez language specification](../SPEC.md).

The bindings these operations act on are defined in [Bindings.md](Bindings.md). The runtime behind `free { ... }` is defined in [Memory.md](Memory.md).

## `copy`, `take` and `free`

- **`copy <target>`**:
	- Produces a fresh owned instance (for `object` and `tuple`) that **must** be bound to an owning target (`var`, `out`, `in` parameter, or `out` return).
	- Binding `copy` to a `ref` borrow is a compile-time error (for `entity`, which is ECS-owned, `copy` returns an ECS-managed `ref`).
	- **Deep-copy types**: `object`, `entity`, `tuple`
		- Recursively deep-copies owned `object` fields (preserving `nil` on optional `?` fields).
		- Shallow-copying value fields, weak (`!`) bindings, and raw (`*`) pointers.
	- **Shallow-copy types**: `enum`, `union`, `struct`, `trait`

- **`take <target>`**:
	- Transfers ownership out of `<target>` into another binding, call, or return.
	- A direct `out` local or `in` parameter can transfer ownership implicitly into an owning local or owning return. The source cannot be read after the transfer unless reassigned. All paths must still satisfy the existing ownership rules at scope exit.
	- An `in` argument can implicitly take an `out` local, an `in` parameter, or an optional owning field eligible for `take`. Assigning into an owning binding can also implicitly take an eligible field; assigning into an owning field can take a direct `out` local or `in` parameter. Field transfers clear the source just as explicit `take` does.
	- An owning local declaration or owning return can also implicitly take an eligible field.
	- Valid on `out` locals, `in` parameters, and optional (`?`) owning member fields (`var me.field T?`, or `out me.field T?` in a tuple).
	- Invalidates `in`/`out` locals at compile time with zero runtime overhead, and nulls out (`nil`) optional member fields at runtime.

- **`free <target>`**:
	- Explicitly runs the destructor and releases heap memory.
	- On stack bindings, valid only on `out` locals or `in` parameters (for `object`/`tuple` types), **or** any `entity` reference.
	- Tuple destruction releases owned `var` fields. Owning tuple locals and `in` parameters must have their `out` fields taken, freed, or proven nil before scope cleanup or before the tuple is taken or freed. A `var` tuple is destroyed automatically at scope exit.

## `free { ... }` scopes

- **`free { ... }`**:
	- Defines a scope where embedded `free <target>` calls will be deferred to the end of its scope.
	- **NOTE**: Heap types have two global "freelist" roots each: `lost`, `dead`
	- **NOTE**: Heap types have a header with **Next Pointer** (`next`) and **Generation ID** (`genID`).
	- When an object is "lost" (by 'drop' or explicit `free` call) it is placed on either the `lost`-list (when inside a 'free-scope') or `dead`-list (when outside).
	- At free-scope end `lost`-list is destructed (Generation IDs incremented) then appended to `dead`-list (available for reuse on next allocation).

> **Review:** this block predates the "Heap management" text now in [Memory.md](Memory.md) and disagrees with it. It says embedded `free <target>` calls are deferred, while Memory.md defers every drop of a heap type. It says each heap type has `lost` and `dead` roots and a `genID`, while `memory` has neither a `_dead` list nor a `genID`. It says the lost list is appended to the dead list at scope end, while Memory.md destroys each instance through `_kill`. Memory.md looks like the current design.

### Borrows inside a free scope

- A borrow taken inside a free scope cannot outlive it, since the scope may destroy its target when it drains. Inside a `free { ... }`:
	- A `ref` local of a heap type, or a `tuple` local with a non-weak `ref` field, can only be assigned if it is declared inside that scope.
	- A `ref` tuple field can only be assigned through a `var` local declared inside that scope.
	- `return` and `yield` cannot produce a borrowed result (a `ref` return, an unmarked return of a pass-by-reference type, or a tuple carrying a `ref` field). Move the statement after the scope.
	- Weak (`!`) references, raw pointers, and `nil` are exempt.

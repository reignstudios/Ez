# Heap management and allocation

Part of the [Ez language specification](../Overview.md).

This file covers the runtime side of `object`, `entity` and `memory`: instance headers, deferred destruction, and where storage comes from. The source-level operations are in [Ownership.md](Ownership.md).

## Heap roots and headers

- Native heap types have a `_lost` root. Objects and entities also have a `_dead` root:
	- `_lost`: The head of the single list of instances awaiting destruction. Each instance remains alive until the scope it was lost in exits.
	- `_dead`: Destroyed instances available for allocation reuse.
- Heap instances have a standard-library header as their inheritance root: `ObjectBase`, `EntityBase`, `MemoryBase`, or `ErrorBase` for an `error`. The header types are rarely written. The names `Object` and `Entity` are traits that mean any object and any entity ([Types.md](Types.md), "`trait`"). Native heap types without an explicit base inherit the corresponding header implicitly.
	- `next`: A **Next Pointer** ("freelist") to the next `lost` or `dead` item.
	- `genID` (`ObjectBase` and `EntityBase` only): A pointer-sized unsigned **Generation ID** (`UIntPtr`) used for weak (`!`) binding validity checks. A weak reference stores the target pointer and a snapshot of this generation. `x != nil` checks that the pointer is non-null and the generation still matches; `x == nil` is true for either a null or a stale weak reference.
	- `index` (`EntityBase` only): The `UInt32` index in the concrete entity type's backing storage.

## Drop points and `free { ... }` scopes

The source-level definition is in [Ownership.md](Ownership.md): a lost instance stays alive until the innermost active `free { ... }` scope drains. This section specifies the mechanism.

- Drop points call the compiler-generated `_free`. If the runtime's free depth (`Ez__free_depth`, the number of active `free { ... }` scopes) is nonzero, `_free` pushes the instance onto its type's lost list; otherwise it calls `_kill` directly.
- `free { ... }` defers destruction until that scope exits. Every free scope drains, at any nesting level, so a `free { ... }` inside a loop body bounds how much dead memory accumulates.
	- The runtime keeps a chain of registrations, innermost first. Each records a type, the type's `_lost` head when it registered (its marker), and the type's previous registered depth. Entries are pooled and reused.
	- On entry, the scope saves the chain head in one local and increments the free depth. The cost does not depend on how many types the scope can drop.
	- Each type has a `_lost_depth`: the free depth of the scope it is registered with, or zero. When `_free` defers and `_lost_depth` differs from the free depth, the type first registers with the innermost scope. This happens once per type per scope.
	- On every exit (fall-through, `return`, `break`, `fail`, `fault`), local cleanup runs first. The scope then walks the chain back to its saved head. For each registration it pops and destroys instances until `_lost` is back at the marker, restores the type's previous `_lost_depth`, and returns the entry to the pool; everything below the marker belongs to enclosing scopes. Anything a destructor drops while draining is deferred and destroyed by the same exit. Finally it decrements the free depth.
	- No static analysis is involved: any heap type dropped while a scope is active is drained by the innermost scope, including drops reached through generics or external callbacks.

See [Ownership.md](Ownership.md) for the borrow rules that apply inside a free scope.

## Destruction and reuse

- `_kill` releases owned members. For objects and entities it then increments `genID` and links the instance into the dead list. The generation change lets weak (`!`) bindings detect destruction.
- `memory` instances follow object ownership and use the same lost-list mechanism. They allocate with the flexible allocator and release their storage through it when destroyed (`allocFlex` and `freeFlex`, see "Allocators"). Their header contains only `next`, and they cannot be weakly referenced.

- Heap allocation takes an instance from the type's dead list when available, preserving its generation. When the list is empty, allocation takes fresh storage from the fixed allocator (the bump allocator `EzFixedAlloc` by default, `malloc` with `-allocC`; see "Allocators") and initializes `genID` to zero. Reused entities keep their existing backing-storage index.

## Allocators

- Fresh `object` and `entity` instances use the page-backed bump allocator by default (`-allocEz`). `-allocC` uses `malloc` and provides its alignment guarantee. Both modes reuse instances from their type's freelist before allocating fresh storage. Generated C supplies the size and alignment of the concrete heap layout.
- The bump allocator maps fixed 64 KiB regions. It terminates the process if a request cannot fit in one region, including the region header and worst-case alignment padding, or if the alignment is zero or not a power of two.
- In a program with threads each thread has its own pages and its own freelists ([Threads.md](Threads.md), "State for each thread").
- Allocator entry points live in `Ez.RAM`. Flexible allocations use `allocFlex`, `reallocFlex`, and `freeFlex`; `callocFlex` and `callocFixed` allocate zero-filled storage. The flexible allocator is C's `malloc`, `calloc`, `realloc` and `free` today, in both allocator modes.
- `RAM.allocFixed(T)`, `RAM.callocFixed(T)`, `RAM.allocFlex(T)`, and `RAM.callocFlex(T)` allocate storage for one concrete `T` and return `C.Void*`. The fixed forms pass both `T.memSize` and `T.memAlignment` to the fixed allocator. For pointer-sized storage, pass an explicit pointer type or `Pointer`.

## Regions (set aside)

Regions are not on the agenda (2026-12-26): the core stays small until more is built with it. `region` stays a reserved word, and what follows is the idea as it stood.

- A `region` declaration will define a named memory arena with its own fixed and flexible allocators. Regions can nest, and a type can declare its region with `in RegionName`.
- Raw pointers may refer within the same region or outward to an enclosing region. The compiler will reject inward references so an enclosing region cannot retain a raw pointer into a child arena that may be released first. Weak references within a region will still support freelist recycling.

## Future plans: destructor dispatch

`piece` and `tuple` locals use `_free`, which runs `fini` and calls `_free` on owned fields, so each heap field defers while a free scope is active. A destructor running `_kill` calls `_kill` directly on owned heap and piece fields. Future semantic analysis can select `_kill` for local cleanup when it proves the drop cannot occur inside an active `free` scope.

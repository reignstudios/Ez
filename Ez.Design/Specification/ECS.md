# Entity component system

Part of the [Ez language specification](../Overview.md).

The `entity` and `aspect` type categories are defined in [Types.md](Types.md). Their construction and finalization order is in [Construction.md](Construction.md).

## ECS iteration

Each concrete entity type has separate backing arrays for its aspect fields, including fields inherited from base entity types.

An `all` loop takes one of two forms. Each pass binds its variables by `ref`.

- **One entity type**: `all ship Ship { ... }` visits every `Ship`. The entity parameter is the only parameter.
- **Aspects**: `all place Place, motion Motion { ... }` visits every entity whose type has all the aspects named, of any entity type.
	- **The owner**: one parameter may have the type `Entity`, or a trait of `Entity` (`trait Killable Entity`). It binds the entity that owns the aspects of the pass, as a binding of that trait: `all owner Entity, life Life { ... }`. With a trait, only the entity types that implement it are visited, and the functions of the trait can be called. The body may `free` the owner. The owner may be the only parameter: `all thing Entity { ... }` visits every entity.
	- **Leaving out**: `!Life` leaves out the entity types that have the aspect `Life`, and binds nothing: `all place Place, !Life { ... }`. It is written with an aspect or owner parameter, and names an aspect the loop does not ask for.
- A loop cannot declare a type parameter, and its parameters are not `in`.

### What a loop sees while its body changes the storage

- **An entity created during the loop is not visited by it.** The loop runs to the number of entities each type had when it reached that type, or fewer.
	- Creating an entity can move the storage of its type's aspects. After a call that may create an entity of a type the loop may visit, an aspect variable of the loop is not used again on that path. The entity itself does not move: the variable of an entity loop, and the owner, stay usable.
- **`free` of the entity the loop binds** (`free ship`, `free owner`) is allowed anywhere, with or without a `free { }` scope. Removal moves the last entity of the type into the freed slot, and the loop visits that slot again, so every other entity is still visited once.
	- After it, no variable of the loop is used on that path: the entity is gone and its row may hold another one. Inside a nested loop the `free` is followed by `break`, since it would otherwise run again for the same entity.
- **Any other free of an entity the loop may visit** would move a row under the loop. That covers a `free` of another binding and a call that frees an entity, including through the `fini` of a freed entity. The loop must then run inside a `free { }` scope, which holds every free back until it ends.
	- The scope is around the loop in its function, or around a call on the way to it: a function with such a loop outside a scope must itself be called inside one. It is an error when the entry point or a `fini` reaches the loop with no scope on the way.
	- A `free { }` scope inside the loop's body does not serve: it ends, and removes its entities, while the loop is still running. The same holds for a called function that frees inside a scope of its own. Both are errors when the entity may be one the loop visits.
- A free of an entity whose type the loop cannot visit needs none of this.

Each entity type tracks the number of live slots separately from its backing array capacity. When an entity is killed, its aspect destructors run before its slot is removed. Removal moves the last live entity and its aspect values into the vacated slot, updates the moved entity's slot index and aspect pointers, and retains the allocated capacity for reuse. Iteration order can therefore change after a `free`.

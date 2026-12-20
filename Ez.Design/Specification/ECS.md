# Entity component system

Part of the [Ez language specification](../Overview.md).

The `entity` and `aspect` type categories are defined in [Types.md](Types.md). Their construction and finalization order is in [Construction.md](Construction.md).

## ECS iteration

Each concrete entity type has separate backing arrays for its aspect fields, including fields inherited from base entity types.

An `all` loop accepts either a single entity parameter (`all ship Ship { ... }`) or one or more aspect parameters. An entity parameter cannot be combined with any other parameter. Each iteration binds the entity or aspects by `ref`.

Each entity type tracks the number of live slots separately from its backing array capacity. When an entity is killed, its aspect destructors run before its slot is removed. Removal moves the last live entity and its aspect values into the vacated slot, updates the moved entity's slot index and aspect pointers, and retains the allocated capacity for reuse. Iteration order can therefore change after a `free`.

# Entity component system

Part of the [Ez language specification](../Overview.md).

The `entity` and `aspect` type categories are defined in [Types.md](Types.md). Their construction and finalization order is in [Construction.md](Construction.md).

## Hosts and nodes

- **A host** is a type whose instances have rows of aspects: every `entity`, and an `object` or a named `piece` that declares an aspect field, in its root or in one of its nodes. An `object` or `piece` without aspects is not a host and pays nothing.
	- Each concrete host type has its own backing arrays, one for each aspect field, including fields inherited from base types. Each instance has one index into them, and holds a pointer to each of its aspects.
	- An entity and an object host differ in ownership only. An entity lives until it is freed. An object host has one owner, and its rows are removed when it is dropped.
	- A host type cannot be generic.
- **A node** is one place in the static structure of a host that holds fields and aspects: the root of the host, or a node declared inside it (`var me.body { ... }`, see "Nodes" in [Types.md](Types.md)). A node declared inside a host shares the host's rows and index; it has no storage of its own.
	- A node holds at most one aspect of each type. A second one is an error: an `all` loop finds one per node, so it is given a node of its own.
- **A named `piece` that declares an aspect** is a host by itself: its type has one storage for all its instances, whichever type they are a field of, and each instance has its own index. It is not a node of the type that holds it.
	- Its storage must be able to find each instance again, so an instance never moves. It is built where it stays, as `me.field = Limb(args)` inside the `init` of the type or node that holds it, or by its default there. It cannot be a local, a global, an `in` or `out` parameter, a type argument (`List<Limb>`), copied, or assigned from another one. It can be borrowed (`ref limb = player.arm`, a plain parameter).
	- Its `init` cannot fail yet.
- An aspect is built as `me.field = Aspect(args)` inside the `init` of the host or node that holds it, or by its default ([Types.md](Types.md), "`aspect`").

## ECS iteration

An `all` loop takes one of two forms. Each pass binds its variables by `ref`.

- **One entity type**: `all ship Ship { ... }` visits every `Ship`. The entity parameter is the only parameter.
- **Aspects**: `all place Place, motion Motion { ... }` visits every node that has all the aspects named, of any host type. The node is the unit: a host with three nodes that each have a `Place` and a `Motion` is visited three times, and the aspects of one pass always come from one node. Within one host type the nodes are visited in declaration order, the root first and each node before the nodes inside it.
	- **The owner**: one parameter may have the type `Entity`, or a trait of `Entity` (`trait Killable Entity`). It binds the entity that owns the aspects of the pass, as a binding of that trait: `all owner Entity, life Life { ... }`. With a trait, only the entity types that implement it are visited, and the functions of the trait can be called. The body may `free` the owner. The owner may be the only parameter: `all thing Entity { ... }` visits every entity once.
		- The same owner is bound once for each of its nodes that match.
		- A loop that binds an owner visits entities only. It skips the rows of an object host and of a `piece` with aspects, which have no entity to bind.
	- **Leaving out**: `!Life` leaves out the nodes that have the aspect `Life`, and binds nothing: `all place Place, !Life { ... }`. It is written with an aspect or owner parameter, and names an aspect the loop does not ask for. Another node of the same host that has no `Life` is still visited.
		- **`!up Place`** leaves out the nodes that have a node above with the aspect `Place`, and binds nothing: `all place Place, !up Place { ... }` visits the topmost nodes that have a `Place`. It is the other half of `up parent Place`: of the nodes that fit the rest of the loop, each is visited by exactly one of the two, and neither loop asks per node which it is. Both in one loop visit nothing, which is an error.
	- **From above**: `up` before a parameter binds an aspect of another node of the same host: the nearest node above the one the pass visits that has the aspect. `all place Place, up parent Place { place.world = parent.world + place.local }`. It is a direct reference with no check and no call, since the two nodes live and die together.
		- "Above" follows the declaration: a node is above the nodes declared inside it, and the root of the host is above them all. A node above that lacks the aspect is passed over, so `up` may reach further than one step.
		- A node with nothing above it that has the aspect is not visited by the loop. With `?` it is visited and the parameter is `nil` there: `up parent Place?`, checked with `if parent { ... }` before use.
		- A loop may have several `up` parameters. Each finds its own nearest node, so two of them may come from different nodes.
		- **A trait after `up`** binds the nearest node above whose type implements it, as a binding of that trait: `all place Place, up parent Jointed { reach += parent.reach() }`. A node implements a trait with `impl as Jointed { ... }` inside its braces ([Types.md](Types.md), "Nodes"), and the root of a host with `impl Rover as Jointed`. A node above that does not implement the trait is passed over. With `?` the binding is `nil` where no node above implements it. The trait is one a node can implement: not `Entity`, `Object` or a trait that names `Me`.
			- An aspect after `up` is a direct reference and is the form for data. A trait is for asking a node to do something: its function has the whole node and its host, and is called through the row's table.
		- **A trait without `up`** binds the node the pass visits itself, as a binding of that trait: `all fighter Fighter, craft Craft { craft.report() }`. The loop then visits only the nodes whose type implements the trait, next to having the aspects it names. It is written alone, without `?`, since the node is always there. A trait of `Entity` in this place is the owner, as before.
		- The trait of either form may be one declared inside a type, named by its path: `craft MotherShip.Craft`.
		- An aspect may be named by its path as well, as in `all slot Smalls.Slot`. This is how a loop names the aspect of one module made from a generic module ([Modules.md](Modules.md), "Generic modules").
		- The loop also names at least one aspect of the node it visits.
		- Nodes above are visited first (declaration order), so a value passed down a tree, such as a world position, is complete for the parent when its children read it.
		- `up` stays inside one host. It does not reach from a named `piece` with aspects into the type that holds it.
- **A loop that matches nothing is an error.** When no node of the program has all the aspects a loop names, with the nodes above that its `up` parameters ask for, the loop is refused where it is written: it is most often a wrong name. A module that offers loops for whatever a program declares, as a library does, allows it with `EmptyAll = Allow` in `[Ez]` of its configuration file ([Modules.md](Modules.md), "Configuration files"). Such a loop runs zero times.
- A loop cannot declare a type parameter, and its parameters are not `in`.

### What a loop sees while its body changes the storage

- **An entity created during the loop is not visited by it.** The loop runs to the number of entities each type had when it reached that type, or fewer, for every node of the type.
	- Creating an entity can move the storage of its type's aspects. After a call that may create an entity of a type the loop may visit, an aspect variable of the loop is not used again on that path. The entity itself does not move: the variable of an entity loop, and the owner, stay usable.
- **`free` of the entity the loop binds** (`free ship`, `free owner`) is allowed anywhere, with or without a `free { }` scope. Removal moves the last entity of the type into the freed slot, and the loop visits that slot again, so every other entity is still visited once.
	- After it, no variable of the loop is used on that path: the entity is gone and its row may hold another one. Inside a nested loop the `free` is followed by `break`, since it would otherwise run again for the same entity.
- **Any other free of an entity the loop may visit** would move a row under the loop. That covers a `free` of another binding and a call that frees an entity, including through the `fini` of a freed entity. The loop must then run inside a `free { }` scope, which holds every free back until it ends.
	- The scope is around the loop in its function, or around a call on the way to it: a function with such a loop outside a scope must itself be called inside one. It is an error when the entry point or a `fini` reaches the loop with no scope on the way.
	- A `free { }` scope inside the loop's body does not serve: it ends, and removes its entities, while the loop is still running. The same holds for a called function that frees inside a scope of its own. Both are errors when the entity may be one the loop visits.
- A free of an entity whose type the loop cannot visit needs none of this.
- **Dropping an `object` or a `piece` that holds aspects** removes its rows, so it counts as a free of it. A `free { }` scope holds a drop back like a `free`, and the same rules apply: a loop that may visit the rows runs inside a scope when its body may drop one, and a scope inside the body does not serve.
	- A value is dropped with what owns it. What may be dropped is decided by type, not by following each value: a local that owns one counts as dropped at the end of its block, an assignment to an owner (`shelf.crate = nil`) drops what it held, a `free` of an entity drops what the entity owns, and a function of a collection that destroys items (`list.clear()`, `list[0] = crate`) drops them. A call counts for what the called function may drop.
	- "Owns" follows the fields of a type and its type arguments, so a `List<Crate>` owns crates, and an object that holds a `piece` with aspects owns the rows of that piece.
	- A local that is moved away before its block ends still counts. The loop then needs a scope it would not strictly need.

### A reference to an aspect after its row may have moved

An aspect is stored in a row of its host type, and a row can move: removing a host moves the last row of its type into the gap, and creating a host can move every row of its type. A reference to an aspect would then refer to where the aspect was. The entity or object itself does not move, so a reference to it stays good.

- **What is checked**: a `ref` local that refers to an aspect or to a place inside one (`ref place = ship.place`, `ref position = ship.place.position`), and a parameter of an aspect type. The variables of an `all` loop have the rules above.
- **The rule**: after a statement that may move rows of a host type, such a reference to an aspect that the type holds is not used again on that path. A `ref` local is usable again once it is given a target (`place = ship.place`), which is read from where the aspect is now.
- **What may move rows of a type**:
	- Creating a host of the type, inside or outside a `free { }` scope.
	- A `free` of an entity of the type, and the drop of an `object` or `piece` with aspects of the type, with no `free { }` scope around it in the function. A function cannot know that it is called inside a scope, so it counts as removing at once, unless its module is always entered inside one ([Ownership.md](Ownership.md), "A module that is always inside a free scope").
	- The end of a `free { }` scope in which one may have been freed or dropped. Inside the scope nothing is removed, so the reference stays good until the scope ends.
	- A call of a function that may do any of these, itself or through what it calls.
- Which host types hold an aspect is decided by type, not by following the value: a reference to a `Place` counts for every host type with a `Place`.
- Not checked yet: `me` inside a function of an aspect, and a reference to an aspect kept in a `ref` field of a `tuple`.

Each entity type tracks the number of live slots separately from its backing array capacity. When a new entity does not fit, the capacity becomes twice the new count, and the entity array and every aspect array move together. When an entity is killed, its aspect destructors run before its slot is removed. Removal moves the last live entity and its aspect values into the vacated slot, updates the moved entity's slot index and aspect pointers, and retains the allocated capacity for reuse. Iteration order can therefore change after a `free`.

## Modes: `@mode`

An `enum` written with `@mode` sorts the rows of a host type. A field of it in the root of a host is the **mode** of the host, the rows of the host type are kept together by mode, and an `all` loop can ask for the hosts in a mode and run only those rows.

```ez
enum Stage @mode { running  loading  cached }

entity Ship
{
	var me.stage Stage
	var me.place Place
}

all place Place, Stage.running { }      # The places of the ships that are running.
ship.stage = Stage.cached               # Moves the rows of the ship to the cached ones.
```

### Declaring

- `@mode` is written on an `enum` of Ez with 2 to 64 values. It is not combined with `@flags`.
- The enum is an ordinary `enum` everywhere: as a local, a parameter, a field of a `struct`. It is a mode only as a field in the root of a host: an `entity`, or an `object` that holds aspects.
- A host has at most one mode field. A field of a `@mode` enum inside a node is an error, since every node of a host shares one row.
- A new host starts in the first value of the enum. An `init` may set another, and then sets it on every path, as for any field.
- Not built yet, and an error: two mode fields in one host, a mode field in a type that others derive from, and a mode field in a `piece`.

### Loops

- `Stage.running` as a parameter of an `all` loop binds nothing. It asks for the hosts in that mode, as an aspect parameter asks for the aspect.
- `|` joins values of one enum: `Stage.running|loading`. The enum is named once in a loop.
- `!Stage.cached` leaves the hosts in that mode out. `!Stage.cached|loading` leaves out both.
- A host type with no field of the enum is in none of its values: a loop that asks for a value does not visit it, and a loop that leaves values out does.
- A loop that names no mode visits every row, as it does without `@mode`.
- A mode alone binds nothing: the loop also names an aspect, the entity or an owner (`all ship Ship, Stage.running`).
- The mode of the host a loop visits is read through the entity or the owner (`ship.stage`).
- Not built yet: a mode in a loop with `by`.

### Changing the mode

- `ship.stage = value` is allowed anywhere, and `ship.stage` reads the new value at once.
- **Outside a `free { }` scope** the rows of the host move at the assignment.
- **Inside a `free { }` scope** the rows move when the outermost scope ends. Until then loops still find the host in its old mode, while `ship.stage` already reads the new one. This is the one place where the two disagree.
	- A host whose mode is changed several times moves once, to the last value.
	- A host that is freed while it waits is freed and not moved.
- **Inside an `all` loop that may visit the host**, the loop runs inside a `free { }` scope, as for a `free` of an entity other than the one the loop binds (see [What a loop sees while its body changes the storage](#what-a-loop-sees-while-its-body-changes-the-storage)). The rows then move after the loop.
	- The scope is around the loop in its function, or around a call on the way to it.
	- A scope inside the body serves when another one is around the loop, since the rows wait for the outermost.
- A change of mode moves rows, so it counts for [a reference to an aspect](#a-reference-to-an-aspect-after-its-row-may-have-moved): at the assignment outside a scope, and at the end of the scope inside one.
- Code on another thread does not change a mode, as it does not create or free an entity.

### Storage and cost

- The rows of a host type stay in the arrays the type has without a mode. They are kept in one range per value, the first value last:

	```
	[ cached ... | loading ... | running ... ]
	```

- A host type with no mode field costs nothing, in memory or in time.
- A host type with one has one integer per value (where its range starts), and two bytes in each instance.
- Creating a host appends a row, as without a mode. The arrays keep one row spare, where a row waits while it changes range.
- A loop that names no mode runs one range per host type, as without a mode. A loop that names values runs one range for each run of values that are written side by side in the enum.
- A change of mode moves one row for each value it passes on the way, and the row itself out to the spare row and back: from `running` to `cached` above, two rows and the row itself. Moving a row copies each aspect of the host once.
- Freeing a host moves one row for each range after its own, where it moved one row before. Freeing a host in the first value costs what it did.
- So the value most hosts are created in and freed from is written first, and values a host moves between often are written side by side.
- A program with a mode checks for held moves when its outermost `free { }` ends. A program with none does not.

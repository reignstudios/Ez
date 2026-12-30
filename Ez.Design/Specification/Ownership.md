# Ownership operations

Part of the [Ez language specification](../Overview.md).

The bindings these operations act on are defined in [Bindings.md](Bindings.md). The runtime behind `free { ... }` is defined in [Memory.md](Memory.md).

## `copy`, `take` and `free`

- **`copy <target>`**:
	- Produces a fresh owned instance (for `object`, `piece` and `tuple`) that **must** be bound to an owning target (`var`, `out`, `in` parameter, or `out` return).
	- Binding `copy` to a `ref` borrow is a compile-time error (for `entity`, which is ECS-owned, `copy` returns an ECS-managed `ref`).
	- **Deep-copy types**: `object`, `entity`, `piece`, `tuple`
		- Recursively deep-copies owned `object` and `piece` fields (preserving `nil` on optional `?` fields).
		- Shallow-copying value fields, weak (`!`) bindings, and raw (`*`) pointers.
	- **Raw owners**: a type that declares a `fini` next to a raw pointer field owns what the pointer refers to, and a shallow copy of the pointer would release it twice. `copy` of such a type, or of a type that owns one in a field, is a compile-time error. The library collections are raw owners. A `piece` or `tuple` that declares its own `copy` (below) is exempt, and so is every type that owns one.
	- **A user-written `copy`**: a `piece` or `tuple` may declare one `copy() { ... }` member beside `init` and `fini`. It takes no parameters and returns nothing.
		- It runs on the **new** record, as `me`, after every field has been copied from the source by the rules above. A raw pointer field therefore still holds the source's pointer when it starts, and the body decides what the copy owns: duplicate the memory and assign the field, or count a shared block.
		- It runs for `copy value`, and inside the generated copy of any type that owns the piece or tuple in a field. A base type's `copy` runs before a derived one.
		- It accepts attributes, such as `@unsafe`. Other type categories cannot declare one.
	- **Shallow-copy types**: `enum`, `union`, `struct`
	- **Not copyable**: `memory`, `error` and a binding of `trait` type. `copy` of one is a compile-time error.
	- **Automatic copies (`@autoCopy`)**: a `piece` or `tuple` that declares `copy` may be marked `@autoCopy`. A value of such a type that keeps its owner is then copied, as if `copy` were written, where another owner takes it.
		- The places: the value of a `var`, `out` or global declaration; the right side of `=` when the left is an owner (a `var`, `out` or `in` binding, a field, or `r[]`); an argument to an `in` parameter; and the value of a `return` from a function with an `out` result.
		- The values that keep their owner: a `var` local, a global, a borrowed parameter, a `ref`, a loop variable, a field, an item reached through an index operator that returns a borrow, `r[]`, and a literal given to an `in` parameter.
		- Nothing changes for a value that hands its owner over: a new value (a constructor or `out` result), an explicit `copy` or `take`, and an `out` local or `in` parameter, which still move. Binding or re-aiming a `ref` copies nothing.
		- It is meant for a type whose `copy` is constant-time. `Text` is marked: its copy is one increment, and a copy of a literal does nothing.
		- A module can refuse these copies, so that each is written: see [Strict rules](#strict-rules-strict-and-relax).
		- Every other owning type (`object`, `memory`, `error`, and a `piece` or `tuple` that is not marked) keeps the explicit rule. In the same places, any value that keeps its owner (`var b = a`, `var c = thing.field`, `var e = list[0]`, `x = someRef`) is an error that asks for `copy`, or for a `ref` to borrow it. Without the error there would be two owners of one value, and it, or what it owns, would be dropped twice. The exceptions are the fields that the implied `take` moves out: an optional owning field (`var me.field T?`) and an optional `out` field of a tuple, which read `nil` afterwards.

- **`take <target>`**:
	- Transfers ownership out of `<target>` into another binding, call, or return.
	- A direct `out` local or `in` parameter can transfer ownership implicitly into an owning local or owning return. The source cannot be read after the transfer unless reassigned. All paths must still satisfy the existing ownership rules at scope exit.
	- An `in` argument can implicitly take an `out` local, an `in` parameter, or an optional owning field eligible for `take`. Assigning into an owning binding can also implicitly take an eligible field; assigning into an owning field can take a direct `out` local or `in` parameter. Field transfers clear the source just as explicit `take` does.
	- An owning local declaration or owning return can also implicitly take an eligible field.
	- A module can refuse the implicit transfers, so that each is written with `take`: see [Strict rules](#strict-rules-strict-and-relax).
	- Valid on `out` locals, `in` parameters, and optional (`?`) owning member fields (`var me.field T?`, or `out me.field T?` in a tuple).
	- Invalidates `in`/`out` locals at compile time with zero runtime overhead, and nulls out (`nil`) optional member fields at runtime.
	- **Consuming take**: `take local.field` on a non-optional owning field (or a field whose type is a generic parameter) moves the field out and destroys the rest of the instance: its other owning fields are dropped and its storage returns to the type's pool.
		- `local` must be a `var` local of an `object` type, and the type and its bases must not declare a `fini`. The local is finished by the `take` and cannot be used afterwards; on a path that does not take, it is cleaned up as usual.
		- The instance is destroyed at the `take`, also inside a `free { ... }` scope: it is not kept until the scope drains. A weak reference to it reads `nil` from then on. A `ref` borrow of it taken earlier in that scope no longer refers to the instance it borrowed (its storage stays valid, pooled memory), so the free-scope guarantee does not cover a consumed instance. Restricting the form to hidden types or to locals marked as temporary is planned.
	- Also valid on an element of a raw array (`take items[i]`). The value moves out and the slot keeps its old bits; nothing tracks the slot, so the code that owns the array must treat it as empty. Like all raw array access this is unchecked.

- **`free <target>`**:
	- Explicitly runs the destructor and releases heap memory.
	- On stack bindings, valid only on `out` locals or `in` parameters (for the owning types `object`, `memory`, `error`, `piece` and `tuple`), **or** any `entity` reference.
	- A freed `out` local or `in` parameter cannot be read again until it is assigned.
	- **Not valid on a parameter that borrows** an `object` (one that is not `in`): the caller's owner destroys the instance. An `entity` has no owner, so a borrowed one can be freed.
	- Also valid on an optional (`?`) owning field (`free holder.item`): the owner is destroyed and the field reads `nil` afterwards. Freeing a field that is already `nil` does nothing.
	- Also valid on an element of a raw array (`free items[i]`): it destroys the owner stored in that slot, unchecked.
	- When the type of the target is a generic parameter, each specialization decides what `free` does: it destroys an owning type argument and does nothing for any other (a value type, a weak reference, a raw pointer). An optional heap item is tested against `nil` first, and so is any heap item in a raw array slot, so zeroed slots are safe to `free`.
	- Tuple destruction releases owned `var` fields. Owning tuple locals and `in` parameters must have their `out` fields taken, freed, or proven nil before scope cleanup or before the tuple is taken or freed. A `var` tuple is destroyed automatically at scope exit.

## Strict rules: `Strict` and `Relax`

A module can be held to writing out what the compiler otherwise does for it. There are three rules, and each is on or off for a module:

| Rule | Refuses |
|---|---|
| `Text` | The automatic copy of a `Text` |
| `Copy` | The automatic copy of a value of any `@autoCopy` type. It is the rule for every such type but `Text`, and setting it sets `Text` as well. |
| `Move` | The implied `take` |

- **`Text` and `Copy`**: each place where a value that keeps its owner would be copied for another owner ("Automatic copies" above) is an error in a module where the rule for its type is on. The error asks for `copy`, or for an owner to be handed over so that no copy is made (an `in` parameter, an `out` local).
	- A text literal given to an `in` parameter is exempt: its copy does nothing.
	- Nothing else changes. A new value, an explicit `copy` or `take`, and an `out` local or `in` parameter are given to an owner as before.
- **`Move`**: each place where an owner would be handed over by its name alone (the implied transfers listed under `take` above: an `out` local, an `in` parameter, or a field eligible for `take`, given to an owning local, an owning field, an `in` parameter or an owning return) is an error that asks for `take`.
	- The `return` of a direct `out` local or `in` parameter is exempt: the binding ends there, so nothing can read it afterwards. A field in a `return` is not exempt, since the transfer clears it.
- **Setting a rule for a module**: `Strict` and `Relax` in `[Ez]` of its configuration file ([Modules.md](Modules.md), "Configuration files") each take a list of rules. `Strict` turns them on and `Relax` turns them off.
	- The names are `Text`, `Copy`, `Move` and `All`, which is all three.
	- A rule set for a module holds for the modules in it. A module in it may set the rule again, and the nearest module that sets a rule decides it. Each rule is decided on its own: a module that sets `Move` leaves `Text` to the modules it is in.
	- It does not reach the modules that use this one. What a library holds itself to is not asked of a program.
	- In the files of one module, a rule named by itself comes before the same rule set through `Copy` or `All`: `Strict = All` with `Relax = Text` is every rule but `Text`, and `Strict = Text` with `Relax = Copy` refuses the copy of a `Text` only.
	- A rule named the same way by both keys, and a name that is not a rule, are errors when the file is read.
- **The driver's arguments**: `-strictText`, `-strictCopy` and `-strictMove` turn a rule on, `-strict` all three, and `-relaxText`, `-relaxCopy`, `-relaxMove` and `-relax` turn them off ([CInterop.md](CInterop.md), "Driver commands").
	- They decide a rule for the modules of the program that no configuration file decides it for, neither their own nor that of a module they are in. A rule that a configuration file sets is not changed by an argument.
	- They are read in their order, and a later one decides over an earlier one: `-strict -relaxText` is `Copy` and `Move` for every type but `Text`.
	- They do not reach a package. The library, and every other package, has the rules its own configuration files set.
- **A rule is asked for where the statement is written.** The code of a generic type or function is held to the rules of the module that declares it, whatever module names it with arguments. The body of an iterator is held to the rules of its own module, also where it runs inside a loop of another.
- The rules cost nothing at run time and change no program that passes them: the copy or move that is written is the one the compiler would have made.

## `free { ... }` scopes

`free { ... }` is the central memory-management feature of Ez. It defines a scope that keeps every heap instance lost inside it alive until the scope drains.

- **What it covers.** Every instance managed by Ez's own heap machinery: `object`, `entity` and `memory` instances, together with the `aspect` values of a lost entity. It does not cover storage obtained through explicit C calls such as `malloc` and `free`.
- **What "lost" means.** An instance is lost when it reaches a drop point: its owning binding leaves scope, its owner is reassigned or destroyed, or an explicit `free <target>` names it. It makes no difference whether the drop is written inside the `free { ... }` block or happens in a function called from it, including through generics or callbacks.
- **What the scope does.** A lost instance is not destroyed at its drop point. It stays alive, with its finalizer not yet run, until the scope it was lost in exits. On exit the scope *drains*: it destroys everything lost inside it, then execution continues after the block. Weak references to those instances become invalid at the drain, not at the drop.
- **Nearest scope wins.** Scopes nest, and an instance always belongs to the **innermost** `free { ... }` scope active at the moment it is lost. It is destroyed when that innermost scope drains, not when an outer one does. Each scope drains only what was lost inside it; anything lost earlier in an enclosing scope waits for that enclosing scope.
- **Every exit drains.** Fall-through, `return`, `break`, `fail` and `fault` all drain the scope, after local cleanup has run. Anything a finalizer loses during the drain is destroyed by the same exit.
- **Outside any scope.** With no `free { ... }` active, a lost instance is destroyed immediately at its drop point.
- **Inline storage is not deferred.** A `piece` or `tuple` cannot wait on a list, so its finalizer runs at the drop point even inside a scope. Only the heap instances it owns are deferred.

```Ez
free {
	var a = Item()
	free {
		var b = Item()
	}   # b is destroyed here, when the inner scope drains
	work(a)
}   # a is destroyed here
```

Because each scope releases its own instances, `free { ... }` is a tool for bounding memory spikes in a sub-section of the call graph. A scope inside a loop body drains on every iteration, so destroyed instances are recycled by the next pass instead of accumulating. Within a scope, a borrow of a lost instance stays safe from use-after-free until the drain.

The runtime mechanism (lost lists, registrations and drain order) is specified in [Memory.md](Memory.md).

### A module that is always inside a free scope

`free { ... }` is written at the top of a program, around the work of a frame or a request, by those who know why it is there. The code below it should not have to write one again to be safe. `Free = true` in `[Ez]` of a module's configuration file says that the module is always entered with a scope open:

```ini
; Kit.ini
[Ez]
Free = true
```

```ez
func Kit.retire(first Ship, second Ship)
{
	ref place = second.place
	free first                      # Held by the scope of the caller: no row moves here.
	place.x = 5                     # So `place` is still where it was.
}

init main() { free { Kit.retire(a, b) } }       # Without the `free { }`, an error at the call.
```

- **Reach.** The key holds for the module and the modules in it. A module in it that sets `Free = false` is checked as any module. It does not reach the modules that use this one. The value is `true` or `false`.
- **Inside such a module** a function is checked as if a `free { }` of its caller were open around its whole body: a `free`, the drop of an `object` or `piece` with aspects, and a change of mode move no row there, so a reference to an aspect stays good after one ([ECS.md](ECS.md), "A reference to an aspect after its row may have moved"). Creating a host still moves rows, and a `free { }` written in the function still drains at its own end.
- **Entering it.** A function of the module *counts on the scope* when it frees an entity, drops a host of rows or changes a mode outside a `free { }` of its own, itself or through what it calls. A call of such a function from a module without the key must be inside a `free { }`. A call with none open hands the need to the function that makes it, and so on up through the callers, as a loop that needs a scope does ([ECS.md](ECS.md), "ECS iteration"). A need that reaches the entry point or a `fini` is an error at the call that entered the module. A call through a trait counts for every function that implements it.
- **A function that does not count on the scope** is called anywhere: a constructor, a function that only reads. So what a program sets up before its first scope needs none.
- **Not covered:** a `fini` and the entry point, also in such a module. Nothing calls them, so they are checked as in any module.
- Nothing is written for it and nothing is done at run time. Only what the compiler accepts and refuses changes.

### Borrows inside a free scope

- A borrow taken inside a free scope cannot outlive it, since the scope may destroy its target when it drains. Inside a `free { ... }`:
	- A `ref` local of a heap type, or a `tuple` local with a non-weak `ref` field, can only be assigned if it is declared inside that scope.
	- A `ref` tuple field can only be assigned through a `var` local declared inside that scope.
	- A call counts as such an assignment when the function may assign a non-weak `ref` field of what a parameter, or `me`, refers to, itself or through the functions it passes that parameter to. The argument given there must be a `var` local declared inside that scope. The error names the calls that lead to the assignment. A constructor only sets up its own new value, so it is not such a function.
	- `return` and `yield` cannot produce a borrowed result (a `ref` return, an unmarked return of a pass-by-reference type, or a tuple carrying a `ref` field). Move the statement after the scope.
	- Weak (`!`) references, raw pointers, and `nil` are exempt.

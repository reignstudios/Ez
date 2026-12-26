# PLAN_PREFAB (work in progress)

A response to `PLAN_PREFAB_DRAFT.md`: what I think holds, what I think is a roadblock, and ideas to argue over. Step 4 of `PLAN_ALL.md`. Paragraphs marked **Decided** were settled with Philip on 2026-12-24; the rest is open.

Rain's current code is not a source of truth for this design. Its `Node3D` family is an experiment with entity inheritance, which in prefab terms is prefab inheritance (a variant of a prefab). `Camera3D` in particular should become an `aspect`, separate from `ViewPort` (which maps a buffer region for a camera), with something like a `CameraRig3D` base entity that uses it.

Words used below:

- **Host**: a heap instance that owns aspects (an `entity` today; an `object` too after this step). It has the one `index`.
- **Node** (the agreed term): one place in a host's static structure that holds fields and aspects: the host's root, or a sub-structure field at some path (`me.body.chest.rightArm`).
- **Column**: the storage of one aspect field of one node, for all instances of one host type.

## Verdict

The core idea holds, and I think it is a good one. A prefab whose shape is known at compile time can be one host with one index, with every aspect of every node reached by arithmetic on that index, and with nothing stored per aspect field. The answers "yes" to the three questions in the draft stand, with one condition each (below).

Where I disagree is about what gives the benefit. The offset table is the smallest part. Most of the gain comes from the flattening itself:

| Source | What it saves | Size of the effect |
|---|---|---|
| One host per prefab | One allocation, one header and one `genID` for a prefab of 20 nodes, where a scene tree has 20 heap nodes | Large |
| Static paths | `me.body.chest.rightArm.place` is a constant offset, with no child lookup and no dispatch | Large |
| No stored aspect pointers | 8 bytes per aspect field per instance, and no pointer patching on swap-remove or growth | Medium (nine aspect fields in the draft's `Player`: 72 bytes) |
| The offset or stride layout | Locality of one prefab's aspects, and runtime-indexed arrays of nodes | Small to medium; decides how hierarchies iterate |

Of the three roadblocks I raised, two are now set aside by decision: aspect storage stays as pointers in the host for now (section 3), and aspect-holding sub-structure is anonymous only (section 4). The third stays: the edit loop of an editor that changes compiled types (section 8).

## 0. The direction (Philip, 2026-12-25)

**The fully static form is the focus.** Deeply nested nodes written out are not a pain point in practice, because the Rain editor generates them: it shows the nodes visually, stores its own metadata, and writes the structure into a `-gen.z` file with `impl`, with `def me.thing = ...` aliases so that hand-written code uses `me.thing` directly. That is what makes the prefab design work, and why the editor matters to it. A reusable node shape (a `piece` that `up` can pass through) may be discussed, but is not needed everywhere and the limited node form can stay for a while.

To keep in view: generation removes repeated data, not repeated behaviour, so behaviour belongs in `all` loops over aspects and node functions are for the few places that need the host; a count decided at run time is separate entities with weak references; code written without the editor (tests, small examples) feels the repetition, which is accepted.

**Built 2026-12-26: a trait is the reusable node shape.** A trait may declare fields and default function bodies, and a node declared `var me.wing as Carrier { }` gets them as its own, at no run-time cost; `up` passes through such a node like any other, since it is an ordinary node (`Types.md`, "`trait`"; `Fleet.z`). The note that led to it: **Repeated behaviour is the open part, and a reusable node shape is one candidate, not ruled out.** Another, as a hypothetical from Philip and not a request: give a trait function a default body and let a node take a trait as a kind of type class, `var me.foo as Timed { ... }`, so that each such node gets the default functions with no run-time cost. (Default trait bodies are an error today by decision; this would be the reason to revisit that.)

## 1. What the compiler did before step 4

**Built since (2026-12-25):** nodes, `it`, rows per node, objects and named pieces as hosts, path names and `impl me.node`. `PLAN_ALL.md`, "Step 4", lists what was built and what is left. The three points below describe the compiler before that, and are fixed.

**Checked** with probe programs on 2026-12-24.

- **An aspect field inside a `piece` inside an entity crashes at run time** (access violation), with or without an `all` loop over it. `Types.md` allows it; the path does not work. So nothing of the nested form exists yet.
- **A second field of the same aspect type is skipped silently.** An entity with `var me.place Place` and `var me.hand Place` is visited once per instance by `all p Place`, for `place` only. `hand` is never seen. Today's `all` table has one row per entity type, and a row has one column per parameter.
- An entity instance stores one pointer per aspect field, and swap-remove patches them. Each concrete entity type has its own arrays.

The second point is the heart of the design, so it comes first.

## 2. The unit of an `all` loop is the node

**Decided.** The node is what an `all` loop matches, not the host. In the draft's `Player`, four nodes have a `Place3D` (the root, `body`, `rightArm`, `gizmo`) and three of them also have a `Motion3D`. So `all p Place3D, m Motion3D` visits three pairs per player, each pair from one node, and skips `gizmo`. An entity or trait parameter (`all e Entity, p Place3D`) binds the host for every matching node, so the same `e` is seen several times for a prefab with several `Place3D` nodes. That is intended.

This fits today's machinery with little change: the generated table gets one row per (host type, node) that has every named aspect. A row already is "a count and a column per parameter". `Player` contributes three rows to that loop, all with the same count.

Consequences still to confirm:

- Two aspects of one type in one node (`place` and `hand` in the probe of section 1) are an error. Give the second its own node. Today the second is skipped silently.
- **Decided:** `!Life` excludes by node. A node that has the named aspects and no `Life` matches, with the same host reference, even when another node of that host has a `Life`. Only the node with the `Life` is left out.
- `free e` in such a loop (case 2 of step 3) ends that host for every node. With rows run node by node, the later node rows simply no longer contain it.

## 3. Aspect storage: pointers in the host for now

**Decided.** (Confirmed twice: keep the pointers, and do not box the design in, because the index schemes are to be benchmarked against them later. It is not certain that removing the pointers is faster.) An aspect field stays what it is today: a pointer in the host to its slot in the type's arrays. The single-index design is not where most of the gain is, so it is not worth solving its hard problem first. Other storage schemes come later, selected per type by an attribute or in a configuration file, and are compared on working code before one becomes the default.

For this to work, the schemes must be interchangeable from user code. They are, on one condition: **the language rules are written for the weakest scheme**, so no program can rely on what only one of them gives. Concretely:

- **Borrows.** `ref place = ship.place` is valid until something may create or destroy an instance of that host type outside a `free { }` scope. Where a rule like this turns out to be inconvenient, the answer is the usual one: the operation is banned outside a `free { }` and allowed inside, as for `all` loops. Arrays may move on growth (today's scheme) and rows may move on removal (all schemes). A scheme with stable addresses must not be allowed to make more programs legal.
- **Order.** Iteration order within a node's rows is unspecified in every scheme.
- **Layout.** Nothing in user code may see the index, a pointer value, or the size of a host that depends on the scheme. `memSize` of a host is the exception to write down.

**The schemes on the table**, for the later comparison:

1. **Pointers** (today, and the default for now). One pointer per aspect field per node in the host. Inheritance works with no extra rule, because a base function reads through the instance. Cost: 8 bytes per aspect field, and every pointer of a moved row is patched on swap-remove and on growth.
2. **One index and a storage pointer.** Nothing per aspect field. One word that points at the concrete type's storage record answers the inheritance problem below.
3. **Chunks with a common prefix.** Storage is fixed-capacity chunks per concrete type, with base columns laid out first, so a base column has the same offset in the chunks of every derived type. The host stores its chunk and slot. Addresses are stable, growth never copies, and a chunk is a natural unit for a worker in a parallel loop. Cost: two-level loops, a partly empty last chunk per type, and large chunks for types with large aspects.

**The problem schemes 2 and 3 exist to solve**, kept here so it is not rediscovered: with only an index stored, a base function cannot find the concrete type's column.

```ez
entity Node3D { var me.place Place3D  func me.moveBy(d Vec3D) { me.place.position += d } }
entity Camera3D Node3D { ... }

ref me.target Node3D!        # May hold a Camera3D.
me.target.moveBy(step)       # Which array? `Node3D`'s or `Camera3D`'s?
```

The index alone cannot answer, there is no type id in the header, and compiling `moveBy` once per derived type does not help a stored reference that does not know its concrete type.

**Gotcha of the pointer scheme with nodes.** A prefab with many nodes has many aspect pointers, and swap-remove patches all of them for the moved row. That is the cost the later schemes remove, and the first thing to measure.

## 4. Sub-structure: anonymous nodes, and named pieces with their own index

**Decided: two forms.**

1. **Anonymous sub-structure** (`var me.body { ... }`) is a node of its host. It shares the host's rows and has no storage of its own.
2. **A named `piece` with aspect fields** is shared sub-structure with its own storage: the piece type has its own arrays, and each instance has its own injected `index`. The index is injected only for a piece type that declares an aspect, so a plain piece pays nothing. This costs one index per instance and is accepted as the price of a light, reusable unit. No scheme to make it share the host's index is planned.

**Anonymous nodes are fully static:**

- A function declared in a node (`func it.grab()`) is compiled for that one host type and path. What is passed is the host, as the draft says: `it` is sugar and `me` is the argument. Such a function can therefore read the whole host (`me.name`), not only its node.
- A borrow of a node (`ref arm = me.rightArm`) can be the host pointer with a static "at this path" type. It costs nothing and cannot dangle in any new way.
- The parent of a node is known at compile time wherever a node is named, so host code reaches it by its path.

**Named pieces with aspects: what follows from "own index".**

```ez
piece Limb { var me.place Place3D  func me.wave() { me.place.position.y += 1 } }
entity Player { var me.leftArm Limb  var me.rightArm Limb }
entity Robot  { var me.arm Limb }
```

- `Limb` has one storage for all its instances, whichever host they sit in. `Limb.wave` needs nothing but its `Limb`, so there is no fat borrow and no per-site code.
- **A `Limb` must not move.** Its storage has to find the instance again to patch it when rows move (as `entities[]` does for entities), and a `piece` is inline: a local, a returned value or a collection item changes address. So a piece with aspects may only be a field of a heap host, directly or inside other sub-structure, and is only ever borrowed. **Decided:** a stack-bound one is a compile error, and the message explains why (its storage must be able to find it again). That is the rule `Types.md` already states ("tied to entity storage and may only be borrowed on the stack"); it now has its reason, and applies to object hosts too. Not a local, not `in` or `out`, not an item of a collection.
- **In `all` loops** a `Limb` is matched as its own rows, once per instance, in addition to the nodes of hosts.
- **Decided: loops with a host parameter skip piece rows for now.** `all e Entity, p Place3D` has no host to bind for a `Limb` row. If that proves confusing, a hidden `_host` field beside the index can record it later. Naming the injected field `_index` for pieces (hidden, like `_host`) keeps the design from being locked in.
- **The parent parameter** (section 5) does not reach from a `Limb` into its host, since they are different storages with different indexes. What a parent parameter holds, and what it may require of the ancestor (its own aspect or trait requirements), is to be defined with it.
- **Built.** Before step 4 this form crashed at run time (section 1).

A growable collection of aspect-holding pieces stays impossible by the "must not move" rule. The growable slot is a collection of hosts, the draft's "bucket node".

## 5. Hierarchies and order

Question 4.5 of `PLAN_ALL.md` asked what keeps parents before children when swap-remove reorders rows. With the node as the unit, most of the question goes away:

- Inside a prefab the tree is static. Rows are per node, so a loop that runs node rows in declaration order (root, then `body`, then `chest`, ...) does every parent before its children for all instances. Reversed, it does every child before its parent. No sorting and no per-instance order is needed, and swap-remove moves a whole instance at once.
- **The parent parameter** (agreed as the direction; syntax open). A loop may name, next to an aspect, the same aspect of the nearest ancestor node that has it:

	```ez
	all place Place3D, parent up Place3D      # `up`: syntax to be chosen.
	{
		place.world = parent.world * place.local
	}
	```

	The table row for a node then carries two columns of the same host: its own and its ancestor's. Root nodes have no ancestor and are matched by a second loop, or the parameter is optional.
- Between hosts (a sword object attached to a hand at run time) the link is dynamic by nature: a weak reference and an explicit step. That is the same line the draft draws between static structure and `List<Thing>` slots.

**Where a parent can be reached.** In host code and in a node's own functions, by its path (it is static). In a loop, through the parent parameter. Nowhere else: there is no run-time "parent of this node", because there is no run-time node. I do not think this is a critical limit. The code that wants a run-time parent in a scene tree is code that walks an unknown tree, and here the tree is known wherever a node can be named. What it does forbid is exactly the cross-references and pointer chasing a scene tree invites, so it works as a guard too.

**Dirty marking.** A scene tree recomputes only the transforms marked dirty, and that usually saves more than a fast full pass does. The two combine here: the dirty mark is a field of the aspect (or its own aspect), the loop tests it first, and a set mark on a parent is seen by its children in the same pass because parents run first. A dense pass that mostly skips is cheap, but it is not free for a large static scene. Two later options if it shows up in measurements: keep static props out of the moving types (a prop type whose transform is computed once), or a per-type "anything dirty" flag that skips a node's rows entirely. The honest position: the parent parameter is more valuable as a rule that keeps hierarchy code in one shape than as a speedup.

## 6. Layouts and the offset table (later)

Not needed with pointers in the host (section 3). Kept for the comparison:

- **A. One array per column.** `Player.body.place[]`, `Player.rightArm.place[]`, ... Every loop walks dense arrays with stride 1. This is what the pointer scheme uses.
- **B. One array per aspect type per host type, with a stride.** All four `Place3D` of a player sit together: `places[index * 4 + k]`, where `k` is the node's offset. This is my reading of "index offset/stride" in the draft. A player's transforms are adjacent, which suits the parent loop, and an array of nodes could be indexed by a run-time `k`. Loops walk with a stride.

**On the memory claim in the draft.** Agreed for the index schemes: per instance only the real value fields and one word remain, at the price of one more add per access outside a loop. Inside `all` loops there is no difference. The removal of pointer patching is a gain the draft does not mention.

## 7. `entity` and `object` with aspects

**Decided.** After this step the two differ in ownership only, and support nearly the same features otherwise:

- An `object` models "one owner, dies with its ownership chain".
- An `entity` models "no owner, exists until it is explicitly freed".

Both have rows and both are visited by `all` loops.

- An `entity` always needs its index (its row is where it lives). An `object` gets one only when its chain declares an aspect.
- A trait parameter based on `Object` in an `all` loop cannot `free` (decided in step 3).
- **Decided: the `free { }` rule of step 3 covers both.** A loop body that can free an entity, or drop an object host, other than through its own loop parameter needs an enclosing `free { }` scope. One rule for both kinds is also easier to explain than an exception for one.

**What this is for.** An `entity` should be the convenient default for anything with its own lifetime, such as a `Laser`, without writing a pool by hand: the type's instances are pooled already, and a prefab is one block of mostly reused memory. A hand-written pool may still win in extreme cases (a bullet-hell game), and that is fine.

## 8. The edit loop

**Decided: the editor builds before Play.** The workflow:

1. The editor shows a GUI and stores what the user edits in its own data files (a Rain format, not an Ez configuration file).
2. It reads the user's modules through the compiler library, so what it shows is always what the compiler sees. It views user files in a structured way. It does not store data in them and does not edit them.
3. On Build or Play it uses the compiler library to write the adjacent generated files (`-gen.z` and `.ini`), then builds everything, those files included.

So a change in the editor is always a regeneration and a build. The design explores Ez as compiler and build tool in one, and expects gains from that link. `Ez.Projects/Rain/Examples/Shapes/App.z` with `App-gen.z` is the mock-up: a template file the user may edit, calling `setup_generated()`, `update_generated(deltaTime)` and so on, which the editor writes from how the project is configured.

**Decided: generated definitions are injected, never overridden.** A `def` written in user code is the single authority; nothing changes its value from outside, so a change in the code is always what runs. The editor adds *new* `def`s, and a name that collides with an existing one is the ordinary error. The `-gen.z` file may be all that is needed for this. Declaring `def`s in an `.ini` stays open as an option, for one reason: an `.ini` can be written without loading the compiler library.

**What this makes important.**

- **Build time is the edit time.** **Checked** on the ECS example: a first build takes 3.5 seconds (2.8 of them in the C compiler), a second build with nothing changed 0.26 seconds, and a build after touching the one source file 1.0 second. So the C side already skips what did not change: only changed generated sources are recompiled, and an unchanged program is not linked again. What still runs every time is the front end (parse, resolve and emission of every module the program reaches), about 0.2 seconds here and growing with the project. The item in `TODO.md` ("skip resolve and emission for unchanged modules") is therefore current but narrow. The larger risk for edit time is another item there: a generic specialization is emitted into the generic's module, so user code that adds one (`List<NewType>`) recompiles the library's C.
- **Tweaking while the game runs** (move something and see it at once) is not covered by build-before-Play. It can come later, as data the running game reloads; nothing here blocks it.
- **Many prefab types.** A project with hundreds of prefab types, many with one instance (level props), has hundreds of small storages and `all` tables with hundreds of rows. Each row costs a few instructions, so thousands of rows are still microseconds per system. The design is at its best with few types and many instances and is neutral otherwise. Per-instance variation ("this one orc has a hat") is a new type or a dynamic slot.

## 9. Syntax notes

- **Anonymous nodes** (`var me.body { ... }`) and **`it`**: good. `it` as "the innermost node, with `me` still the host" is clear and matches what is passed. `it` becomes a reserved word; it appears in today's `.z` sources only in comments and text.
- **`def me.leftArm = me.body.chest.leftArm`**: good, and cheap. It should work as an assignment target as well, and a name that collides with a field is an error.
- **`impl me.body.chest.rightArm { }`** inside `impl Player`: needed, since an anonymous node has no name to extend.
- **Fields added by the generated file.** Already legal: an `impl` in the type's own module may add instance fields. Step 1a's full-setup rule must then run across all `impl` blocks of a type, and its injected defaults are what make a generated field usable without touching the human-written `init`.
- **`init` in the generated file.** Remember the step 1a decision: a type with any written `init` gets no injected one, wherever it is written.
- **Aspect requirements, as compile-time guards.** Since the compiler sees every node, an aspect can state what must be with it: `aspect Motion3D` requires a `Place3D` in the same node; `aspect MeshInstance3D` requires a `Place3D` in the same node or an ancestor. A prefab that breaks a requirement fails to compile, with the node's path in the message. This is the kind of guard the draft asks for: a shape error at build time in place of a silent "nothing moves" at run time. Others of the same kind: an `all` loop that matches no node of any type; two aspects of one type in one node; a system's read and write sets for parallel loops.

## 10. `$ID`

**Changed 2026-12-26** (`PLAN_P.md`, section 4): the form is `$"ABC123"`, looked up in `[IDs]`, so that `$Name` can be a `[Defs]` value. Read `$ID"..."` below as `$"..."`.

**Decided: an ID is a stable name for a module or a declaration**, as proposed below.

**The need** (clarified): the editor moves and renames files freely. A resource is a pair of files, a `.z` and an `.ini` that holds its ID. Generated code must keep referring to it wherever it is moved. What the resource holds can be a text value, an object constructor, or anything else.

**The design.** In Ez a module *is* a file or folder, so moving a file renames the module, and that is the whole problem. An ID gives the module a name that does not move:

```ez
# Assets/Weapons/Sword.ini      [Ez] ID = "7f3a..."
# Assets/Weapons/Sword.z
def meshPath = "sword.mesh"
func make() out Item { ... }

# Game-Player-gen.z (generated)
var blade = $ID"7f3a...".make()         # Resolves to the module, wherever it is now.
var path  = $ID"7f3a...".meshPath
```

- `$ID"..."` stands where a name stands and is looked up in the ID table in place of scope lookup. After that it is an ordinary module or declaration, with ordinary members, types and errors.
- A "stored text value" is a `def` in the resource module; a "stored constructor" is an `init` or a function there. Nothing needs to be substituted as an expression, so there is no macro system and none of its questions (what type, what scope, parsed when).
- `@ID("...")` on a declaration gives the same stable name to a single type, function, field or node, for the cases where the unit is smaller than a file. IDs on fields and nodes are also what saving and loading need to survive a rename.
- **IDs belong in generated files.** Human-written code uses names; the editor's files use IDs. A rename or move in the project then breaks nothing the editor wrote.
- **Lookup needs an index.** A build loads modules by the words it reads. An ID is not a word, so the module cache must record which file declares which ID, and the `.ini` files must be read before resolve.
- **Duplicates** (a copied resource) are an error naming both files, and the editor's job to repair.

**Script files: a file as the body of a declaration** (Philip's pattern; agreed as a direction, to be designed at the Rain steps). The aim is a script that sits beside its assets, as a Godot script does, and can be moved with them:

```
SomeProject/
  App/                  core source, an ordinary module tree
  App.ini
  MyObjects/
    SomeThing/
      Thing.glb         model and textures
      Thing.ini         [Ez] ID = "ABC123", and Rain's details about the asset
      Thing.z           the script
```

```ez
# Thing.z: the members of a type, with `me` at the top level of the file.
var me.data Int
init(data Int) { me.data = data }
func me.example() { ... }

# Generated by Rain, somewhere in the App modules:
object Thing { $ID"ABC123" }      # Or `impl Thing { $ID"ABC123" }`. Spelling open (`$INC"..."`?).
```

This is the one case that "an ID names a declaration" does not cover, because the file has no declaration to name: the type's name, category and base are given where it is included. It still does not need expression injection. The suggested shape:

- **A body file is its own kind of source file**, and its `.ini` says so (for example `[Ez] Kind = Body`). It is parsed alone as a list of type members, so the parser, the error messages and a language server know what `me` means without finding the include first. Such a file is never a module, wherever it lies, so no folder-level "ignore the `.z` files here" setting is needed for it.
- **It is included only as the members of a type** (`object`, `entity`, `piece`, `impl` and so on), not at statement or expression level. That keeps it out of macro territory.
- **Names inside resolve in the module of the include site**, as if written there. The file moves freely; what it can see does not change.
- **One include per body file**, at first. A body included into two types would be a mix-in, which is a real feature with its own questions and is not planned here.
- Errors report the line in `Thing.z`. A category mismatch (the file uses an aspect field, the include site is a `struct`) is an ordinary error at the member.

**Options raised by Philip, to weigh at the Rain steps:**

- **A file extension in place of the `.ini` setting.** `.ez` could come back as the mark of a body file: the compiler never loads one as a module and treats it as the definition of something declared elsewhere.
- **Not only types.** The same inclusion should probably work for every category that has a body, `module MyThing { $ID"ABC123" }` included. The file is then "the body of a declaration", and what kind of body it is must be known somewhere.
- **If the configuration states the kind, it should state which kind** (`[Ez] Kind = module`, `Kind = object`, ...), not only "body". Stating it in the file's own configuration has the property that a body cannot be included twice; a pure inclusion could be, which may be a benefit in rare cases.

To settle then: extension or configuration, the spelling of the include, which categories, whether the configuration or the generated line names the kind and the base type, and how user code names the result (by the generated name, with the ID as the stable handle).

**Module inheritance, its purpose here.** For the calls alone (a module with `setup`, `cleanup`, `update`, and a generated main that calls them) the editor can check the convention through the compiler library, and a wrong signature is an ordinary compile error in the generated file. What module inheritance adds is shared, pre-defined *state*: a base module's globals and functions copied into each module that derives from it. It is a simple tool whose output is direct and low level, and it makes editing a module feel like editing a prefab, one level up. It stays deferred in `PLAN_ALL.md`, with this as its motivating use.

## 11. The compiler as a library for the editor

- **The editor should write only files it owns** (`-gen.z` and `.ini`). The Ez backend prints a tree, and a printed tree loses the comments and layout of a human-written file. Reading human files is fine. Rewriting them (a rename across the project) needs a parser that keeps comments and spacing, which is a different and larger tool.
- The compiler must be re-entrant and report errors as data, not by throwing (already noted for the language server in `PLAN_ALL.md`).
- **The Ez backend becomes a product feature,** as the draft says, so it needs its own tests: print, parse again, compare.
- **Serialization without reflection.** Since the editor generates code, it can write each prefab type's save and load functions as plain Ez in the generated file. The language then needs no run-time reflection and no compile-time loop over fields for this.

## 12. Skeletons

**Decided (direction): bones are kept apart from the prefab's nodes.** How bone data is stored is open, and depends on the best way to move it to the GPU; if animation ends up computed on the GPU, a CPU copy kept in step with it would be wasted work. So:

- A prefab's nodes are about two things: where a transform lives, and lifetime.
- Skeleton data is an opaque, modular aspect. Its data may live elsewhere entirely (off the CPU), and it mainly answers commands from the animation system.
- Where the prefab cares about a bone (a hand that holds a sword), the link is a node that follows one bone, in the manner of Godot's `BoneAttachment3D`: the skeleton reports that one transform back to the node.

## 13. What this needs from the other steps

- Step 1a: full setup across `impl` blocks, default constructors, `me.base`.
- Step A: the "may free" facts; they also cover dropping object hosts (section 7).
- Step 2: trait bindings. (The site record of section 4 would extend them, later.)
- Step 3: `all` tables per node, trait parameters, `!T`, the three free cases.
- Step 5: parallel loops are where a chunked scheme (section 3) would be compared.
- Fixed in step 4: an aspect field in a named `piece` crashed; it has its own storage and index now (section 4). A second aspect of one type in a node is reported (section 2).

## Questions

Settled: the node as the unit of an `all` loop, and exclusion by node; pointers in the host for now, with other schemes behind an attribute later; anonymous nodes, and named pieces with their own index that live only in heap hosts; `object` and `entity` differ in ownership only and share the `free { }` rule; the editor builds before Play and writes only its own files; `$ID` as a stable name; injected definitions, no overrides; bones apart from nodes.

Open, for the step's own plan:

1. ~~**The parent parameter**: its syntax, what it holds, and what it may require of the ancestor (section 5).~~ **Decided 2026-12-25:** `up parent Place3D` for data (built), a trait implemented by a node for communication (not built). See `PLAN_ALL.md`, "Step 4".
2. ~~**An edit-time goal** as a number (section 8).~~ **Decided 2026-12-25: no number.** Real-time editing is not a goal now. A short build on Play is accepted and can improve later; editor builds with extra diagnostics or dynamic exchange come as compile-time switches after "build to binary" is solid, once the pain points are known. The guiding rule is the compiler's own: a category states intent, intent sets guards that follow from what is fast, and as much as possible is caught at compile time. The high-level blocks should have a clear low-level form, so that people and agents are guided into the efficient shape.
3. ~~**Aspect requirements** as compile-time guards (section 9).~~ **Decided 2026-12-25: later.** Not needed now. When a Rain type needs it, the form is `aspect Motion3D @needs(Place3D)`, an error for a node that has the first without the second.
4. ~~**Definitions in an `.ini`** (section 8).~~ **Decided 2026-12-25: dropped.** It was an option to keep in mind, not a request. Not on any list.

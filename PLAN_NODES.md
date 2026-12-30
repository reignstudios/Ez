# Nodes: a static build and a build that can be edited

A place to theory-craft. Nothing here is decided or built unless a line says so. `PLAN_EDITOR.md` holds the history that led here (sections 6, 9, 13, 14 and 24 most of all).

## 1. The goal, in Philip's words (2026-12-29)

- What we have built so far is the **final product**: nodes as low-level as we can squeeze them. That stays the ground truth, and its limits set the rules.
- An editor is more and more a **debug tool of a running program**. A person asks an agent for a baseline, explores what it made, pauses with full control, tweaks single components, and the changes persist. What cannot be changed in place becomes an exact note for the agent.
- So the same program should build two ways: **static** (release) and **dynamic** (a person can change the order of nodes within the static bounds and tweak data, and that is written back to the `.ini` the nodes were made from). Git is the history and a commit is an undo point.
- **User code is a hard limit.** A node that user code declares is not moved or renamed, since that would mean writing the user's file. Generated files are written again.
- A list that changes at run time in a release build is **option B** of `PLAN_EDITOR.md` section 24: a fixed number of rows that show a moving part of the data.

Philip's theory to test: a `Node` in `Ez.Library` (a standard dynamic tree, maybe on a `Tree<Item>`), and a build switch that turns every `var me.foo { ... }` into an `Ez.Node<...>` and every `all` loop over them into a dynamic form.

## 2. What a node is today

```ez
entity Scene
{
	var me.ship as Model.Part               # A node: an anonymous type, stored inline in the host.
	{
		var it.left as Model.Part { }       # A node in a node.
	}
}
```

- Plain fields of a node are inside the host's instance. Aspects are in one array per node and aspect, per host type. Every node of one host shares the host's index.
- `up` is found when the program is compiled: the aspect of the node above is another array at the same index.
- An `all` loop walks a **table made at start**: one row per node that matches, with the pointers of the arrays it reads. The table is data. The loop body is compiled once per kind of row.
- User code reaches a node by its path (`me.ship.left.shown`), which compiles to a fixed place.

**Why `List<PieceWithAspects>` does not work** (the refresher asked for): an aspect row must find its host again, and the host must stay where it was built. A `piece` is stored inline, so an item of a `List` moves whenever the list grows or an item is removed. A piece with aspects is therefore only allowed as a field of a host. An `object` with aspects in a list does work, since the list holds a pointer, but each is a host of its own: it has its own index, so `up` cannot reach from it to the node that holds the list.

## 3. What "dynamic" has to do, taken apart

| Need | What it touches |
|---|---|
| 1. Tweak a value of a node and see it | Nothing in the machinery. It needs to **find** the field by name while the program runs. |
| 2. Write the value back to the `.ini` | Needs to know **which key of which section** gave the value. |
| 3. Reorder nodes (draw order, input order, order in a layout) | The order of rows in the loop tables, or an order value in an aspect. |
| 4. Move a node under another node of the same host | Which array an `up` reads. A pointer in a table row. |
| 5. Add or remove a node, or change the traits it takes | New arrays and new code. |
| 6. Rows that come and go at run time in a release build | Option B. Not an editing matter. |

The point of the table: **needs 1 to 4 do not need a different kind of node.** They need the compiler to keep what it already knows, and the loop tables to be changed while the program runs.

## 4. Three ways to build the dynamic version

### A. Philip's: a build switch swaps the machinery

`var me.foo { ... }` becomes `Ez.Node<...>`, loops become tree walks.

```ez
# What the switch would have to turn the scene above into, roughly:
entity Scene { var me.root Ez.Node }
# and `all place WorldPlace3D, local LocalPlace3D, up parent WorldPlace3D` into a walk that asks each node
# for its aspects by type, and its parent by pointer.
```

- For it: anything can be changed while running, also need 5. It is the model every engine editor has.
- Against it:
	- A node has no type name and each has its own fields, so `Ez.Node<...>` has nothing to put in the brackets. It ends as a node that holds aspects by type id: a second ECS, written in the library.
	- Every feature of loops gets a second code generator: `up`, `!up`, traits as parameters, `by`, modes, the free rules, the row-move check. The compiler is to be ported to Ez, so this is paid twice.
	- User code that says `me.ship.left.shown` must become a lookup too, or the two builds disagree about where a value is.
	- **The build a person debugs is not the build that ships.** Order of rows, what a `free` moves, what a mode costs: all differ. A bug found in one may not exist in the other.

### B. One machinery, and the compiler keeps what it knows

The storage and the loops stay as they are in both builds. The editing build adds **data**, not different code:

1. **A description of every node**, written by the compiler into the program: host type, path, the node above, traits, aspects with their arrays, fields with name, type and offset, and where each was declared (file and line, and whether that file is generated). This is `ez describe` (`PLAN_EDITOR.md` E2, `ez define` in `PLAN_ISP.md`) kept in the binary.
2. **Loop tables that may be changed**: reorder rows (need 3), and aim an `up` at the array of another node of the same host (need 4).

```ez
# Editing build only. Names are placeholders.
ref node = Ez.Nodes.find(scene, "ship/left")        # A temporary: host, and an entry of the description.
node.set("local.position", Vec3(-3.5, 0, 0))        # Need 1: writes the field through its offset.
Ez.Nodes.moveBefore("outline/rowLeftB", "outline/rowLeft") # Need 3: permutes rows of the tables.
Ez.Nodes.changes()                                   # Need 2: what was set, as (file, section, key, value).
```

- For it:
	- Release is untouched and pays nothing. The editing build runs the **same** loops over the same arrays, so what is debugged is what ships.
	- A change applies to the **type**, to every instance of `Scene` at once. That is what the `.ini` describes, so writing back is direct.
	- The hard limit falls out of the description: a node declared in a file that is not generated is marked fixed. Its values can still be tweaked live, and are reported as a note, not written.
	- `Ez.Nodes.find` gives the temporary reference to a node that section 15 of the editor plan kept asking for, in the one build that can afford a lookup by name.
- Against it:
	- Need 5 is a rebuild: the tool writes the `.ini`, generates, builds and starts the program again. A second or two today. State is lost unless the program saves and loads it.
	- Moving a node to **another host** is also a rebuild.
	- Changing tables under a running loop needs the care a `free` needs: only between frames, or at the end of a `free { }`.
	- A trait function called through `up` is a fixed call per kind of row (to verify), so need 4 is safe only between nodes that take the same traits.

### C. Both: B, plus dynamic children where a host opts in

B everywhere, and one library type for a part of a tree that really is made at run time in the editing build (a new node tried out before the rebuild makes it real). It would be a host of its own, with the limits of section 24 option A. To be looked at only if the rebuild of B hurts.

**Philip's answer (2026-12-29):** B is the place to start, and A stays open as a later step, perhaps beside B for good. Corrections to the list against A:

- A second set of ECS machinery is real work, but it is hidden from user code. Its cost today is keeping it in step while the first still changes, which is the reason to do it later.
- "The build a person debugs is not the build that ships" was wrong as an argument. The cycle is Editing (dynamic) → Debugging (static, with debug logging and code lines) → Testing (final builds) → Release, so the static build is tested for a long time before it ships.
- The pain of a rebuild is the reload and the return to where one was. A hot reload might hide it; Philip doubts it would work with the ECS arrays or be cleaner.

**My view:** B first. It gets needs 1 to 4, costs release nothing, keeps one compiler path, and its first step (the description) is wanted by the language server and by agents anyway. A is the fallback if the rebuild for need 5 proves too slow to live with, and by then the description from B is what A's tree would be built from.

## 5. The metadata as a language feature

Philip's point: where a value came from is "a Rain thing" today and should be more first-class. Options, from least to most:

1. **Nothing new in the language.** The tool keeps a map from node path to `.ini` section, as now. The compiler's description says "declared in `Yard-gen.z`, line 12", and the tool knows that file is its own.
2. **A generated file is something Ez knows.** A line at its top, or a key in the module's `.ini`, says what it was made from:

	```ini
	[Ez]
	Generated = Yard-gen.z from Yard.ini
	```

	The compiler then marks every node and every assignment of that file as "from a resource", refuses a hand edit that the next build would lose (a warning), and reports errors against the resource. Pain point 2 of the editor plan (an error that names `Scene_panel_start`) is solved here.
3. **A node's values are data, not statements.** Today a scene of 200 nodes is a 400-line `init` (pain point 3). The values could be written where the node is, as constants the compiler puts in a table:

	```ez
	var it.left as Model.Part { local.position = Vec3(-3.2, 0, 0)  scale.value = 0.5 }
	```

	Then "the value of a node" is a thing the language has: the description can give its default, the editing build can compare with it and write back only what changed, and the `init` shrinks. This is also the "value where a field is declared in an `impl`" of section 13.
4. **The resource is Ez.** No `.ini`: the generated file is the resource, in a subset the tool can read and write (nodes and constant values only). One format less, but the tool must then parse Ez, and the round trip of `ez write -Ez` is not there (`PLAN_EDITOR.md` section 8).

I would take 2 with the description, and treat 3 as the next language question, since it removes the largest piece of generated code.

## 6. Option B of the lists, in this picture

```ini
[Node fleet/ships]
As = GUI.List
Rows = 12                   ; The static bound.
```

- The tool writes twelve row nodes. Each frame row `i` shows item `i + scroll` of what the user gives; a row past the end is hidden.
- A resize that needs more rows waits for the mouse to be let go, as Philip says. In the static build "more rows" is a rebuild, so `Rows` is the bound and the window does not grow past it. In the editing build the same.
- Open: how the user gives the items. A function of the list node that the user writes (`func it.show(row Int, item Int)`) keeps it static and needs no reference to anything.

## 7. Decided on 2026-12-29

- **Start with B** (one machinery plus a description). A rebuild for a new node is accepted to start with; full tree editing stays open.
- **Scope of an edit.** A change of order or of the node above is a change of the prefab. A value changed on one instance is a **tweak**. A tweak can be **saved** (to the `.ini`). Later goal, not built first: **spread**, which applies a tweak to every other live instance.
- **A value that user code set** can be tweaked live and is handed over as a **note for the agent**, not written. Later: a text the person adds to the note ("place it about here, but align to ..."), and a recorded motion ("move like this and end up here").
- **Every host is described** in an editing build, user types too. Only what a generated file declares can be saved.
	- This is what the split of a module into files by `-` is for: a person claims a file, an agent another, the generated code its own. Rules like `Claims` and `-use` will later say which files are locked (no change by an agent, or no value saved).
	- Rule of thumb: a value that a human-written file gives is not touched by the editor or the agent. They change their own files, which may add to the same host (path names for the person, bodies for functions the person calls).
- **Returning after a rebuild** (saving tweaks, camera, selection before a restart) is a patch to hold in reserve. It is not a design goal. Experience decides whether rebuilds hurt.
- `Tree<Item>` in `Ez.Library` is wanted for its own sake and is not part of this plan.
- **The commands that look things up** (`ez guide`, `find`, `search`) may be changed, renamed or merged as the language server and Rain need. `search` stays in some form as a general tool.

## 8. Order of work

1. **`ez describe` for nodes**, as part of the language server work in `PLAN_ISP.md`, on the pass it shares with `ez find` and `ez search`. For a host: its nodes with path, node above, traits, aspects, fields, and the file and line of each, so that "generated or not" follows from the file name.
	- Owned by the thread of `PLAN_ISP.md`, not built in the editor's thread. What the editor needs from it, one record per line:
		- **A host**: category (`entity`, `object`, `piece`), name, module, base, file and line.
		- **A node**: its path from the host (`ship/left`), the path of the node above (empty under the host), the traits it takes, whether a trait gave it (and which), file and line of its declaration.
		- **A field of a host or node**: name, type, whether it is an aspect, whether a trait gave it, file and line. For an aspect or a `struct`, its own fields the same way, so that `local.position` can be offered and typed.
		- **A value the `init` of the host assigns to a node's field as a constant** (`me.ship.left.scale.value = 0.5`): path, field, the text of the value, file and line. This is what tells a saved value from one that user code set. It goes away when a node's values are data (step 3).
		- **A trait**: its fields, nodes and functions, and which functions have a default body, so that the tool can offer traits for a node and say what the user still has to write.
		- **A path name** (`def me.teal = me.colors.cool.teal`): name, target path, file and line.
	- **Built by the ISP thread (2026-12-29)**: `ez describe <path>..`, eleven fields a line (`ez guide describe -text`). Tried on the Model scene: hosts, nodes with the path above and their traits, fields with type and `aspect`, path names, file and line are all there. A field a trait gave carries the file of the trait, which tells it from one the taker wrote. Not there, as expected: the values an `init` assigns, which wait for section 10.
	- Asked for by module (`ez describe Yard`), for the program as the driver loads it, without building C. The same records are later written into an editing build as a table (step 4), so their fields should not depend on being text.
2. **Text in Rain**: a bitmap font in a texture, then `Label`. No install is needed for that. A real font needs SDL3_ttf, which Philip installs when asked; the same for audio.
3. **A node's values as data** (section 5, level 3), since it decides what a save writes.
4. **The editing build**: the description as a table in the program under a build switch, `Ez.Nodes.find` and `set`, a probe in the Model example (pause, change `ship/left`, see it, print the change as an `.ini` line, let the tool apply it), then reordering rows of the tables.
5. Lists by option B (section 6), any time after text.

## 9. Known state of memory safety (2026-12-29)

No open memory bug is known to me in what nodes use. Closed this week: a `ref` to an aspect after its row may have moved (`ez guide rowMove`), and a loop that missed an `object` host of a later module. Open and not memory: a module that uses a type of another module only through inference writes C that does not compile (`TODO.md`).

## 10. A node's values as data, a draft for review (2026-12-29, not built)

Today the values of a scene are statements in one generated `init`, far from the nodes they belong to:

```ez
var me.ship as Model.Part
{
	var it.left as Model.Part { }
}

init()
{
	me.ship.left.local.position = Vec3(-3.2, 0, 0)     # 7 parts: 24 such lines. 200 nodes: about 400.
	me.ship.left.scale.value = 0.5
}
```

The draft: a node says its own values.

```ez
var me.ship as Model.Part
{
	var it.left as Model.Part
	{
		it.local.position = Vec3(-3.2, 0, 0)
		it.scale.value = 0.5
	}
}

impl me.halt { it.speed = 2.5 }             # The same line in an `impl` of a node, also from the user's file.
```

Rules, as I would write them:

1. **Where**: in the braces of a node, and of an `impl me.path { }`. Not in the body of a type itself for now (that is a default for a field of any type, a wider question).
2. **Left side**: a path of fields from the node, written with `it`. It ends at a field that can be assigned.
3. **Right side**: a value known when the program is compiled: a literal, a `def`, a value of an `enum`, a text without parts that run, and a `struct` built from such values (`Vec3(-3.2, 0, 0)`). Not a call that runs, and nothing of `me` or `it`.
4. **When**: after the defaults of the node are set and before the first statement of the host's `init`. So an `init` reads the value and may change it, and a human-written `init` wins over a generated value without a rule of its own.
5. **Twice**: the same field given a value in two places of one host is an error that names both. (Later the claim of a file may decide instead.)
6. **A field without a default** (a mesh) that gets a value this way counts as assigned. A mesh is not a constant today (`MeshInstance3D(Model.cube)` reads a global), so it stays in the `init` until a mesh can be named as data.
7. **Cost**: none new. The compiler writes the same assignments at the start of the `init` that the tool writes today. A table of values is possible later and changes nothing in the rules.

What it gives:

- The generated `init` goes away for values. A change of one value changes one line next to its node, which reads well in a diff, and Git is the history.
- **A value is a thing the language has**: `ez describe` gives it with its file and line, so "saved value or set by user code" is known without reading an `init` (section 8, step 1).
- The user's own fields in an `impl` get a start value (the open point of `PLAN_EDITOR.md` section 13), so `ready()` is needed less.
- The editing build can compare a field with its value line and write back only what changed.

Open:

- Is `it.field = value` in a declaration body acceptable to read? The alternative is a keyword (`set it.scale.value = 0.5`) or values on the line of the node (`var it.left as Model.Part { } = ...`), which I find worse.
- Should rule 3 allow a call of a function that is marked as running at compile time, when there is such a thing?
- Should the host's root take such lines too (`me.clicks = 0` in the type body)? That is the field default the language refuses today.

### Philip's answers (2026-12-29)

- `it.field = value` reads well, better than a keyword.
- A call of a function that runs at compile time is allowed on the right side once there is such a thing. Not now. His idea for later, after the port to Ez: build such functions into a dynamic library that the compiler loads and calls, which also caches them.
- The root of a host takes such lines too, for consistency. Where the field is declared in the same place, the value is written on the declaration (`var me.field Type = value`). The bare line (`me.field = value`) is for a field declared elsewhere (a trait, another file), and says so by its form.
- A reservation: defaults are only a partial answer. They can hide a write that is then overwritten, and above all they cannot hold a value worked out while the program runs. So setup must not lean on them alone. See section 11.

## 11. `step`: a named part of a function that another file writes (theory, 2026-12-29)

Philip's sketch:

```ez
# Generated:
object Thing
{
	init()
	{
		step setup @required
		...
		step setupLate @optional
	}
}

# The user's file:
impl Thing
{
	init.setup { ... }              # Cannot be called from anywhere.
}
```

What it is next to what exists:

| | A function the `init` calls (`Ready = ready`, today) | A trait function | `step` |
|---|---|---|---|
| Can be called from elsewhere | Yes | Yes | No |
| Required or optional, checked | No (a missing one is "no such function") | Yes (a default body makes it optional) | Yes |
| May assign a field that has no default, and counts as assigned | No: the check of an `init` does not look into a call | No | **Yes**, since the body is part of the `init` |
| May `fail` the `init` | No | No | Yes |
| An empty one costs | A call | A call | Nothing |

So it is not "a trait with another name". The third and fourth rows are what neither a function nor a trait can give, and they are the open problems of the editor plan: the user's fields have no `init` (section 8, point 5), a mesh has no default (section 14, point 6), and a value that needs logic at run time has no place in a generated `init`.

It has a known relative: partial methods of C#, made for exactly this split between generated and hand-written code. Declared in one part, written in another, private, and a call to one that nobody wrote is removed.

Rules I would start from:

1. `step name` is written in the body of an `init` or a function of a type, at the top level of the body (not in a branch or a loop, at first).
2. The body is written once, in the type's module, in the type or an `impl` of it: `init.setup { }`, and `update.before { }` for a step of `func me.update()`. Written twice is an error that names both. A step of a node's function is written in `impl me.path { }`.
3. The body is compiled as if it stood where the `step` is. It sees `me` and the parameters of the function, and **not** its locals, so the two files do not depend on each other's names. It may assign fields, `fail` where the function may, and `return` is an error in it.
4. `@required`: no body is an error at the `step`. `@optional`: no body is nothing.
5. No cost at run time: the body is placed inline, or is a static function called once.

With section 10 this gives each side its tool: **value lines are data the editor owns** (it can read them, change them and write them back), and **steps are code the person or the agent owns**. A scene then reads:

```ez
# Yard-gen.z
entity Scene
{
	var me.ship as Model.Part { it.local.position = Vec3(3, 0, 0) }

	init()
	{
		step meshes @required       # The user builds what has no default.
		step ready @optional
	}
}

# Yard.z
impl Scene
{
	var me.speed Num
	init.meshes { me.ship.mesh = MeshInstance3D(Model.cube) }
	init.ready { me.speed = 0.4 }   # A field of the user with a start value worked out here.
}
```

Open:

- Is `init.setup { }` the form, or `step init.setup { }` so that a search for `step` finds both ends?
- A step with parameters of its own (`step place(index)`), so that the function hands over a local on purpose.
- Steps in a branch or a loop.
- Whether the claim of a file (`Claims`) should say who may write a step.

## 12. Decided and built: `step`, and no value lines (2026-12-29)

Philip's answers to sections 10 and 11:

- **Value lines are dropped for now.** `it.field = value` in a definition body is not built. A step of the `init` covers the case (it can assign a field that has no default, with a value worked out at run time), and one path is better than two. Section 10 stays as a record of the idea.
- **The body is written `step init.setup { ... }`**, with the keyword in front, so a search for `step` finds both ends.

Built as section 11 says, with these details (rules in `Specification/Functions.md`, "Steps"; page `Types/Steps.md`; term `step`):

```ez
entity Scene                            # Yard-gen.z, written by the tool
{
	init()
	{
		me.ship.spin.speed = 0.4
		step ready @optional            # The tool always writes it. It costs nothing when not used.
	}
}

impl Scene                              # Yard.z, the person's half
{
	var me.speed Num
	step init.ready { me.speed = me.ship.spin.speed }
}
```

- A step is at the top of the body of an `init` or member function (also of a node's function). Not in a branch or a loop.
- The body sees `me`, the type's members and the function's parameters. A local of the function is an error, and so is `return`.
- `@required` is the default. A required step without a body is an error that says what to write.
- The body is read as statements of the function, so there is no call, and "assigned on every path" sees its assignments.
- `step` is a keyword only before a name on the same line. `var step = 3` still works (Astroids uses that name).

**How it is done, and what is weak in it.** A function is parsed before the `impl` blocks are attached, so the `step` is a placeholder first, and once all `impl` blocks are attached the body's text is parsed in the function's scope in its place (`Ez.Compiler/Syntax/Step.cs`). Two things are done on tokens and are therefore rough:

- "Uses no local of the function" is a check of the body's words against the names of the function's top-level locals. A local of an inner block of the function is not seen by the body anyway. A member reached without `me.` that has the name of a local would be refused wrongly; none can exist today since members are written `me.name`.
- A local the body declares is a local of the function after the step. The rule says so, and a clash is the usual "declared twice" error, but a block of its own would be cleaner. It is not one because a field assigned inside a block did not need to differ from one assigned at the top, and I did not want to find out mid-way. Worth a look in review.

**Not built:** steps with parameters, a step in a branch or a loop, a step in a function that is not of a type, and `Claims` deciding who may write a body (today: anything in the type's module).

**The tool** writes `step ready @optional` at the end of every generated `init`. The `Ready` key is gone.

## 13. `step`, second form (2026-12-29, built)

Philip reworked the syntax the same day, and section 12's snippets are out of date where they differ:

```ez
init() { step ready }                       # Optional by default. `@required` to demand a body.
func me.update() { step onShoot @required }
func thing() { step onStuff }

impl Scene
{
	step me.ready { ... }                   # A step of the init.
	step me.update.onShoot { ... }          # Of a member function.
	step thing.onStuff { ... }              # Of a function without `me`.
}
```

- The body names the function as it is written, so `me.` says "has an instance" on both ends. In a node it is `step it.fill.name`.
- A function of a module takes steps too, with the body in the module (`step work.noted { }` at the top level).
- **Every function of one name has the same steps** (Philip: "all calls have a consistent step surface"). An overload without the step is an error that names both. Each overload gets the body, so the body can only use a parameter they all have.
- A named `init load()` is `step me.load.name`. If a type has both an `init load` and a `func me.load`, the body names both. Not probed.
- Still not built: steps with parameters, a step in a branch or loop, `Claims`.

**Later the same day:** the choice is required. A step is written `step name @optional` or `step name @required`, and a bare `step name` is an error. Philip left it to me. Why: the points are few (a tool or a library writes them) and the bodies many, so the word costs little, and the reader of a point sees what happens when nobody writes the body, where a default would be silent.

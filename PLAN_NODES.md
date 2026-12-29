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
Ez.Nodes.moveBefore("outline/row3", "outline/row1") # Need 3: permutes rows of the tables.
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

## 7. Questions

1. Is "the editing build runs the same machinery plus a description" acceptable, with a rebuild for a new node? Or is changing structure without a rebuild a requirement?
2. Is a change meant for every instance of a type (what the `.ini` describes), or for one instance on screen?
3. Should a live tweak of a value that user code set be allowed and reported as a note, or refused?
4. Where does the description live: always in an editing build of any module, or only for hosts in generated files?
5. `Tree<Item>` in `Ez.Library`: wanted for its own sake (the tool's outline of a scene is one). Not tied to this plan in B.

## 8. First steps, if B

1. `ez describe` for nodes, as text, following `PLAN_ISP.md`: host, path, node above, traits, aspects, fields, file and line.
2. The same as a table in the program under a build switch, and `Ez.Nodes.find` and `set` for plain values.
3. A probe in the Model example: pause, change `ship/left` `local.position`, see it, print the change as an `.ini` line. Then let the tool apply it to `Yard.ini`.
4. Reorder of rows in the tables.

## 9. Known state of memory safety (2026-12-29)

No open memory bug is known to me in what nodes use. Closed this week: a `ref` to an aspect after its row may have moved (`ez guide rowMove`), and a loop that missed an `object` host of a later module. Open and not memory: a module that uses a type of another module only through inference writes C that does not compile (`TODO.md`).

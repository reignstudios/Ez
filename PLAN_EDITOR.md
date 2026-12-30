# PLAN_EDITOR

A small GUI in Rain built from prefabs, and after it a small tool that makes Rain part of how a program is put together. Agreed with Philip on 2026-12-27 as the direction. He has read it in outline and said to start; the detailed review comes at the demo. His decisions since are in the next section and override what is below them.

**The goals, in his words:** explore prefab design, and explore "Rain as part of the program construction process". Not a goal: a finished GUI, or a perfect bridge between Rain and the compiler.

**Rules that hold throughout.**

- Static structure is a prefab. A menu tree (Title, then Gameplay and Settings, then Input and Credits) is nodes of one host. What is loaded from disk or made at run time is not, and is out of scope here.
- Repeating elements such as a button are named `piece` types.
- **Y is up everywhere**, in the GUI as in 3D. The origin of a window is its bottom left corner, and a rectangle is given by its bottom left corner and its size. Units are pixels.
- Godot's names are the source when a name is needed (`Control`, `Panel`, `Button`, `Label`).
- Rain's current code is not a source of truth. Commit in steps. Expect refactoring after the review.

## 0. Decided on 2026-12-27, after the first draft

- **Roadblocks are met with B and C first**: traits define features (B), and the editor writes the repetition (C). So the button is a trait for a node, not a piece. "`up` out of a piece" (A) is not ruled out; it is looked at again when there is a working example to compare against, since going from B and C to A is easier than the reverse. Any first-class feature may be added if the demo shows the need, with run-time overhead kept as small as possible.
- **No change to the C backend that costs at run time** without telling Philip and saying exactly what was added.
- **Three things the tool needs, to be in the plan:**
	1. The Ez backend (`Builder_Ez.cs`) tested, at least minimally. It has not been exercised for a long time.
	2. An `.ini` reader and writer in Ez, copied from the C# one (`Parsing/Config.cs`) and cut to what is needed. The editor's resource files are saved and loaded with it, and the generated code can be rebuilt in full from them. The two are merged at the port.
	3. A dummy piece of user code: the button's handler prints "Clicked".
- The existing Rain code is prototype work. The GUI starts now because it is apart from the 3D pipeline; it uses the same buffer and shader code with 2D data and 2D viewports.
- It may be messy. Review and refactoring come after the demo.

## 1. What is there today

**Checked** on 2026-12-27.

- `Rain/GUI.z` is empty. `Rain/Editor.z` prints "TODO".
- Rain draws 3D meshes only: `Place3D`, `Scale1D`, `MeshInstance3D`, a `RenderPipe` with depth, and one Ez shader (`Shaders.VertColor`) that takes a color per vertex. `MeshPreset3D` has a `quad`. `ViewPort.orthographic` is an empty function.
- `SDL.Event` reads key events only. The mouse payloads (`motion`, `button`, `wheel`) are commented out in `SDL-Events.z`.
- There is no text drawing of any kind.
- Fleet and Planets show the prefab features that are built: nodes, `as Trait` nodes, `up parent Place3D?`, `up wing Carrier`.
- The driver has `build`, `run`, `check`, `parse`, `write` and `test`. Nothing prints what a module declares, and errors are text for people.

## 2. The first target

**A button in a panel**, in a new example `Rain/Examples/GUI/Menu`. One window. A panel is drawn as a colored rectangle. A button inside it is a second rectangle that changes color when the mouse is over it and when it is pressed. A click prints a line and changes the color of the panel. The panel is placed relative to the window and the button relative to the panel, so moving the panel moves the button. Resizing the window keeps both in place from the bottom left.

No text, no layout containers, no keyboard focus, no clipping, no textures. A `Label` is the first thing after the review (section 6).

```ez
# The intended shape. Names are proposals.
entity Menu
{
	var me.place Place2D                # The root: the window's bottom left corner.

	var me.panel as GUI.Panel           # A node.
	{
		var it.start GUI.Button         # A piece.
	}

	init()
	{
		me.panel.bounds = ControlBounds2D(Vec2(40, 40), Vec2(300, 200))
		me.panel.start = GUI.Button(Vec2(20, 20), Vec2(120, 40))
	}
}
```

## 3. The parts

All four are aspects, in the root `Rain` module beside `Place3D`. The controls are in `Rain.GUI`.

| Name | Kind | Holds | Written by |
|---|---|---|---|
| `Place2D` | aspect | `position Vec2`: the bottom left corner in window pixels | the layout loop |
| `ControlBounds2D` | aspect | `offset Vec2` from the corner of the node above, and `size Vec2` | the program |
| `MeshInstance2D` | aspect | a weak reference to a `MeshResource2D`, and a `color Vec4` | the program |
| `InputRect2D` | aspect | `hovered`, `pressed`, `clicked` | the input loop |
| `MeshResource2D` | object | the GPU buffers of a unit quad (0,0 to 1,1) | made once |
| `GUI.Panel` | trait for a node | `place`, `bounds`, `mesh` | |
| `GUI.Button` | piece | `place`, `bounds`, `mesh`, `input`, and three colors | |

Three loops do the work, each a plain `all` loop in `Rain.GUI`:

```ez
# Layout: top down, like `move` in Fleet.
all place Place2D, bounds ControlBounds2D, up parent Place2D?
{
	if parent { place.position = parent.position + bounds.offset }
	else { place.position = bounds.offset }
}

# Input: after layout, once a frame, from the mouse state.
all place Place2D, bounds ControlBounds2D, input InputRect2D { ... }

# Drawing: one quad for each, scaled to its size.
all place Place2D, bounds ControlBounds2D, mesh MeshInstance2D { ... }
```

**Draw order** is the order of the rows: nodes of a host in declaration order, so a parent before its children. Between a host and its pieces the order is not something the language promises (section 4). The first demo turns depth testing off and draws panels in one loop and buttons in a second (`!InputRect2D`, then with it), as Fleet does for hulls and fighters. That is a stopgap, and "what decides draw order" is a question for the review.

**Why `Place2D` is separate from the bounds.** `Place2D` is the resolved place and nothing else, so a sprite or a 2D game object can use it without being a control. I did not add rotation or scale to it; a control does not need them, and a `Basis2D` can join when something does.

## 4. Roadblocks I expect, stated before starting

**1. A button that is a `piece` cannot see the panel that holds it.** This is the important one. `ECS.md` says: "`up` stays inside one host. It does not reach from a named `piece` with aspects into the type that holds it", and a piece with aspects "is not a node of the type that holds it". So the layout loop above gives every button a `nil` parent, and the button is placed against the window, not against its panel. A loop that binds the owner skips pieces as well.

The ways out, in the order I would try them:

- **A. Let `up` cross from the root of a piece into the node that holds it.** A language change. The piece already has an injected index; it would also record its holder (the hidden `_host` that the prefab plan left room for) and which node of it. This is what makes "a button is a piece" work as you described it, and I think it is the right answer if pieces with aspects stay. It costs a word or two per piece instance.
- **B. Make the button a trait**: `var it.start as GUI.Button { }`. It works today, `up` reaches the panel, and since 2026-12-26 a trait is the reusable node shape. It costs nothing new. What is lost: a trait cannot be constructed with arguments, and it is not a type one can hold a list of.
- **C. The host places its buttons by hand** in its `init` or in a function of its own. It works today and is exactly the repetition a prefab should remove.

Your note from 2026-12-26 says whether a `piece` with aspects stays an ECS feature is to be looked at again. A GUI is a good test for that question, so the plan is: build the button as a piece first, show the wall with a small test, then build B beside it in the same example, and decide A at the review with both in front of us. I will not start A on my own.

**2. A node takes no constructor arguments.** Its fields start at their defaults and the host's `init` assigns them. `MeshInstance3D` has no default, and Fleet assigns six of them by hand. Every panel will need the same. A default that reads a shared resource (the unit quad) may be enough; if not, this is the second language point for the review.

**3. A click has to reach code.** With a piece there is no function per instance, so the first demo polls: `if me.panel.start.input.clicked { ... }`. With a trait the node can write its own function, as `Craft.report` does in Fleet. Function values would be the usual answer and are not in the language; I do not plan around them.

**4. Per-instance color.** `VertColor` takes its color from the vertices. A second small Ez shader (`Shaders.Flat`: one matrix and one color as uniforms) is needed. It is a few lines, and a use of the shader module design outside the first example.

**5. `Ez.GPU` and `Rain.GPU` collide** (open in `TODO.md`). A second shader in Rain meets it again. I will write `Ez.GPU.Shader` as the existing one does and leave the rename to you.

## 5. Steps to the demo

Each step ends with something that runs, and a local commit.

| Step | What | Done when |
|---|---|---|
| G1 | Mouse events in `SDL-Events.z` (`motion`, `button`), and a small `Rain.Input` that holds the mouse position (flipped to Y up) and button state for a frame | A test program prints position and clicks, with Y growing upward |
| G2 | `ViewPort.orthographic` for a window in pixels with Y up; `MeshResource2D`; `Shaders.Flat`; a 2D `RenderPipe` without depth | One colored rectangle at a place and size given in pixels, correct after a resize |
| G3 | `Place2D`, `ControlBounds2D`, `MeshInstance2D`, the layout and draw loops | A hand-written entity with a rectangle in a rectangle, as nodes |
| G4 | `InputRect2D` and the input loop | The inner rectangle reacts to hover, press and click |
| G5 | `GUI.Panel` as a trait and `GUI.Button` as a piece; then the button as a trait beside it (roadblock 1) | `Examples/Menu` as in section 2, with a note in the file on what each form could and could not do |
| G6 | `ez suite` tests in `Ez.Tests` for any language behaviour this leaned on that has no test yet (a piece with aspects under `up`, for one). Rain itself is not in the suite. | The suite passes |

**The review is after G5.** I stop there and report: the demo, the list of what was awkward, and the questions of section 4 with what the code showed.

What I will not do before the review: any change to the language or the compiler, beyond fixing a bug that blocks a step (with a test, and said in the commit).

## 6. After the review: the tool

This part is a sketch. It will change with what the demo shows, so it has less detail on purpose.

**The idea to prove.** A scene the user edits is data in a Rain file. On Build, Rain writes the Ez that declares it, next to the user's code, and the driver builds both. The user's code is never written to.

**E1. A scene file and a generator, with no window.**

```ini
; Menu.rain  (Rain's own format, not an Ez configuration file)
[Menu]
Kind = entity

[Menu.panel]
As = Rain.GUI.Panel
Offset = 40, 40
Size = 300, 200

[Menu.panel.start]
Type = Rain.GUI.Button
Offset = 20, 20
Size = 120, 40
```

From it the tool writes `Menu-gen.z`: the `entity Menu` with its nodes and an `init` that assigns the values. The user's `Menu.z` adds behaviour with `impl Menu { impl me.panel { ... } }`, which is legal today. Then it runs `ez build`.

**Decided here, since you left it to me: the tool is a console program written in Ez, and it talks to the driver by starting it as a process** (your option B). Reasons: it is the least machinery, it is the shape the thin language server was going to have, and an Ez program that reads a file, writes a file and starts a process is a fair test of the library (`Ez.Files`, `Ez.OS`). AOT linking of the C# compiler (option A) would put work into a bridge that the port to Ez replaces. If the Ez library turns out to be too thin for the text handling, the fallback is to say so and fill the library, not to move the tool to C#.

E1 needs nothing new from the driver: a wrong trait name in the scene file is an ordinary compile error in `Menu-gen.z`.

**E2. What the driver gives back, as data.** Two additions, both small, and both are what the language server needs too:

- **Diagnostics as data**: `ez check` and `ez build` with a switch that prints each error as one line of fields (file, line, column, end, message). This is stage L1 of the language server in `PLAN_ALL.md`, and for Rain it is how an error in a generated file can be shown against the scene node it came from.
- **`ez describe <Module>`**: prints the declarations of a module as lines of fields (category, name, base or trait, fields with their types). This is how the tool learns which traits, pieces and aspects exist, so that a GUI can offer them. It is "viewing user code through the tree" in its smallest form.

The output is one record per line with tab-separated fields, because Ez has no JSON reader and such lines are trivial to read in any language. A JSON form can be added for VS Code when the server is written.

**On starting the language server side by side:** I would not write the server itself in this plan. The shared part is the two driver additions above, and they are in. A C# server on top of them is a separate small piece of work with no bearing on prefabs, and it can start whenever you want it, from the same outputs.

**E3. A window for the tool, built from Rain's own GUI.** A tree of the scene's nodes, the fields of the selected node, and a Play button. This needs `Label` and text entry, so it waits for the GUI to grow: an 8 by 8 bitmap font in a texture first, then `Label`, then a one-line `LineEdit`. This is where the editor becomes its own first real user of the prefab GUI.

**Open for E1, to answer by trying:**

- Can a generated node declared `as Trait` have its required function written by the user in an `impl me.node` block of another file? If not, that is the case body files were designed for, and the first concrete reason to build them.
- IDs (`[Ez] ID`, `@ID`, `$"..."`): not needed while nothing moves. E1 uses names. They come in when the tool can rename or move a scene.
- Where a scene's values live: assigned in a generated `init`, or as defaults on generated fields. Tied to roadblock 2.

## 7. Questions for the review of this plan

1. Roadblock 1: is the order "piece first, show the wall, trait beside it, decide at the review" what you want, or do you already know you want A (`up` out of a piece)?
2. Is "no text in the first demo" acceptable, or should `Label` with a bitmap font be part of it?
3. The tool as an Ez console program over the driver's standard output: agreed?
4. Names: `ControlBounds2D` (yours) holds an offset and a size. Would you rather split it (`Offset2D`, `Size2D`) so that a size can be used alone?

## 8. What the work showed (2026-12-27)

**Built.**

- `Rain/Examples/GUI/Menu`: the button in a panel, written by hand. One entity, two nodes (`as GUI.Panel`, `as GUI.Button`), four aspects, three `all` loops in `Rain.GUI`. `ez run Menu`.
- `Rain.Ini` (`Library/Rain/Ini.z`): the `.ini` reader and writer in Ez. Sections and keys keep their order, so a file that is loaded and saved reads the same. Comments are dropped on save.
- `Rain/Tools/Editor`: the editor as a console program in Ez. `Editor gen Title` writes `Title-gen.z` from `Title.ini`; `Editor set Title panel/start Size "200, 60"` changes the resource, saves it and writes the code again; `Editor play Title App` writes the code and runs `ez run App`. An unchanged generated file is not written, so a build has nothing to do.
- `Rain/Examples/GUI/Title`: the same menu made that way. `Title.ini` is the resource, `Title-gen.z` is generated (the entity `Scene` with its nodes and its `init`), `Title.z` is the user's half (`impl Scene` with a field and the click handler), `App.z` is the main loop. `Check.z` runs the scene with no window and clicks the button through `Rain.Input`.

**How a click reaches user code** (changed 2026-12-28, after Philip's first look). The user writes the function the trait asks for directly on the node, from their own file: `impl Scene { impl me.panel.start { func it.pressed() { ... } } }`. This is built already, deep path included, and the generated file declares the node with empty braces. A missing function is a compile error at the node in the generated file. The first version had the resource name a function (`On pressed = startPressed`) and the generated node forward to it; that is removed.

Not built, and the next thing wanted: `impl me.start { }` through a path name the editor writes (`def me.start = me.panel.start`). Today it is refused: "`me.start` is not a node of `Scene` declared above this `impl`". Without it the user's code names the full path, and breaks when the editor moves the node.

**Checked.** `Check` prints "Clicked 1" for a click on the button and counts none for a click beside it. The window was checked by sending mouse messages to it and capturing it: that worked on the first run (hover, press, click, panel recolored) and not on later runs, where SDL ignored the posted messages, so the capture shows drawing and layout reliably and clicks only once. Philip should click it himself.

**What was awkward or missing, in the order met.**

1. **A `def` cannot hold a `Vec4`** ("must be a compile-time value"). The button colors are functions. **Since 2026-12-30** they are named values of `Color` in `Ez.Math` (`Color.azure`, `Color.sky`, `Color.cobalt`), and the color of a 2D mesh and of a text is a `Color`. A `def` of a value is a note in `TODO.md`.
2. **`Panel` and `Button` repeat `place`, `bounds` and `mesh`.** Not tried: a trait built on another trait, which is what a `Control` would be.
3. **A node takes no arguments**, so every rectangle is set in the host's `init`. The editor now writes those lines, which is answer C working as meant.
4. **Draw order is a stopgap** (section 3). Nothing in a prefab says "over" or "under".
5. **A field added in an `impl` cannot be given a value where it is declared** ("assign it in an `init`"), and the `init` is in the generated file. So the user's half of a scene can only add fields that start at their default. The resource has a `Ready = name` key in `[Rain]` that makes the generated `init` call a function of the user's; it is the only way in today.
6. **`init main()` takes no arguments.** The tool reads the C runtime's `__argc` and `__argv`, which exist on Windows only. (Since 2026-12-30: `OS.arguments()`. Points 7 to 9 are closed the same day: `Ez.Files`, `Ez.OS`, `Text.trim` and `split`, and the bug is fixed.)
7. **`Ez.Files` and `Ez.OS` are empty.** The tool and `Rain.Ini` use `C.IO.fopen`, `fgets`, `fputs` and `C.Lib.system`. There is no way to list a folder, so the tool cannot find the resources of a project by itself.
8. **`Text` has no `trim` and no `split`**; both are in `Rain.Ini` for now. `find` gives an `Int` (-1 for none) and every index is a `Count`, so a search is followed by `Count::at` each time.
9. **A compiler bug, not fixed, worked around.** A module that uses a type of another module only through inference (`for section = file.sections.each()` with `section` an `Ini.Section`, never named) writes C that does not compile: "invalid use of undefined type `struct RainIniSection`", and the `List<Text>` functions it calls are not declared. Naming the type once in the module (a parameter `section Ini.Section`) makes it build. Seen in `Tools/Editor/Editor.z`; not yet reduced to a small test.
10. **The compiler reads `Title.ini` too**, as the configuration of the module `Title`. It ignores the sections it does not know, but a dot in a header means options (`[C.Linux]`), so a node path is written with a slash: `[Node panel/start]`.
11. **A guard that worked**: a global of `Rain.Input` cannot be assigned from another module. `Check.z` had to go through functions (`Input.moveMouse`, `pressMouse`), which is better anyway.

**The Ez backend** (`ez write <Name> -Ez`), run over the 15 programs of `Ez.Examples`:

- 7 print without an error (`Hello`, `Blank`, `Iterator`, `While`, `Bracket`, `Buffer`, `Iterators`). The other 8 stop at "Unhandled node type: SendAction", in the library's own modules.
- None of the printed files is the program again. The backend prints the tree after injection and lowering: a file is wrapped in `module Name { }`, `init main()` is printed as `init()`, every type category is printed as `type`, an `init` shows its injected `var me` and `return me`, and compiler-written functions (`_sent`) are printed with the rest.
- So it is not a round trip today, and making it one means printing the tree as parsed, before injection, for every construct of the language.

**My view on it:** the tool is an Ez program and cannot call the C# backend, so it writes its Ez as text, and for the shapes an editor generates (a type, its nodes, an `init` of assignments) that is a page of code. I would not repair `Builder_Ez.cs` for the editor. Its value is for the port and for tools that rewrite code, and it should then be rebuilt on the parsed tree with a print, parse, compare test in the suite. This is Philip's call; nothing was changed in the backend.

**Not started:** `ez describe` and diagnostics as data (E2), a window for the tool (E3), IDs, body files.

## 9. Pain points to expect at scale (2026-12-28)

1. **User code holds node paths.** `impl me.panel.start` breaks when the node is moved or renamed in the editor. An editor-written path name (`def`) that `impl` accepts fixes the move; a rename needs the ID (`@ID`) on the node.
2. **The error for a missing function names `Scene_panel_start`**, the compiler's own name for the node, and points into the generated file. It should say `me.panel.start` and, better, point at the resource.
3. **Every value is an assignment in one `init`.** A scene of 200 nodes is a 400-line `init`, and one changed value rebuilds the module. Defaults on generated fields, or data the scene loads, would be the answers to weigh.
4. **One trait function for each event of each node.** A button has `pressed`; a slider has three or four. Every node must write all of them, since a trait function without a body is required. Default bodies that do nothing make them optional, at the cost of a call that does nothing.
5. **A handler can only be a function of that node.** Two buttons that do the same thing write it twice, or both call a function of the scene.
6. **The user's state has no `init`** (point 5 of section 8). The first scene with a field that is not default-valued hits it.
7. **One scene is one type.** A button used in ten scenes with the same look is ten sets of assignments. That is the case for the `piece` form, or for a trait with defaults, and where "`up` out of a piece" comes back.
8. **Draw order and input order** follow row order, which nothing in the scene controls (section 3).

## 10. The Panels test (2026-12-28)

`Rain/Examples/GUI/Panels`: three windows in one scene, each a panel with a drag bar and one or two rows of buttons. 21 nodes, three deep (`tools/move/left`), ten buttons with ten callbacks. `Desk.ini` is the resource, `Desk-gen.z` is generated, `Desk.z` holds every callback, `Check.z` clicks and drags with no window. Rectangles only.

Added for it: `GUI.DragBar` and the aspect `DragHandle2D`, `GUI.Windows.drag()`, `Input.mouseDelta`, `SDL.captureMouse`, and "only the topmost rectangle under the mouse is hovered".

**Checked** with `ez run Check`: a click on `colors/cool/teal` and on `tools/move/right` runs each callback; dragging the bar of `log` by 50, 30 moves the window and the button inside it; with `log` moved over `colors`, a click where both windows are reaches the button of `log` only. The window was captured once and shows the three windows as laid out. Dragging with the real mouse is for Philip to try.

**How `impl me.path` held up.** Well. Ten callbacks on ten nodes in one file read clearly, the one-line form (`impl me.colors.cool.teal { func it.pressed() { ... } }`) is short enough to list, and a callback reaches any other window through `me`. Nothing about the count or the depth got in the way. What does not hold up is below.

**What it showed.**

1. **A library `all` loop that matches no node of the program is a compile error.** `GUI.update()` first called the drag loop, and Menu and Title, which have no drag bar, stopped building: "No entities match `all` statement parameters", with no file or line. The guard is right for a program's own loop and wrong for a library's: every optional feature of Rain would break every program that does not use it. Worked around by putting the loop in a module of its own (`Rain.GUI.Windows`) that only Panels reaches. This is the most important finding of the test, and it needs a rule: probably that such a loop is an error only in the program's own package, or only under a switch.
2. **A trait cannot declare a node** ("A node is declared in a type"; checked with a probe). So "a window is a panel with a bar" is not one shape. Each window in the resource is written out as its panel, its bar and its rows, and the tool writes each out again. That is answer C doing the work, and it means the editor needs its own notion of a template. A trait that could carry nodes would make the template a language thing.
3. **User code repeats the scene's paths and values.** A button moved from one row to another breaks `impl me.tools.move.left`. `gather` and `spread` write window positions that are in the resource, because user code cannot read the resource. Path names written by the editor (`def`) and generated `def`s for values would answer both.
4. **A node name can be a keyword.** A row named `all` made the generated file fail to parse. The tool must refuse such a name, and needs the compiler's word list for that. **Since 2026-12-30** the tool refuses a reserved word, an empty name and a name with a character a name does not have, with a message that names the section. A probe of that day shows that the parser reads a keyword as a node's name wherever a node is named (after a dot), so the refusal of reserved words is stricter than needed (`TODO.md`, the look-ahead item). **Why a path in a resource is written with `/`** (asked by Philip 2026-12-30, who would prefer the dot of Ez; tried that day): the compiler reads the same `.ini` as the configuration of the module, and there a dot in a section name starts an option (`[C.Linux]`), so `[Node panel.start]` stops the build with "names `start` after its name: an option is an UpperCase word". **Changed the same day:** the configuration reader skips a section whose name has a space (`Modules.md`, "Configuration files"), and paths are written with a dot: `[Node ship.left.a]`, `Rain set Yard ship.left Mesh cube`. Older notes in this file still show `/`. Philip: the nodes in a file of their own may be the better answer in the long run.
5. **No window can come to the front.** Rows are drawn in declaration order, so `log` is always over `colors`, whichever was touched last. Order between the nodes of one host is fixed when it is compiled. A depth value per window (an aspect the draw loop reads, with a depth buffer) would do it without changing the language. Hit testing has the same order and would need the same value.
6. **"Topmost" is found by counting rows in two loops** that must visit the same rows in the same order. It works, and it leans on an order the specification calls unspecified between hosts.
7. **A callback runs after the layout of its frame**, so what it moves is drawn in place one frame late. The order of the loops is the program's, and a GUI wants "input, callbacks, layout, draw".
8. **Every button has the same color**, because the button loop writes the color of each one every frame from three fixed colors. A style per node is the next aspect.

## 11. Decided on 2026-12-28

- **How strict a part of the code is checked is set for a module, in its `.ini`.** Two cases of one idea, that whole sections of a program run under stricter or more relaxed rules:
	- **An `all` loop that matches nothing.** Strict is the default: it is an error. A module's configuration can allow it, and the loop then runs zero times. `Rain.GUI` allows it. If it must be narrowed to one loop or function later, that is an attribute.
	- **"A `free { }` wraps this."** A `free { }` is meant for the top of engine code (the inside of the game loop), written by those who know why. Everything below it should be able to assume that memory is safe to free, with further scopes only as valves for memory pressure. A module's configuration would say that it is always entered inside a `free { }`; the checks that ask for a scope are then skipped inside it, and the rule is enforced where the core program enters it. **Built 2026-12-30** as `Free = true` in `[Ez]` (`Ownership.md`, "A module that is always inside a free scope"; test `Project/FreeModule`). Entry is checked with what the loop check already had: the need for a scope goes up through the callers, across modules and through every function that implements a trait function. Only a function that frees, drops a host of rows or changes a mode outside a scope of its own is held to it, so setup before the first scope needs none. `Rain.ini` sets it; no Rain function counts on it yet.
- **A trait may declare nodes.** A node of the trait is copied into each taker, like its fields and default bodies, with no cost at run time. Limits, accepted: such a trait is taken only by an `entity`, `object`, `piece` or node (found by looking at its members); the taker reaches into a copied node with `impl it.name { }`; the nodes are not reached through a trait binding or a trait parameter of an `all` loop; a name that collides with one of the taker is an error. To be removed or merged later if it goes unused.
- **Windows that come to the front are the dynamic layer.** Static structure is the default and not a requirement: what must be reordered at run time opts in, as separate hosts with an order of their own. What is inside each window stays static.
- **Callbacks stay immediate.** The one-frame lag is the order of the passes: input first (against the places of the last frame, which is what was clicked), then drag, then layout, then draw.

**Built the same day.**

- `EmptyAll = Allow` in `[Ez]` of a module's `.ini` (`ECS.md`, "ECS iteration"; `Modules.md`, "Configuration files"). It holds for the module and the modules in it, and not for those that use it. `Rain/GUI.ini` sets it, the drag loop is back in `GUI.update()`, and `Rain.GUI.Windows` is gone. The error now names the loop's file and line. Test: `Project/EmptyAll`.
- Nodes in traits (`Types.md`, "`trait`"). `GUI.Window` is a panel that declares its `bar`, and the three windows of Panels take it. In a node that a trait declares, `me` is the type that takes the trait, as in a default body. An `impl me.node { }` may now be written before the node is there, since a trait's nodes are made when the `impl` blocks are attached; a node that never appears is the same error as before. Tests: `TraitNodes`, `TraitNodeTwice`, `TraitNodeStruct`, `TraitNodeMissing`.
- In the resource, a node without `As` is one a trait above declares: the tool writes `impl it.bar { }` for it and its values.
- No cost at run time in either: the first changes a compile-time check, and the second is read as if the node were written in the taker.

**Seen on the way.**

- A trait's fields and nodes are read from the place of the taker, so `GUI.Window` writes its bar as `GUI.DragBar`, a name that only resolves because the program says `using Rain`. A library trait should resolve its own names from its own module.
- The node of a trait comes after what the taker declares, so the bar of a window is drawn and hit after its rows. It does not show here, and it will when the order within a window matters.
- An aspect named with its module in an entity of another module (`var me.mark Kit.Mark`) fails with "Can't find name token"; with `using Kit` it works. Not reduced.

## 12. `impl` through a path name (2026-12-28)

A step of `impl me.path { }` may be a `def` path name that leads to a node (`Types.md`, "Nodes"). The resource gives a node a name with `Name = teal`, the tool writes `def me.teal = me.colors.cool.teal` into the generated file, and the user writes `impl me.teal { func it.pressed() { ... } }`. Tests: `NodeImplPathName`, `NodeImplPathField`.

**Checked**: with `violet` moved in the resource from `colors/cool` to `log/state`, the tool wrote the new `def`, and Panels built with `Desk.z` untouched. So the user's file now depends on the names the resource gives, and no longer on where a node is.

Still open from section 9: a value for a field declared in an `impl`, values of the resource as names for user code, events nobody handles, and the dynamic layer for windows.

## 13. Thoughts for the next discussion (2026-12-28, nothing decided)

**User state and setup in a generated scene.** Three ways, with what a probe showed:

- **A function the generated `init` calls** (`me.ready()`, the `Ready` key the tool has). Works today. The user's fields must have defaults, since the field is declared in an `impl` and takes no value there, and the call comes after the editor's assignments.
- **A value where the field is declared in an `impl`** (`var me.speed Num = 2.5`). A compiler change. Only constants, as Philip says.
- **The user's type derives from the generated one** (`entity Scene SceneBase { init() { me.base() ... } }`). Probed: fields, `me.base()` and the rows of the base's nodes all work. But the derived type cannot write `impl me.panel { func it.pressed() }` for a node of the base: the node belongs to `SceneBase`, and its functions are fixed there. So the handlers would have to live in the base, where `me` is `SceneBase` and the user's fields are out of reach. Inheritance takes away the thing `impl me.path` gave.
- A fourth, which keeps one type: **the user writes the `init`, and the editor's half is a function** the tool generates (`func me.build()`), which the user's `init` must call first. That is the "base call" without a base type. It needs one rule: an `init` may hand the setting of nodes to a member function, which today's "assigned on every path of the `init`" check does not see through.

**One trait per event.** It works today for nodes, with no pointer to a node: an `all` loop takes a trait as a parameter and visits only the nodes that implement it (`all input InputRect2D, button Button`). The table is found per row, so a node costs nothing for it. So `impl as SliderChanged { }` in the nodes that care, and one loop per event in the library, is possible now. With `EmptyAll = Allow` a program where no node handles an event still builds. What is missing is only a reference to a node as a trait outside a loop (Philip's fat pointer: instance and offset, three words when weak). Nothing in the GUI so far needs one.

## 14. The Model demo (2026-12-28)

`Rain/Examples/GUI/Model`: one generated scene that holds a ship of seven parts, drawn in 3D, and a window that lists the parts, one row each. `Yard.ini` is the resource, `Yard-gen.z` is generated, `Yard.z` is the user's half, `Check.z` clicks rows with no window.

- **The model is a prefab** as in Fleet: a part is a node that takes `Model.Part` (`Rain.Model`), placed from the part above it with `up parent Place3D?`. The resource gives a part its `Mesh`, `Position`, `Scale` and `Spin`.
- **The window is made from the model.** `Outline = ship` on a control tells the tool to write a row for each part under `ship`: a light and a button, set in by the part's depth. The button's function is generated too (`Model.toggle(me.ship.left.shown, me.outline.row1.light.mesh)`), since a row follows from the model and holds nothing of the user's. A part that is off hides the parts under it, with `up parent Shown?`.
- **Both in one type.** The 2D and the 3D nodes are nodes of one entity, and nothing keeps them apart but their aspects: the layout loop sees `Place2D`, the model loop `Place3D`. A generated function reaches from a row to a part through `me`.
- **One frame, two passes**: `step.begin(pipe3D, true, true)` and a pass with depth, then `step.begin(pipe2D, false, false)` and a pass without. No change to the render code was needed.
- **The user's half** is one button that stops the ship, a field, and a step of the generated `init` (`step init.ready { ... }`; until 2026-12-29 a function `ready()` named by a `Ready` key, see PLAN_NODES section 12).

**Checked** with `ez run Check`: turning the left wing off hides its two craft and not the right ones, the row's light changes, turning it on restores them, and the user's button stops and starts the spin. One frame was captured and shows the ship and the outline together. Clicking with the real mouse is for Philip.

**Also changed.**

- `GUI.update()` runs input, drag, layout. A drag starts the frame after the bar is first held, or the window jumps by the distance the mouse came.
- `Basis3D.aroundY(angle)` in `Ez.Library` (the `turnY` of Fleet and Planets, which still have their own).
- Compiler fix: an aspect written with its module in a host of another module (`var me.mark Kit.Mark`). Two generated type names were looked up by their last name. Test: `AspectOfModule`.

**What it showed.**

1. **The names of a trait's fields are read from the taker**, and here it hurt: `Model.Part` must write `Model.Local3D` for an aspect of its own module, and it works only because the program says `using Rain`. This should change before more library traits are written.
2. **The outline is static.** It lists the parts the resource had when the code was written. That is right for a model that is one prefab, and it is the wall for anything that is created at run time: a list of the ships of Fleet cannot be made this way. That list is the first control that needs rows made at run time, so it is the next real test of "static first, dynamic by opt-in".
3. **Generated functions are the editor's answer to "one piece of data, two views"**, and they grow fast: one function per row. A row that knew its part (an `up` from a 2D node to a 3D one, or a reference to a node) would need none. This is the same missing thing as Philip's fat pointer, seen from the editor.
4. **A row cannot show its part's name**, with no text. The indent carries the structure and nothing else.
5. **Rows are named `row0`, `row1`**, by their place in the resource. A part added in the middle renames the rows after it; user code that extends a row would break. Names from the part's path would hold. **Done 2026-12-30:** a row is named from the path of its part below the root, `rowShip`, `rowLeft`, `rowLeftA` (`rowName` in `Editor.z`).
6. **A mesh has no default**, so a part cannot be built without `Model.setup` having run, except that nothing checks it: `Check` builds parts on meshes that were never made, and would crash if it drew.

## 15. Theory: the mesh cache and the split of the transform (2026-12-28, nothing decided)

Philip's direction: `Model.draw()` should read a mesh instance cache and not walk every part; `Shown.visible` goes, and `Shown.on` says whether the cache holds the part; the transform walk is **not** to be changed yet; `up parent Place3D?` costs a check per row; the transform might split into `LocalPlace3D`/`WorldPlace3D` (1) or into position and rotation as well (2), with a dirty marker of some name. No code is written for this yet.

My notes:

- **A cache entry cannot refer to a node.** Nothing in the language refers to a node from outside a loop. So a cache today holds values (a world matrix and a mesh), filled every frame by a gather loop that still visits every row: it splits "what is seen" from "draw it" and gives sorting, batching and culling a place, and it does not skip hidden branches. A cache whose entries stay (added when a part turns on, removed when it turns off) needs a reference to a node, and turning a branch off needs "every node under this one", which no loop gives either.
- **The optional `up` is not a check per row in principle.** Rows come in groups of one node of one host type, and whether a group has a node above is known when the program is compiled. The check can be made once per group. To verify in the generated C.
- **Version 1 removes the optional.** A root has `WorldPlace3D` only; a part has `LocalPlace3D` and `WorldPlace3D`. `all world WorldPlace3D, local LocalPlace3D, up parent WorldPlace3D` visits exactly the parts that have a parent, since an `up` that is not optional matches only those. Open: a prefab used both as a root and as a part has a local place and no parent, and no loop can ask for "nothing above" (`!up`).
- **Version 2** pays in every loop that composes a transform (four parameters and two `up`), and gains where a system reads positions alone (culling, broad phase). Aspects are already stored one array each, so version 1 loses nothing there. From memory, not looked up: Unity's Entities went from split components to one `LocalTransform`, and Bevy has `Transform` and `GlobalTransform`.
- **A dirty marker shared by several systems has the question of who clears it.** A counter of the last change, which each reader compares with what it last saw, has no such question.
- The cache, the dirty list, a row that knows its part (section 14) and a handler on a node all ask for the same thing: **a reference to a node**.

**Agreed since (2026-12-28):** the cache holds values (a matrix and a mesh), which threading needs anyway, and may be a `tuple` over a frame allocator; the `on` check is folded into a pass that runs anyway; a dirty flag for transforms only; version 1 (grouped local and world places); `!up WorldPlace3D` for "nothing above"; all examples are changed in one step. Still open: how a branch is hidden without a stored bit, and whether scale joins the local place.

**Worlds, as a theory.** Philip's rough idea: a `world` that a loop names first and that switches the loop to other rows. My reading of what the storage allows:

- Every node of a host shares one index, so a host is in or out as a whole. A node cannot leave alone.
- If the set of worlds is known when the program is compiled (a small enum on the host: running, cached, editing), each host type keeps its rows sorted into one segment per world. A loop that names a world runs one segment, with a start and an end known per row group: nothing is paid per row, and nothing at all by a type with no such field. Changing world swaps the instance across segment borders, as a free already swaps one row.
- Worlds made at run time, in a number not known (two levels loaded, a server and a client) need storage per world instance and a table looked up per row group. That is another feature, and a larger one.
- Holes: one key per host (two keys would need a segment per pair); a change of world moves rows, so inside an `all` loop it falls under the rules of a free; a loop that names no world must mean something for hosts that have the field (all segments is the simple answer); a library loop wants to leave a world out (`!Stage.cached`) more than to name one, so that hosts without the field are still visited.

## 16. Modes (theory, 2026-12-29, nothing built)

Philip's turn of the "worlds" idea: not a keyword and not the word "world". An `enum` with an attribute (`enum Stage @mode { running loading cached }`) that the compiler keeps the rows of a host sorted by. Agreed so far:

- The set is fixed when the program is compiled. Worlds made at run time are a later, more dynamic escape if ever needed.
- It is per host (`entity`, `object`), since all nodes of a host share one index and are made in one go.
- A loop that names no mode visits every segment. A loop leaves modes out with `!Stage.cached`, and several with `!Stage.cached|loading`.
- A change of mode moves rows, as a free does. Moving many at once (a level that finished loading) is a later addition.
- `visible` stays. `on` and `visible` want to be bits of one value: `enum State @flags { ... }`, combined with `|`. Flags do not exist yet.

My notes for the next round:

- **Several modes on one host cost nothing per row.** With `Stage` (2 values) and `Team` (2 values) the rows are kept in four segments, one per pair. A loop over one stage reads two neighbouring segments as one range; a loop over one team reads two ranges. So a loop pays per range, and a change pays up to one swap per segment border it crosses. The limit is the product of the sizes, which should be capped.
- **A node that exists in one mode only** (Philip's older `mode Special { var me.specialStuff { ... } }`) fits the same storage: its rows are the rows of that segment and no others, so a loop over it runs that segment without being told. Entering the mode builds the node and leaving drops it.
- **A function that differs by mode** is free inside an `all` loop for the same reason: a trait's table is found per row group, and a segment is a row group. Called from outside a loop it is a branch on the mode.
- **The assignment that moves memory.** A change of mode can follow the rule of a free exactly: at once outside a `free { }` scope, held to the end of the scope inside one, and always held inside an `all` loop. Then `me.stage = Stage.cached` is a cheap write plus "put me on the list", nothing after it is blocked, and the rows move where frees are drained. The open point is what `me.stage` reads between the write and the move.

## 17. Built: the place split, `!up` and the mesh cache (2026-12-29)

Settled before it: `@mode` is an attribute of an `enum` and nothing else for now (no `mode` blocks, no change inside a node tree); it starts as one list per mode, a change follows the rules of a `free` and is read back at once; a function that differs by mode is not called from outside a loop; flags are `enum State @flags` with `bits.on(a)`, `bits.off(a)`, `bits.has(a)` and `|`. Neither is built yet. Order: this step, then `@flags`, then `@mode`.

- **`!up Aspect`** in an `all` loop (`ECS.md`, "ECS iteration"): leaves out the nodes that have a node above with the aspect. With `up parent Aspect` in a second loop, every node is visited by one of the two and neither asks per node. Tests: `UpNone`, `UpNoneBoth`. Nothing at run time: it only picks rows.
- **`WorldPlace3D` and `LocalPlace3D`** replace `Place3D` (`Rain-Space.z`). `Rain.updatePlaces()` is the two loops: a node with a local place and nothing above takes it as its world place, and every other one is composed with the world place above. A node with a world place only is left alone. Scale stays apart and is not inherited.
- **Planets, Fleet and Model** write a local place from their own data (`Orbit`, `Spin3D`) and call `updatePlaces()`. Their own `turnY` is gone for `Basis3D.aroundY`. Shapes is a rename. Captured frames of Model, Fleet and Planets look right; Philip checks them moving.
- **`MeshCache3D`** (`Rain-MeshCache.z`): a list of `MeshDraw3D` values, a matrix and the GPU's handles of the mesh. `Model.update()` fills it from the parts that are visible, and `Model.draw()` reads it. A `struct` cannot hold a reference, so a draw holds the handles and not the `MeshResource3D`. It is an `object` with a `List` for now, not a `tuple` over a frame allocator.
- **`visible` stays** as the one stored result, written by `!up Shown` and `up parent Shown` loops.
- `EmptyAll = Allow` moved to `Rain.ini`, for all of Rain: `updatePlaces()` is in the root module, which every program loads.

**Seen on the way.** `Model.draw(step, pass, camera.viewPort)` with a weak `camera` was accepted while `draw` held an `all` loop, and is refused now that it does not ("check this weak reference"). The refusal is right; that it was accepted before looks like a hole in the check. Not reduced.

## 18. `@flags`, a draft for review (2026-12-29, not built)

```ez
enum Shown @flags { on  visible  selected }

var state Shown                         # Starts empty.
state = Shown.on | Shown.visible
state.on(Shown.selected)
state.off(Shown.on)
if state.has(Shown.visible) { ... }
```

- The values are bits: 1, 2, 4, in the order written. A variable of the type holds any set of them, and starts empty.
- It is stored in the smallest unsigned integer that holds the values: a byte up to 8, then 16, 32, 64. More than 64 is an error. (An ordinary `enum` keeps the size C gives it.)
- `a | b` joins two sets, and is a constant when both sides are. `on(x)` adds, `off(x)` takes away, `has(x)` is true when every bit of `x` is set, `any(x)` when one is. `==` compares the whole set.
- No `match` on it, and no arithmetic. It converts to and from an integer by a cast, as an `enum` does.
- At run time each of these is one instruction on an integer. Nothing else is stored.

To decide: whether an empty set is written (`Shown.none`, `Shown()`), and whether `any` is wanted now.

## 19. Built: `@flags` (2026-12-29)

The draft of section 18 with Philip's changes: `toggle` is in, and there is no `none`. Rules: `Types.md`, "Flags: `@flags`". Page: `Types/Flags.md`. Term: `flags`.

```ez
enum Showing @flags { on  visible }

var state = Showing()                   # The empty set.
state.on(Showing.on | Showing.visible)
state.off(Showing.on)
state.toggle(Showing.visible)
state.clear()
if state.has(a | b) { }                 # Both.     any(a | b): either.
if state.isEmpty() { }                  # isFull(): every value of the type.
```

- **The empty set is `Showing()`**, which adds no name to the enum. It was needed: a local that nothing assigned cannot be read (`var state Showing`, then `state.on(...)`, is the usual "assigned before use" error), so "starts empty" holds for a field and not for a local.
- **How it is built.** The eight functions and the constructor are declarations the compiler adds to the enum (`Flags.cs`), so a call is resolved and checked as any call. The lowering writes each as integer operations where the call is, so no function exists in the C: `state.off(x)` is `state = (T)(state & (T)~x)`. The type is `typedef uint8_t Name` (16, 32, 64 by count) and each value a `#define`.
- **In the C backend, added:** two operations of the IR, `BitXor` and `BitNot`, used by `toggle` and `off` only. Nothing at run time for a program without `@flags`.
- **`Rain.Model`** holds a part's `on` and `visible` as `Showing` in the `Shown` aspect.

**Seen on the way.**
- Setting a flag from a `Bool` takes four lines (`if cond { state.on(x) } else { state.off(x) }`), twice in `Model.update`. A `state.set(bits, Bool)` would make each one line. Not added: it was not in what we agreed.
- `|` and `&` between two values of a plain `enum` compile today and give a number that is no value of it (`Direction.north | Direction.east`). Left alone, since the C enums of SDL are joined that way; for an `enum` of Ez it looks like a hole.
- A `@flags` enum of 17 to 32 values inside a shader function is not refused and would write a type name GLSL does not know. Smaller ones are refused with the usual message.

## 20. `@mode`, a draft for review (2026-12-29, not built)

```ez
enum Stage @mode { running  loading  cached }

entity Ship
{
	var me.stage Stage                  # In the root of a host, once. Starts as `running`, the first value.
	var me.place Place
}

all place Place { }                         # Every host with a Place, whatever its stage.
all place Place, Stage.running { }          # Ships that are running. A host with no Stage is not visited.
all place Place, Stage.running|loading { }
all place Place, !Stage.cached { }          # Everything but cached ships. A host with no Stage is visited.

ship.stage = Stage.cached                   # Moves the rows of the ship to the cached list.
```

**Declaring.**
- A `@mode` enum is an ordinary `enum` everywhere but in the root of a host (`entity`, or an `object` or `piece` with aspects). A field of it there is the mode of the host: the compiler keeps one list of rows per value, for that host type.
- One field per `@mode` enum in a host, in the root and not in a node, since every node of a host shares one index. A derived type inherits it and has lists of its own.
- Two different `@mode` enums in one host give a list per pair. The number of lists of one host type is capped (64).

**Loops.**
- `Stage.running` as a parameter of a loop binds nothing and asks for hosts in that mode, as an aspect parameter asks for the aspect. `|` joins values of one enum.
- `!Stage.cached` leaves those out and keeps hosts that have no `Stage`, which is what a library loop wants.
- A loop that names no mode runs every list. The stage is read through the owner (`all ship Ship { ship.stage }`).

**Changing.**
- `ship.stage = value` is always allowed and `ship.stage` reads the new value at once.
- Outside an `all` loop and a `free { }` scope the rows move at the assignment. Inside either, the move waits until the outermost of them ends. So a loop never has a row moved under it, and never meets the same host twice because it moved to a list the loop had not reached.
- Until the move, loops still find the host in its old list while `ship.stage` already reads the new value. That is the one place the two disagree.
- A host that is freed while its move waits is freed and not moved.

**What it costs.**
- A host type with no mode field: nothing, in memory or time.
- A host with one: a count, a capacity and the arrays once per list. One more byte per instance (the list it is stored in, beside the mode that was asked). Creating and freeing pick the list by that byte: one index more.
- A loop runs one range per list it visits where it ran one before. Nothing per row.
- A change is one removal (the last row of the old list fills the gap) and one append: two copies of each aspect of the host, and the aspect pointers of two instances written again.

**Not in this step.** A function that differs by mode; a node that exists in one mode only; moving many hosts at once.

**Holes.**
1. A change at once moves the aspects of the host, so a `ref` to one of them taken before it points at the old place. This hole is in the language today for `free`, found while writing this:

	```ez
	ref place = second.place
	free first              # Moves the row of `second` into the gap.
	place.x = 50            # Writes the slot `second` left: `second.place.x` is still 2.
	```

	It compiles and runs. The fix is the same for both and is its own piece of work: after a statement that may move rows of a type, a `ref` to an aspect of that type is not used again, as the rule for creating inside a loop already says for the loop's variables.
2. "Waits until the loop ends" needs a place to do the moves at the end of each outermost loop whose body may change a mode. The compiler knows which loops those are, so the others pay nothing.
3. A loop over `Stage.running` that sets `ship.stage = Stage.cached` and then calls a function with its own loop over `Stage.running` finds the ship there again, since it has not moved yet. A body that minds asks `ship.stage`.

## 21. Built: a reference to an aspect after its row may have moved (2026-12-29)

Hole 1 of section 20, closed before `@mode` since a change of mode moves rows more often than a `free` does. Rule: `ECS.md`, "A reference to an aspect after its row may have moved". Term: `rowMove`. Code: `RowMoveAnalysis.cs`, compile time only.

- Checked: a `ref` local that refers to an aspect or a place inside one, and a parameter of an aspect type.
- Rows of a type may move at: a creation; a `free` or drop with no `free { }` around it in the function; the end of a `free { }` in which one was freed; a call of a function that may do these.
- Inside a `free { }` a `free` moves nothing, so the reference stays good there. A creation still moves.
- A `ref` local is good again once it is given a target (`place = ship.place`).
- Nothing in the tests or the Rain examples broke the rule.
- Left: `me` inside a function of an aspect, and a `ref` field of a `tuple`.
- For `@mode`: a change of mode at once becomes one more thing that "may move rows of a type", and a held one joins what the end of the scope moves.

## 22. Built: `@mode` (2026-12-29)

Rules: `ECS.md`, "Modes: `@mode`". Page: `ECS/Modes.md`. Term: `mode`. Code: `Mode.cs`, `TypeDefine_Mode.cs`, `AllAction.cs`, `Ez.h`.

What differs from the draft in section 20, and why:

- **One set of arrays, split into ranges**, in place of arrays per list. The first value is the last range, so a new host is appended as before.

	```
	[ cached ... | loading ... | running ... ]
	 0            _modeStart1   _modeStart2    count
	```

	- A loop that names no mode is unchanged: one range, the same code. Creating is unchanged but for one compare (`>=` for `>`): the arrays keep a spare row.
	- A change of mode moves one row per value it passes, plus the row itself out to the spare row and back. A free of a host that is not in the first value pays the same way.
	- The generated `_mode` of a host is straight code, one block per value, no loop and no table.
- **A loop does not hold moves back by itself.** A change of mode in a loop that may visit the host needs a `free { }` around the loop, by the rule and the analysis a `free` of another entity already has. Left for later: the loop as a scope of its own, which needs exit code on each `break` and `return`.
- **Held moves wait for the outermost scope**, as drafted. One list per thread of (function, instance), in `Ez.h` under `EZ_MODES`, which the compiler defines only for a program with a mode host. Each instance has two bytes: the range its row is in, and whether it waits.
- **Cut for now**, each with its own error: two modes in one host, a mode in a type that is derived from, a mode in a `piece`, a mode in a loop with `by`.

Runtime additions to the C, all only in a program with a mode host:

- `Ez__lost_drain` (the end of a `free { }`): one compare more, and the run of the held list when the outermost scope ends.
- Creating a mode host: `count >= capacity` in place of `count > capacity`, and three stores (range, waits, mode).
- Freeing a mode host: one compare per value, and a row move per range after its own.

Checked: `Pass/Lifetime/Mode` and `ModeStress` (five values, nodes, 280 hosts created, changed at once and held, freed both ways, every range checked after each step), twelve fail tests, the page's example, every Rain example, `ez suite` 740 of 740.

Found on the way, not from this work, and fixed after it: an `all` loop did not see an `object` or `piece` with aspects of a module resolved after the loop's module. Such a type became a host in its own post-resolve step, after the tables of earlier modules were made. Every one is now registered before the first loop makes its table (`TypeDefine.registerAspectHosts`). Test: `Pass/Modules/AllObjectAcross`.

Next for the editor: `Shown.on` in `Rain.Model` is the case a mode was drafted for (a hidden part still pays for its row in every loop). It is a set of two flags today, so it becomes a mode only if "on" and "visible" are folded into one enum of three or four values.

## 23. Built: a trait's names are read in its own module (2026-12-29)

Rule: `Types.md`, "`trait`", under Fields and under default bodies. The type of a field of a trait, the fields inside a node of the trait, the traits such a node takes, and the names a default body uses are found as the trait's module sees them. Before, they were read from the module of the taker, so a library trait wrote `Model.Shown` for its own aspect and worked only when the program said `using Rain` (sections 11 and 14).

- `Model.Part` no longer holds `spin`. A part that turns is `as Model.Part, Model.Spinning`, so only those have a `Spin3D` row. `Yard.ini` says so for three of the seven parts; the tool needed no change, since `As` is written out as it is.
- `GUI.Window` writes `as DragBar`.
- No cost at run time: only where a name is looked up changed.

From the discussion of the same day:

- **A reference to a node is not needed by anything in this plan.** The mesh cache holds values, a row reaches its part through a generated path, a handler is `impl me.path`, and a dirty list can be a counter. The one gap is a function that takes "any node that is a `Part`", which would be compiled once per node type. Not built until something asks.
- **Trait inheritance does not exist** (a trait's base is a category). `as A, B` on a node covers the cases seen.
- **E2 follows `PLAN_ISP.md`** (`ez define`, errors as data, one pass shared with `ez find` and `ez search`), and is not designed apart from it.
- Order by biggest blocker: rows made at run time, then text (a bitmap font first; SDL3_ttf and audio libraries need Philip to install them).

## 24. Rows made at run time, a draft for review (2026-12-29, not built, not probed)

The case: a window that lists the ships of Fleet, which come and go. The outline of section 14 cannot do it, since its rows are nodes written when the code is generated.

The wall: a row made at run time is a host of its own, and `up` reaches only inside one host. So a row cannot be laid out "under" the list node of the window by the loops there are.

**A. A row is an entity, and the list hands its place over as a value.** Library only, nothing new in the language.

```ez
# The scene (generated): the list is an ordinary static node.
var it.ships as GUI.List { }                    # Has aspect List2D: a channel number, a row height.

# The user's row type, written once for all rows.
entity ShipRow
{
	ref me.ship MotherShip!                     # What the row shows.
	var me.row as GUI.ListRow                   # Has aspect ListRow2D: a channel, an order.
	{
		var it.pick as GUI.Button { func it.pressed() { if me.ship { Game.select(me.ship) } } }
	}
	init(list GUI.Channel, ship MotherShip) { me.ship = ship  me.row.slot.channel = list }
}

# In GUI.update(), two loops and a small table of values in between:
all place Place2D, list List2D { slots[list.channel] = Slot(place, list.rowHeight) }
all place Place2D, row ListRow2D { place.offset = slots[row.channel].at(row.order) }
```

- Cost: one visit per list and one per row each frame. No nested loop, no reference, no check per row.
- One handler serves every row, and `me` is the row with its own weak link. This removes the generated function per row.
- A row whose ship is gone frees itself in a loop of the user (`all row ShipRow { if !row.ship { free row } }`).
- Open: who gives `order` (a counter per channel each frame follows storage order, which changes when a row is freed; a key from the user is stable). No clipping and no scrolling yet.

**B. A fixed set of static rows that show a moving part of the data.** The resource says `Rows = 12`; the tool writes twelve row nodes; each frame row `i` shows item `i + scroll` of a list the user keeps. Nothing is created or freed, and it is what long lists want anyway. The user must keep the list, and a handler gets an index, not a thing.

**C. A weak reference to an aspect of another host** (`ref me.under Place2D!`), so that `up` could cross hosts. This is the reference to a node again. It costs a check and an indirection per row, and rows move. Not proposed.

My choice: A first, as the test of "static first, dynamic by opt-in", with B noted for lists that scroll. A hidden row or a pooled one is a case for `@mode` on `ShipRow`.

## 25. Built: text (2026-12-29)

Theory for nodes has moved to `PLAN_NODES.md`. This plan keeps what is built for the editor and Rain's GUI.

- **`Rain.Font`**: 95 characters of 5 by 7 pixels, drawn as text in `Font.z` and made into a texture at start. No file and no library is needed. A cell is 6 by 8; the last cell is filled.
- **`Shaders.Sprite`**: one color through a part of a texture, and a pixel without ink is discarded, so no blending is set up. `Rain.GUI` draws its rectangles (from the filled cell) and its text with it, in one pipe. A program with a GUI makes its 2D pipe from `Shaders.Sprite`.
- **`Text2D`** (text, color, size of a font pixel) and **`GUI.Label`** (a place, a rectangle and a text). A label is laid out like any control.
- The tool: `Text`, `TextSize` and `TextColor` in a node of the resource, and each row of an outline has the name of its part. Section 14, point 4 ("a row cannot show its part's name") is closed.
- Checked by a captured frame of Menu and of Model, and the three `Check` programs print what they did.

Limits, known:

- One draw call per character.
- All text is drawn after all rectangles, so text of a window behind shows through a window in front. Draw order is still the stopgap of section 3.
- No clipping, no wrapping, no alignment: a text starts at the bottom left corner of its node and runs on.
- ASCII only. A character the font lacks is drawn as `?`.
- A real font needs SDL3_ttf. Its headers are installed here already; a font file is not.

## 26. Built: the tool's place, build commands, and `step` (2026-12-29)

- **The tool is `Rain/Editor/Editor.z`, built as `Rain.exe`** (was `Rain/Tools/Editor/Editor.z`). A module named `Rain` is not possible for it, since the package it uses has that top-level module, so `ProgramName = Rain` in `Editor.ini` names the file that is written (`[Ez]` key, built the same day for this).
- **`ExecBeforeBuild` and `ExecAfterBuild`** in `[Ez]` of a `.ini` of the working folder (`Specification/Modules.md`, "Commands around a build"). The three scenes use the first on Windows: `ez run App` writes `Yard-gen.z` from `Yard.ini` and then builds. The tool leaves an unchanged file alone, so the build cache is not disturbed.
	- It runs on **every** build, not only when the resource changed. The tool is fast and decides itself. "Only when the module changed" needs the driver to know what the command reads, which it does not.
	- Only the working folder is asked, never a package. That is the whole of the safety so far: building a program you downloaded can still run what its `.ini` says.
	- The tool must be built once (`ez build Editor` in `Rain/Editor`), or the build of a scene fails with the shell's "not recognized" error. The key is under `[Ez.Windows]` because the path ends in `.exe`. **Since 2026-12-30** the key is under `[Ez]` as `../../../Editor/bin/Rain gen <Resource>`: the driver adds the system's ending, and says that the tool is to be built when it is not there (`Modules.md`, "Commands around a build").
- **`step`**: PLAN_NODES section 12.

## 27. Fixed: the GUI examples crashed on exit (2026-12-29)

Philip saw the GUI examples hang for two or three seconds when closed. They crashed (exit code `0xC0000005`), and the seconds were Windows reporting it.

- **Cause.** Module variables are destroyed module by module, the program's first and the modules it uses after. `GUI.quad`, `GUI.font` and the meshes of `Rain.Model` are variables of library modules, made from the program's `context`. So the context destroyed the device, and then those resources released themselves on it.
- **Fix, in the library.** `Rain.closedDevice` holds the device of the context closed last, and each GPU owner releases only when `isOpen(me.device)`. Nothing leaks: the device releases what it has when it is destroyed. Limit: one closed device is remembered, enough for one context a program.
- **What it says about the language.** The order is right for a library that stands alone, and wrong for a library variable that holds what the program made. Other ways out: the program owns the resources (`var gui GUI.Resources` after `context`), or the library has a `close()` the program must call. Both put the burden on every program. Worth a thought in review; no compiler change was made.
- Checked: all eleven Rain examples close in under 80 ms with exit code 0 (before: 1.7 s and the crash code for the GUI ones).

## 28. Built: the order at program end, and `@needs` (2026-12-29)

What section 27 asked. Philip chose both, and inferring through fields.

- **The order is a rule now** (`Specification/Construction.md`, "Order at program end"): a module is finalized before the modules it uses, and in a module the last variable first. Before, the order between modules was that of the compiler's list. Section 27 said "the program's first": that was what I saw, not a rule.
- **`@needs(Type)`** on a type (same file, "`@needs`"; page `Modules/Needs.md`). A type that holds one needs the same. A module variable of such a type must come after a variable of the needed type in its module, or be in a module that uses that variable's module and is not used back by it.
- **Rain.** The eight raw GPU owners are `@needs(Context)`. The compiler then refused three places:
	- `GUI.quad` and `GUI.font`: now `GUI.Resources`, which the program declares after its context and gives to `GUI.draw(gui, ...)`. `GUI.setup` is gone.
	- The meshes of `Rain.Model`: now `Model.Meshes`, held by the program. `Model.cube` and `Model.tri` are weak references that `Model.setup(meshes)` sets, so generated code still writes `MeshInstance3D(Model.cube)`.
	- **Shapes**, which nobody had noticed: `Demo.BasicShapes` kept meshes made from `App.context`, and `App` and `Demo.BasicShapes` use each other, so their order is not defined. The meshes are `App.shapes` now.
- The `isOpen` guard of section 27 stays, for what the check does not see (an entity alive at exit).
- **Not covered:** two contexts; entities alive at exit.
- **Since 2026-12-30** fields are destroyed from the last declared to the first, and that is the rule (`Construction.md`, "Finalizers"). So a type that holds both, the context in a field declared before, needs nothing from outside: `object App { var me.context Context  var me.gui GUI.Resources }` is accepted as a module variable.
- **Modules that use each other are not ordered by the rule** and keep the order of the build. The test `Pass/Modules/GenericModule` depends on that order for a module made from a generic one (its tables are finalized before the program's variables, because the program gave them their types and they use it back). The first form of the order broke that test, which is how I found it. Whether that case deserves a rule of its own is open.

# PLAN_ASTEROIDS

A first draft (2026-12-30), written before the project has a folder. It moves there as `PLAN.md` when the folder is made. Nothing in it is decided unless it says so.

## 1. The goal, in Philip's words (2026-12-30)

- Asteroids was a C program, ported into Ez and Rain as it was. Its shaders (the compute ones above all) and its program logic are unlike the other examples.
- It is to leave the examples and become a real game: the test bed that drives Rain, and later a demonstration piece.
- So it is ported onto Rain's core and onto nodes **where that makes sense**. Features it has that Rain lacks move into Rain, and the game is rewritten on them.
- The example as it is stays. The game is a copy in a folder of its own, made after the node work is wrapped up.
- The rock field is the model case: a hand-kept buffer of structs today, entities afterwards, and still drawn as instances from one buffer.
- The editor work has a second purpose here: debug tools inside the running game (gizmos that edit, and changes that go back to the configuration).

## 2. What the game is today

`Ez.Projects/Rain/Examples/Astroids`, about 1400 lines, of which 400 are shaders.

- **One function holds the frame** (`flightLoop` in `Game.z`, 200 lines, 16 parameters). It reads input, moves the ship, moves the rocks, uploads, dispatches compute, and draws, in that order, with raw SDL calls throughout.
- **Rocks**: `Block<RockMotion>` of 2048 structs. Each frame a loop moves and wraps them around the camera and writes a `RockInstance` (position, scale, rotation as angles) into a mapped transfer buffer. A copy pass uploads it, a compute shader (`Shaders.RockField`) tidies it, and one instanced draw reads it as a vertex storage buffer.
- **Lasers**: `Block<Laser.Shot>` of 256, tested against every rock in `updateHits`.
- **Particles on the GPU**: dust around the camera, smoke behind the ship, laser shots and rock debris. `SmokeTrail.Trail` is already one type for three of them: a compute pipeline, an instance buffer and a state buffer.
- **Drawing**: one `RenderPipe` with the `Ship` shader, which draws ship, rocks and lasers by a mode number in its uniforms. Textures and a sampler are bound by hand.
- **Camera**: its own view and projection matrices each frame. It does not use `Camera3D`.
- **Meshes**: its own Assimp import (`loadMesh`, `uploadMesh`).
- Already on Rain: `Context`, `RenderStep`, `RenderPass`, `ComputePipe`, `BufferResource`, `Input` binds, `Events`.

## 3. What is open in the node plans

From `PLAN_NODES.md` and `PLAN_EDITOR.md`. Built since they were written: `step`, `@flags`, `@mode`, text, the place split, `!up`, the mesh cache, `Free = true`, node error names, dotted paths, `Color`.

| Open item | Where | Does the port need it? |
|---|---|---|
| **The editing build**: the description of hosts as a table in the program, `Ez.Nodes.find` and `set`, a changed value printed as an `.ini` line that the tool applies | `PLAN_NODES.md` 8, step 4 | Yes, for the debug tools. Not for the port itself. |
| **Rows made at run time** (a list whose rows come and go), option A | `PLAN_EDITOR.md` 24 | Only for a HUD list. Not a blocker. |
| **Draw order and input order** follow row order | `PLAN_EDITOR.md` 9, point 8 | For the HUD over the 3D view, soon. Philip set it aside for now. |
| **Saving nodes** (what a save writes) | `PLAN_NODES.md` 7 | With the editing build. Set aside for now. |
| A reference to a node as a trait outside a loop | `PLAN_EDITOR.md` 13 | No. |
| A value for a field declared in an `impl`; a short form for one function of a node | `TODO.md` | Comfort, no blocker. |
| `step` with parameters, in a branch or loop; `Claims` | `PLAN_NODES.md` 13 | No. |
| One scene is one type (a button used in ten scenes) | `PLAN_EDITOR.md` 9, point 7 | No: a rock or a shot is an entity type of its own, not a scene. |

So the node work does not block the port. It blocks the debug tools.

## 4. What Rain lacks for this game

Ordered by how much of the port waits on it.

1. **Instances from an `all` loop.** `MeshCache3D` keeps one draw per node, and `Model.draw` makes one draw call each. 2048 rocks need one call. Wanted: a batch that an `all` loop fills with one small struct per entity, that uploads once, and that is drawn as instances. The game's own code is the template (`Game.z` says "PLANNED: expose CPU-uploaded instancing as a general Rain feature").
	- Open: is the instance a fixed struct of Rain (place, scale, color) or the user's own, with the shader to match? The game's is its own.
	- To probe: the cost of 2048 entities in an `all` loop against the `Block` loop of today.
2. **A place in the frame before the pass.** Uploads and compute dispatches must come before `step.begin`. Today the game orders them by hand. `RenderStep` wants named phases, or the batch and the particle types do their own upload when asked.
3. **GPU particles as a Rain type.** `SmokeTrail.Trail` moves into Rain nearly as it is. The shaders stay with the game.
4. **A material.** Textures and a sampler bound by hand today. `Rain/Texture.z` loads a texture; nothing ties textures, sampler and pipe together.
5. **Hits.** Shots against rocks is a loop inside a loop over two arrays. As entities it is an `all` inside an `all`, or a grid. To probe: whether a nested `all` over two kinds is allowed and what it costs. A grid may be wanted anyway at 2048.
6. **A camera that follows.** `Camera3D` with a chase behaviour, in place of the game's own matrices. `context.update()` then handles a resize.
7. **Mesh import in Rain.** The Assimp import is in the game. It belongs with `Rain.Assets`.
8. **Leftovers in the game**: its own depth resize (Rain does it now), `fatal` after `!?` on resources, the `Ez.GPU` and `Rain.GPU` name clash that makes it write `Ez.GPU.Shader`.

Not missing: input binds, events, compute pipelines, entities made and freed at run time (Fleet does it), `@mode` for a pooled or dead entity, text, the GUI nodes for a HUD.

## 5. What the debug tools need

1. The editing build of `PLAN_NODES.md`: find a node by path, read and set a field, and say the change as a line the tool can save.
2. **Lines in 3D**: an immediate way to draw a line, a box, an axis. Nothing in Rain draws lines today.
3. **Picking**: a ray from the mouse against the bounds of nodes.
4. **A panel in the game** that shows the picked node's fields. The GUI nodes can draw it. Its rows come and go, which is the run-time rows item of section 3.
5. **Pause and time scale**, so that a thing can be picked while the world stands still.
6. **Values worth tuning as data.** Today they are `def` in code (`rockCount`, `cameraStiffness`). A tweak can only be saved for a value the resource holds, so the game's tunables move into its resource.

## 6. A possible order

1. **Rain core, in the example first**, since each is testable there and the example keeps working: the instance batch (4.1), the frame phases (4.2), particles (4.3). Then material, camera, mesh import.
2. **The folder.** Copy the game out, with this file as its `PLAN.md`.
3. **The port in slices**, the game running after each: rocks as entities drawn through the batch; shots as entities and hits; the ship as a host with nodes (hull, engines, guns) from a resource; the HUD with GUI nodes.
4. **Debug tools**: lines, pause, picking, then the editing build and the panel.

Steps 1 and 4.1 of the debug tools (the editing build) do not depend on each other, so the node work can run beside the Rain work.

## 7. Questions for Philip

1. **Rocks on the CPU or on the GPU?** As entities, the rocks are moved by an `all` loop on the CPU and uploaded, as today. The other way is state on the GPU and compute that moves them, which is faster and out of reach of the ECS, of hits and of the debug tools. I read "ECS versions while retaining its indirect-instancing nature" as the first. Right?
2. **Where does the game live**, and under which name: `Ez.Projects/Asteroids`? The example folder is spelled `Astroids`.
3. **Is a shot an entity too?** 256 at most, and hits want them where the rocks are. I would say yes.
4. **Does the instance batch come before the folder?** I would build it inside the example first (section 6, step 1), so the copy starts from a game that is already half on Rain.

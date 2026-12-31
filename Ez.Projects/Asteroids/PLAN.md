# Asteroids: the plan

Begun 2026-12-30 as `PLAN_ASTEROIDS.md`, and moved here when the game got its folder the same day. Nothing in it is decided unless it says so.

**The game is this folder**, `Ez.Projects/Asteroids` (Philip, "for now"): a copy of the example `Ez.Projects/Rain/Examples/Astroids`, which was removed on 2026-12-30 (Philip: not worth keeping for comparison now; it is in the history before commit "Rain examples: Astroids is gone") as it was on 2026-12-30, with only its paths and its window title changed. `ez build Game` here, from PowerShell. The example stays as it is and is not worked on. Where this file says "the example" for a step still to do, the work happens here.

## 1. The goal, in Philip's words (2026-12-30)

- Asteroids was a C program, ported into Ez and Rain as it was. Its shaders (the compute ones above all) and its program logic are unlike the other examples.
- It is to leave the examples and become a real game: the test bed that drives Rain, and later a demonstration piece.
- So it is ported onto Rain's core and onto nodes **where that makes sense**. Features it has that Rain lacks move into Rain, and the game is rewritten on them.
- The example as it is stays. The game is a copy in a folder of its own, made after the node work is wrapped up.
- The rock field is the model case: a hand-kept buffer of structs today, entities afterwards, and still drawn as instances from one buffer.
- The editor work has a second purpose here: debug tools inside the running game (gizmos that edit, and changes that go back to the configuration).

## 2. What the game is today

About 1400 lines, of which 400 are shaders.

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

1. **Instances from an `all` loop.** Built as `InstanceBatch<Item>` (`Rain/Library/Rain/Graphics-Instances.z`): `begin()`, `add(item)` for each copy, `upload(step)` before the pass, `bindTo(pass, slot)` in it, and `count` for the draw. `Item` is the program's own struct. The rocks of the game go through it. What follows is what was asked before it was built. `MeshCache3D` keeps one draw per node, and `Model.draw` makes one draw call each. 2048 rocks need one call. Wanted: a batch that an `all` loop fills with one small struct per entity, that uploads once, and that is drawn as instances. The game's own code is the template (`Game.z` says "PLANNED: expose CPU-uploaded instancing as a general Rain feature").
	- Open: is the instance a fixed struct of Rain (place, scale, color) or the user's own, with the shader to match? The game's is its own.
	- Probed: 2048 entities in an `all` loop cost the same as the `Block` loop of today (section 7).
2. **A place in the frame before the pass.** Not built as named phases: the batch does its own upload when asked, and the game still calls things in order by hand. To look at again when the cull pass comes, since that is a second thing that must happen between upload and pass. Uploads and compute dispatches must come before `step.begin`. Today the game orders them by hand. `RenderStep` wants named phases, or the batch and the particle types do their own upload when asked.
3. **GPU particles as a Rain type.** `SmokeTrail.Trail` moves into Rain nearly as it is. The shaders stay with the game.
4. **A material.** Textures and a sampler bound by hand today. `Rain/Graphics-Texture.z` loads a texture; nothing ties textures, sampler and pipe together.
5. **Hits.** Shots against rocks is a loop inside a loop over two arrays. As entities it is an `all` inside an `all`, or a grid. To probe: whether a nested `all` over two kinds is allowed and what it costs. A grid may be wanted anyway at 2048.
6. **A camera that follows.** `Camera3D` with a chase behaviour, in place of the game's own matrices. `context.update()` then handles a resize.
7. **Mesh import in Rain.** Done: `Assets.MeshFile(context, path)` (section 7b).
8. **Leftovers in the game**: its own depth resize (Rain does it now), `fatal` after `!?` on resources, the `Ez.GPU` and `Rain.GPU` name clash that makes it write `Ez.GPU.Shader`.

Not missing: input binds, events, compute pipelines, entities made and freed at run time (Fleet does it), `@mode` for a pooled or dead entity, text, the GUI nodes for a HUD.

## 5. What the debug tools need

1. The editing build of `PLAN_NODES.md`: find a node by path, read and set a field, and say the change as a line the tool can save.
2. **Lines in 3D**: an immediate way to draw a line, a box, an axis. Nothing in Rain draws lines today.
3. **Picking**: a ray from the mouse against the bounds of nodes.
4. **A panel in the game** that shows the picked node's fields. The GUI nodes can draw it. Its rows come and go, which is the run-time rows item of section 3.
5. **Pause and time scale**, so that a thing can be picked while the world stands still.
6. **Values worth tuning as data.** Today they are `def` in code (`rockCount`, `cameraStiffness`). A tweak can only be saved for a value the resource holds, so the game's tunables move into its resource.

## 6. Decided on 2026-12-30

- **Rocks are entities, moved on the CPU by `all` loops.** Game play needs it: a rock that breaks into smaller ones, a rock with points of interest on it. They are still drawn as instances from one buffer.
- **Effects stay on the GPU, in compute only, and are never entities** (Philip, 2026-12-30): the smoke trail, the dust field, the impact smoke, the rock debris and the like. They are only seen; nothing in the game asks about one of them. What becomes an entity is what the game plays with: rocks, and the shots as far as they hit things (phase E).
- **Rendering is planned for speed from the start**, with the traditional means: instancing, culling in compute, indirect draws. No mesh shaders or other advanced mesh pipeline for now. That comes later.
- **Both ends get work**: what the CPU submits each frame, and what compute does with it.
- **The game is the proof for two theories at once**: fast drawing of many entities, and editing a running game. Neither may be lost sight of for the other.
- **The far target for editing**: in an editor build of the game, pick an entity, move it with a gizmo, and press save, which writes the change back to the configuration file. The gizmo and the picking do not exist in a normal build.
- **The mid-term target**: pause the game, select a rock, and change a property of it that means nothing to save (its color). A rock's place is generated, so there is nothing to write back for it. The save path is proven on a thing that has a place in a resource (the ship, a station, a light).
- **A perfect re-creation of the original is not the aim** (Philip, 2026-12-30). Many changes follow. The aim is to flesh out Rain with the features that belong there and to give the game a foundation for what is added later.
- **Resources in Rain: draw from generic modules** (Philip, 2026-12-30; `ez guide genericModule -text`). `module Meshes = Resources<Mesh>` gives one module, with its own globals and its own entity and aspect storage, for each type. Not applied yet. Where it fits first: the meshes, textures and batches that `main` and `run` create and hand down through sixteen parameters today.
- **Small steps, each one Philip can run and check.** Blockers in the language are expected and are worked through as they come.
- The work continues in a new session about Asteroids itself.

## 7. The rendering path, as planned

What happens today: every rock is uploaded and drawn every frame. Nothing is culled. The draw is instanced (`SDL.drawGPUIndexedPrimitives` with a count), not indirect. The compute shader `RockField` only tidies scale and angles.

The target, one stage at a time:

1. **Submit** (CPU). An `all` loop writes one small instance per rock into a mapped transfer buffer: place, scale, rotation, and a word of flags or color. One upload a frame.
	- Measured: the `all` loop over 2048 entities costs the same as today's loop over a `Block` (below).
	- Later, if the upload shows in a profile: send only the rocks that changed, or send motion and let compute integrate between two CPU updates. Not before it is measured.
2. **Cull** (compute). A compute pass reads the instances and the six planes of the camera, tests a bounding sphere each, and writes the visible ones to a second buffer, packed, with their count.
	- Probed: a counter shared by the work items (an atomic add in a storage buffer) cannot be written in an Ez shader yet (below, with a draft of the feature). Until it can, the fallback is to mark a culled instance (scale 0) and let the vertex stage throw it away, which saves the pixels and not the vertices.
3. **Draw** (indirect). The count goes into an indirect buffer that the draw reads, so the CPU never learns it and never waits for it. `SDL_DrawGPUIndexedPrimitivesIndirect` is not wrapped in the SDL library yet; `gpu_bufferusage_indirect` is.
4. **Later, in this order when needed**: level of detail picked in the same compute pass (one indirect draw per level), sorting front to back, shadows.

In Rain this is one type that owns the three buffers and the two pipelines, with the game giving the instance struct and the shaders. That is 4.1 and 4.2 of this plan grown by one stage.

### Measured and probed on 2026-12-30

**The `all` loop costs nothing over the `Block` loop.** A program outside the repository ran the game's rock loop (move, wrap, rotate, write the instance) for 2048 rocks, 2000 frames, three ways. Microseconds a frame, on Philip's Windows machine:

| | plain build | `-fast` |
|---|---|---|
| `Block<RockMotion>`, as the game does today | 420 to 465 | 110 to 114 |
| Entities, one aspect (`all rock Motion`) | 427 to 476 | 111 to 115 |
| Entities, two aspects joined (`all rock Motion, spin Spin`) | 422 | 118 to 120 |

- So 7.1 stands as planned, and phase C is not a risk for speed. The loop is a tenth to a half of a millisecond either way; most of it is the arithmetic (a quaternion and three `atan`/`asin` a rock), not how the rocks are stored.
- Not measured: entities of several types in one loop, entities that come and go while it runs, and the upload itself.
- Seen in passing: the plain build is slower than `-debug` here (about 465 against 270). Not looked into.
- The program that measured this was not kept. The loop is `flightLoop`'s own, so it is quick to write again.

**A shader written in Ez has no shared counter.** A stage reaches a buffer only through `get` and `set` of a whole record (`Shaders.md`, "Buffers and textures"), and nothing in the compiler writes an atomic operation. Two work items that both add to a count would lose adds. So the packed cull of 7.2 needs a small language and library feature first. A draft of the rule, to be agreed before any compiler work:

```ez
var drawn GPU.Counters                          # A buffer of `UInt32`.

func comp(index GPU.WorkIndex)
{
	...
	if visible {
		var slot = drawn.add(1, 1)              # Adds 1 to counter 1, and gives what it held before.
		visibleRocks.set(Int32::slot, rock)
	}
}
```

- `GPU.Counters` is a buffer of `UInt32`. `add(index, amount)` adds and gives the value from before the add, and is safe when many work items do it at once. `get` and `set` are as on a buffer. Only a compute stage calls `add`.
- In the program it is a plain add on memory, as `Buffer<T>.get` is a plain read.
- In the shader it is `atomicAdd` on a member of a storage block. Checked on 2026-12-30: `glslangValidator` turns a compute stage with `atomicAdd` on such a member into SPIR-V, which is all Rain loads today. Not checked: running it, and Direct3D 12 or Metal, which Rain does not use yet.
- **One feature serves 7.2 and 7.3**: the five numbers an indirect draw reads are a `Counters` buffer, and counter 1 is its instance count. The cull pass counts straight into the draw, and the CPU sets it back to 0 each frame with the upload.
- **Built 2026-12-30, the draw half:** `Rain.Graphics.IndirectDraw` keeps the five numbers on the GPU, and the rocks are drawn through it with a count the CPU writes each frame (`rockDraw` in `Game.z`). `IndirectDraw(true)` makes the buffer one a compute stage may write, which the cull will use.
- **Built 2026-12-30, the cull half (Philip said yes to the rule):** `GPU.Counters` is in the library and the compiler (`Shaders.md`, "Compute stages"). `Shaders.RockField` tidies each rock, tests it against the view (a ball in clip space, with the margins `rockReach` and `rockAcross` of `Game.z`) and packs the ones in view into `rockVisible`, counting them into `rockDraw`. The CPU never learns the count. Checked by shrinking the test on purpose: the rocks near the edges went. Not built: the count on screen that phase D names (it needs a read back), near and far planes, levels of detail.
- **Rocks come and go (2026-12-30, Philip):** a rock hit five times is freed (`Rocks.destroy`), `Rocks.count` is 1024 and is how many `scatter` adds, and Enter adds that many again. `Rocks.alive` counts them, and `fitRocks` in `Game.z` doubles the room of the two GPU buffers when needed. The laser test against every rock is left as it is: Box3D will take it over.
- **Depth is 32 bits** (`depthFormatOf3D` in Rain). With 16 bits, near 0.1 and far 500, one step of depth at a distance of 100 was about 1.5 units, which is the flicker Philip saw from the middle distance on. Not done: reversed depth, which would be better still.
- **`Rain.Physics` on Box3D (2026-12-30, first step).** `Physics.open`, `Body3D`, `boxBody`, `update` with a fixed step of 1/60 and bodies placed between their last two steps, `castRay`, `push`. In the game: a block of 125 crates ahead of the ship (`Game/Crates.z`), no gravity, and a shot is a ray cast against them beside the old test against the rocks; the nearer of the two ends the shot. Rocks and crates do not meet yet. The ship has a box (`Player.Hull`, a `Kind.driven` body that follows the flight and shoves crates; nothing pushes back on the ship yet, and Philip wants it a box, not a ball). The crates stay as a feature for now (Philip). Rocks are ball bodies (`Rock` is a `Physics.Body3D`): they knock into each other, the crates and the ship, a shot is one thick ray cast against every body and pushes what it meets, and `Rocks.wrapAround` moves a rock that left the field (`jumpBy`). 8192 rocks held 120 frames a second. The ship is a normal moving body (Philip): `Player.Hull` is a `Physics.Driven3D`, whose `Drive` aspect holds the force and torque its engines give before every step; `Player.steer` sets them from the controls and `Player.follow` takes the ship's place for the camera after `Physics.update`. Weights: ship about 1, crate about 3, rock 5 for each unit of room (radius 6 is 4500). A shot changes a body's speed by between `shotFelt` and `shotKick`. No rock is placed within 40 of the ship. Philip's direction for the game: a bubble shield that takes a hit or three, a big rock without it is near certain death, a burst button with a cooldown that drops the shield (same power source); more things to come (satellites, enemy ships, rocks that break into chunks, later active ragdolls). Next: shots as entities, a rock that breaks into smaller ones, the rest of the game's loop on the fixed step. Interpolation kept from the Physics example: the `Body` aspect holds the last two states; an aspect to opt in for things that are not bodies is an idea, not built.
- Until it exists, the fallback of 7.2 (scale 0 for a culled rock) works with what is there, and so does an indirect draw with a count the CPU writes.

## 7c. Kinds, levels of detail and breaking (2026-12-31, Philip)

One rock model for now; Philip is getting more, with several materials, and levels of detail read from one file by the names of its objects. The long-term aim, outside this project: a mesh pipeline beside the vertex pipeline, whose meshlet building also makes the lower levels from a detailed mesh. Until the models are there, color stands in for both.

- **Kinds** (`Rocks.kinds`, 3): `Boulder.kind`, sent as `rotation.w` of the instance, colors a rock red, green or blue (`kindTint` in the `Ship` shader). Each kind is to become a model and a material.
- **Levels of detail are sorted in compute.** `RockField` puts a rock in view into the list of its level, by its size as a part of its distance (`Rocks.levelNear`, `levelFar`). `rockVisible` holds the three lists one after the other, `rockRoom` records each, and `rockDraw` is an `IndirectDraw` of three draws whose counts the stage adds to (count `level * 5 + 1`). The game draws each level on its own, with where its list starts and how strongly the kind colors it (`Rocks.levelTint`: a hint near, plain far). Each draw binds the same model today; a model for each level goes there.
- **Breaking** (`Rocks.shatter`): a rock that took its shots (`Rocks.toughness`, one to five by size) ends, and two to four of its kind take its place and part, together about as much rock. A piece under `chunkSmallest` is not made. New rocks go through `fitRocks` in the frame they appear.
- **Spawn points** (Philip): the rule that no rock is placed near the ship (`Rocks.clearing`) is to hold for every spawn and respawn point, which are probably also kept clear by a shield collider.
- **To watch:** adding rocks in bulk gives a small hitch, which Philip puts down to physics. Breaking adds a few at a time, to see that small numbers are free of it.

## 7d. The game Philip described on 2026-12-31, and its steps

The player is an asteroid miner: rocks are shot apart for the gems inside. Pirates, ships like the player's, race for the same gems and shoot at the player who comes close. Later: a bubble shield, a burst on the same power, the camera on a locked target with a highlight.

1. **Twin guns** (done): left and right in turn, 12 shots a second, ready one shot's time after the last (`Laser.z`).
2. **Weak points** (done): a rock of `Rocks.weakFrom` (8.5) or more takes 24, and has two or three plates where a shot counts 8; elsewhere 1. A plate is a way from the rock's middle kept in `Boulder`; a hit counts when it is within `weakReach` of it as an angle, so no shape of the physics world is behind it. Drawn as glowing slabs (mode 4 of the `Ship` shader: unlit, with fog) up to `weakSeen` away. They stand in for cracks. Open: the three ways sit in every `Boulder`, where an aspect only the large rocks have would be the opt-in way; it needs a rock type of its own.
3. **Physics layers and spawn points** (done): `Rain.Physics.Layers(own, meets)` on a body, a bit to a layer, and two bodies collide when each meets a layer the other is in; `castRay` takes the layers it meets. The game's layers are in `Spawns.z`: rocks in one, a shield in another that only rocks run into, the rest in the common one. A `Spawns.Point` is a fixed ball of 40 in the shield layer with a green cube at its middle; `Rocks.mayBeAt` keeps new rocks out of every point's shield and away from the ship. Measured: a rock of 3 sent at the point at 25 a second stopped 43 away; the ship and its shots pass. Open: a rock that wraps around to the far side of the field can land inside a shield, and the world then moves it out slowly. Nothing respawns yet, since nothing dies.
4. **Gems** (done): `Gems.inside` gives one new rock in four some (1 to 6 by size, in `Boulder.gems`), and `Rocks.shatter` lets them out; the pieces hold none. A `Gems.Gem` is a `Movable3D`, not a body: it drifts and slows, and nothing stops it. What has a `Gems.Miner` (the ship's `Hull`) draws the gems within 16 to it and takes the ones within 2.5; the player's count is in the title of the window until there is text on the screen. Drawn as glowing cubes, one draw each. Nearness was simpler than a trigger of the physics world, which `Rain.Physics` does not have yet (Box3D has sensor shapes and their events). Open: a gem nobody takes stays for good, and each is a draw of its own.
5. **Target rock** (done): `Rocks.Target` is an aspect with a weak reference to a rock. The player's `Hull` locks onto the rock most nearly ahead (`Rocks.ahead`, four times a second) and nothing uses it yet; a pirate locks onto the nearest rock worth breaking (`Rocks.nearest`).
6. **Pirates** (done, first cut; `Pirates.z`): three, each from a spawn point of its own 170 from the player's. A pirate flies the player's ship in red, as a body steered by forces. Its goal is the player within 70, else a gem within 80, else its rock: it holds 30 off the rock, turns its nose to it (following a goal that moves across its view) and fires 4 shots a second when its nose is on it. Its shots are a pool of their own, drawn red; a shot knows the ship that fired it and passes that one only. In 30 seconds the three fired about 200 shots, broke rocks from 1024 to about 1170 and took gems. Open: a pirate cannot be hurt, and neither can the player, a shot only shoves a ship (hard: 5 a second each hit); it does not steer round rocks; its engines push any way, where the player's push ahead; pieces hold no gems, so it often breaks rocks for nothing; one hit of each pool is handled in a frame.

7. **Death and coming back** (2026-12-31, done): a pirate takes 10 shots (`Pirates.strength`), bursts, lets out the gems it held, and a new one comes after 25 seconds (a `Pirates.Return` entity is the wait). A pirate the player shot goes for the player for 20 seconds, however far. The player's ship takes 10 (`Player.strength`): it is out of the world for 5 seconds (`Body3D.setActive`), the camera stays, and it comes back whole at a spawn point. Six spawn points (`Spawns.scatter`), one where the player starts and the rest at random at least 150 apart, come round with the field as the rocks and the pirates do. What comes back takes any point with no ship at it (`Spawns.random`). The kick of a shot on a ship stays as it is (Philip). Open: no health is shown, a pirate's shot hurts another pirate, and nothing heals.

8. **After Philip's second play** (2026-12-31, done): rocks take twice the shots (2 to 10, and 48 for one with weak points, where a shot on a plate counts 16, so three plate shots still break it). The ship has one damage from 0 to 1 (`Flight.damage`): a pirate's shot adds `Player.shotDamage` (0.1), a rock that meets it faster than 3 adds 0.035 for each unit a second above, 0.75 at most (`Player.knockDamage`, from `Physics.knocks`). Eight pirates and twelve spawn points, where there were three and six: the field is a cube 800 across and the fog is whole at 400 from the camera, so about half the field is never seen, and three pirates in it were rarely met. The plates of the weak points were drawn skewed by a fault in `Mat4(position, basis, scale Vec3)` of `Ez.Library`, which is put right; they are smaller now.

9. **Balance and guns** (2026-12-31, done): a rock takes four times what it did (8 to 40 by size) and the player fires 8 shots a second, where it was 12. A weak point is destroyed by 5 shots and is gone then; the rock breaks when its last one is, and takes 400 anywhere else. The guns are 0.5 from the middle, where they were 0.9, and `G` (gamepad Y) switches between both in turn and the middle one alone, at the same rate.

10. **Tweaks after the third play** (2026-12-31, done): a shot nudges a rock (`Crates.shotFelt` 0.06, was 0.4). A weak point takes 3 shots and counts a little wider. A pirate that goes for the player flies round it at 14, its nose on the player, and turns back every 4 seconds. Rocks are 0.5 to 40 (`Rocks.randomSize`: most small, about one in nine above 20), and the most a rock turns falls with its size above 3. A new rock keeps its whole size clear of the ship. Philip on the fire points: nodes for each type of ship are the right fit, and a set number of mounts switched by flags is enough; a way to switch a mount's place off (a place that is not worked out when nothing changed) is a later concern. There is none today: `updatePlaces()` works out every node with both places each frame.

11. **Sizes by the noise, weak points by size, effects** (2026-12-31, done): the size of a scattered rock comes from the noise of the field (`Rocks.sizeAt`): up to 6 where the field is thin, up to 40 only in the heart of a clump. Of 1024 rocks about 55 are 8.5 or more and about 4 are 20 or more (counted in three runs). The most a large rock turns falls with the root of its size, and few turn that much. A rock of 20 or more has three weak points, one of 8.5 or more two, and six in ten of the rocks from 2.5 up have one, which breaks the rock when it is destroyed. Six rocks in ten hold gems. The smoke of a shot that lands is 2.5 times the size, and the pieces of a rock that breaks grow with the rock, up to three times. A weak point that is destroyed leaves yellow sparks that leave the way it faced (`Rocks.takePlate`, a pool of their own with `Shaders.RockDust`, which leans its pieces a way now). One plate a frame is shown.

12. **Sizes up, small rocks weaker** (2026-12-31, done): every size is 1.75 times what it was (0.9 to 70, weak points from 4.5, two from 15, three from 35). A rock without weak points takes 1.2 shots for each unit of its size and at least 3, so 3 for the smallest and 18 just under 15.
13. **Targeting and the target camera** (2026-12-31, done; Philip's reference is his Godot project, `D:\Projects\JetLeague`, `Camera/CameraRig.gd` and `Ball/ObjectOutline.gdshader`, which is read and never changed):
	- `Player.Lock`, an aspect of the ship: what it aims at and what it is locked onto, each a rock or a pirate. While the target button is held (`Y`, key `T`) `Player.aim` picks what the nose points at: what a thick ray from the nose meets within 300, else the pirate within 10 degrees of the nose, else the rock whose nearest point is within 8 degrees (`Rocks.nearLine`, which counts the size of the rock). Letting go locks onto it. While locked, a press shorter than a quarter second lets go of the lock, and so does aiming at what it is locked onto.
	- Two cameras are worked out every frame in `Player.follow` and blended by `Flight.lockBlend`, which moves at 5 a second: the flight camera as before, and the target camera, which sits on the line from the target through the ship, 7.5 behind the ship and 2.2 above, and looks along the line. The place, the way it looks and its up are each blended. As in the reference, the target's place is followed smoothly, and the camera goes on about the last place when the lock is gone.
	- The outline (`drawOutline`, mode 5 of `Shaders.Ship`): the model again with each point moved out from the middle of the model by 3 pixels on screen, in one color, at the depth of a point just behind the thing. The reference culls the faces at the front where this sets the depth, which needs no second pipeline; it moves along the way from the middle and not the normal, since the ship has hard edges that would part. White while aiming, orange when locked.
	- The gun switch is on the right bumper (key `G`).
	- Open: the target camera does not tilt to keep a target in view that is very near or very large, as the reference does for a ball overhead; nothing is locked onto again when a locked rock breaks; the outline of a thing the camera is inside is not drawn; controls are the ship's own whichever camera shows.

14. **After the first play with targeting** (2026-12-31, done): while the ship is locked and not steered for 0.3 seconds its nose comes round to the target by itself, at no more than 2.5 (`Player.homeGain`, `homeMost`); Philip found the lock hard to fly without it. The ship turns at 7.5, was 6. A pirate has one gun in the middle and fires 4 a second, half the player's rate, as before. The pieces of a rock that breaks start touching and not inside each other (`Rocks.chunkWay`). They were never kept from meeting: there are no exemptions in the world. Box3D pushes two bodies that are inside each other apart at no more than 3 a second (`contactSpeed` of the world), which looked as if they did not meet.

### Fire points: how they are built now, and the choices (for Philip)

Built ('Guns.z'): a ship has a `Guns` aspect at its root (rate, mode, trigger, which mount fires this frame) and a node for each mount, `var me.left as Guns.Mount { }`. `Mount` is a trait with a `WorldPlace3D`, a `LocalPlace3D` and a `Muzzle` aspect (its slot, its flash). `Rain.updatePlaces()` places the mounts from the ship. One loop decides for every ship (`all guns Guns`), one fires (`all muzzle Muzzle, place WorldPlace3D, up guns Guns`), one draws the flashes. The player's `Hull` has three mounts and a pirate two; nothing else differs.

What this shape gives: a mount is a row, so "this gun is knocked out" is a field of `Muzzle` and costs no branch in the ship; a ship of another kind declares other mounts and the loops do not change; what shows at a mount is drawn from its own place.

Limits met:
- **The mounts are written out in each ship type** (`Hull` and `Pirate` each list theirs and place them in `init`). A trait can give a type nodes, so `trait Armed` with the mounts in it would say it once, but then every armed ship has the same mounts.
- **A node is fixed when the type is written.** A ship cannot gain a mount while it runs: an upgrade can only turn on one that was declared. For "ship has guns B" that is enough; for mounts read from a model file it is not.
- **A mount cannot be handed around**: a node is not a value and is not converted to its trait, so "the next mount" is a slot number that the loop compares, where one would like `guns.next()` to give the mount.

The other way: mounts as entities of their own (`entity Mount Placeable3D` with a weak reference to its ship), made by the ship or read from a file. Any number, changed while it runs, and a mount can be passed. It costs a weak reference checked each frame in place of `up`, and the mounts are no longer part of the ship's own rows, so freeing a ship must free them. That is what a `Rain.Prefab` read from a file would build, and it is where loaded ships point.

Suggested: keep nodes for what a ship type always has, and add the entity form when ships are loaded from files; both can feed the same `Muzzle` loops, since those ask only for the aspects.

## 7a. Physics and how many rocks (2026-12-30)

Measured on Philip's machine (16 cores), steering in a circle. Set aside by Philip for now: the game will not need this many rocks, the point was to find the boundary.

- **Before the rocks were bodies** they only drifted, in a `by *` loop, and Philip ran three to five times the count he can now without a dip.
- **As bodies:** 32768 rocks hold 120 frames a second (8.3 ms) since the world is stepped on 8 threads and the bodies are read and placed `by *`; on one thread a step took 18 ms and frames were 70 to 90 ms. Philip found 16 to 32 threads help further on this machine; the default stays 8 (`mostWorkers` in `Physics.z`). 65536 rocks: 36 to 41 ms, since that many fill the field and tens of thousands touch at once. Half the sub-steps changed little.
- **The Box3D library is a release build** (`-O3 -DNDEBUG`, validation off, SSE2; `Ez-Deps/Box3D/build-gcc`). One thing not tried: its CMake file gives the 8-wide solver file (`wide8.c`) AVX2 only for MSVC, so the MinGW build likely solves 4 wide. A build with `-mavx2` for that file may speed up the solve part, which was about 60% of a step.
- **A step that takes longer than the time it covers feeds itself**: a longer frame asks for more steps. `Physics.update` takes at most four in a frame.
- **Ideas for far rocks (Philip), none built:**
	- Only the rocks near the ship, the crates and the shots are bodies; the far ones are not simulated, with a blend between the two states.
	- Far rocks moved by a coarse fluid grid: each rock adds to the "pressure" of its cell and follows the flow, so they push apart where it is dense and never really collide.
	- A facade: clusters drawn in the dense spots of the noise so the field looks vast, while the real instances are few and close.
- **A debug graph (Philip): the first debug tool.** Frame time as lines for drawing and physics, on screen. Not node editing. Noted in `TODO.md` too.

- **What a rock that wraps costs** (read in the Box3D source, 2026-12-31, not measured): `jumpBy` is `b3Body_SetTransform`, which sets the place, works out the shape's box again and, when that left its padded box, moves its entry in the tree of the broad phase and marks it for the next search for pairs. Nothing is made or freed, and the old contacts end at the next step as they would for any two bodies that part. So it is what a fast body costs each step, once, and only for the rocks that cross an edge: about `rocks * speed / 800` a second for each axis the camera moves along. To measure when the far rocks are taken up: frame time flying fast against standing still.

## 7b. Resources as generic modules: tried on 2026-12-30, and what stops it

The form Philip pointed at, for model files:

```ez
# In Rain.Assets:
module Resources<T> { ... func get(context Context, path Text) ref T ... }   # One table of loaded files for a type.
module Meshes = Resources<MeshFile>

# In a program, anywhere:
ref rock = Assets.Meshes.get(context, "Media/Models/Rock.gltf")              # Loaded once, kept by Assets.
```

- **The generic module works.** A probe outside the repository made two tables from one module, loaded each path once and gave the same object for the same path. `T(context, path)` in the body needs no constraint: the body is checked for each argument.
- **It is refused in Rain, by `@needs(Context)`** (`ez guide needs -text`). The table is a variable of a library module that holds GPU buffers, and no variable of type `Context` is known to that module, so nothing says the table is destroyed before the context. The error says what the rule wants: "a module that knows no such variable cannot keep one: give the program a type to hold instead".
- Ways on, for Philip to choose:
	1. **Rain holds the context.** One `Rain.context` (or a table of windows) as a variable of Rain, declared before the tables. `Rain.open("Asteroids", 1280, 720)` in place of `var context = Context(...)`. Then the tables are allowed, and `context` also stops being the first parameter of nearly everything: `Assets.Meshes.get("Rock.gltf")`. The largest change, and the one that fits "resource management in Rain itself". A program with two windows needs an answer.
	2. **The program holds a table type.** `var meshes = Assets.Table<MeshFile>(context)` after its context: a generic type and not a generic module. Allowed today, but it is handed around again, which is what the tables were to end.
	3. **The generic module is made in the program**, beside its context: not possible today, since the variable of the made module still belongs to Rain.
- **Decided (Philip, 2026-12-30): way 1, for now.** If a program ever needs several contexts, it is thought over again, and then something around relaxing the rule is probably best.
- **Built, first step:** `Rain.open(name, w, h, flags)` makes `Rain.context`, and `Assets.Meshes.get(path)` loads a model file once on it. The game uses both. The other examples still make their own `Context`, which keeps working.
	- The table is a chain of entries and not a `List<Entry>`. A list of a type of the made module is written into the module of `List`, so `Ez`, and through it Rain, counts as using the table's module, and `@needs` then cannot tell that the table goes first. This is the item of `TODO.md` about where a specialized generic type is emitted. A comment in `Rain/Assets.z` marks it.
- **Still to do for way 1:** `context` as a parameter throughout Rain and its examples (`RenderPipe(context, ...)`, `RenderStep(context)`, `Camera3D(context, ...)`, `InstanceBatch`, ...), which can now go, a step of its own that touches every example. The generated halves of the GUI examples and the tool that writes them name `context` too, so the tool changes with it.
- **Built, second step:** `Resources<T>` is in `Rain-Resource.z`, so a table needs nothing of Assimp. `Texture.Files.get(path)` is the table of textures (`.gpu` is the texture), and the game's two textures come from it.
- **Tried and set aside: no `context` parameter anywhere** (2026-12-30). A script took the `context` and `device` parameters out of Rain, the game and every example (32 files); 12 of 16 programs passed the check at once. It stops at **Fleet and Planets**: their `var pipe RenderPipe` and meshes are variables of the program, and `@needs` refuses them once the context is Rain's. The reason is the exit order: Rain's `updatePlaces()` has `all` loops that visit the nodes of the program, so Rain counts as using the program, the two modules use each other, and nothing says which is destroyed first. With the program's own `var context Context` before them, as today, they are fine.
	- So "Rain holds the context" works for a program that keeps its GPU resources in locals or in Rain's tables (the game), and not for one that keeps them in variables of its module and whose nodes Rain loops over.
	- Ways on: an `all` loop over a host does not count as using its module for the exit order (a rule of `Construction.md`, "Order at program end"); or `@needs` is relaxed, which Philip already named as the likely end; or every example moves its resources into Rain's tables or into locals.
	- The work is kept as a stash of the repository ("context-parameter sweep, not finished"), to pick up or drop. Until then both forms live side by side: `Rain.open` with the tables, and `Context` as a parameter.
- **Solved in the language (Philip, 2026-12-30): `@needs` orders the end of the program, and checks nothing.** A variable whose type needs another is finalized before every variable of that type, in whichever modules the two are (`Construction.md`, "Order at program end": rounds, live entities first). So what stopped Fleet and Planets is gone, and so is the reason to push a program into tables or locals.
	- **Rain now:** `Rain.open(name, w, h, flags)` and `Rain.context`. Nothing of Rain takes a `context` or a `device` as a parameter. A program keeps a resource where it reads best, a variable of its module included. The tables (`Assets.Meshes`, `Texture.Files`) are for loading a file once, and their store is a plain `List<Entry>`.
	- The game, the example it came from and every other example are on it; all build, and end with exit code 0 on close and on Escape.
	- **To close before this work is done (Philip): two holes, in `TODO.md`.** No longer caught, since nothing is checked: a variable of a module made from a local `Context`, and a type whose field of the needed type is declared after the field that needs it.
- **Rain is split (Philip, 2026-12-30):** `Rain` is the platform, and what draws is `Rain.Graphics` (`Rain/Graphics-*.z`), named with `using Rain.Graphics`. `Buffer`, `Transfer`, `Sampler` and `Texture` each in a file of their own, the pipes in `Graphics-Pipes.z`. One `Texture` type (`Texture(path)`, `Texture(info)`) with `Textures.get(path)` as its table; `Graphics.GPU` and `Graphics.Shaders`. Still outside it, for his next look: `Font`, `GUI`, `Model`, `Assets` (its `Meshes` table), the nodes and places of `Rain-Space2D.z` and `Rain-Space3D.z`, and `Context.update()`, which names `Graphics.Camera3D`.
- **Refactor of 2026-12-30, after Philip's review** (16 items; done unless said):
	- Names: `Mesh2D`, `Mesh3D`, `Buffer`, `Transfer`, `Sampler`, `Texture`, `GraphicsPipeline` (the raw one inside `RenderPipe`), `Font.Atlas`. `Font`, `GUI`, `Model` are modules of `Rain.Graphics`; `Camera3D` and the spaces are Rain's; `Rain.Assets` is gone (`Mesh3D(path)`, `Meshes.get(path)`). `Audio.z` and `Physics.z` are empty on purpose: Philip wants the Box3D code of the Physics example moved into `Rain.Physics`, and audio prototyped soon.
	- Rain is one package for now (Philip): `Rain/Graphics.ini` names SDL3_image and Assimp, and a program names neither. The driver reads `RuntimeFiles` from every module for that.
	- `RenderPipe(shader, VertexLayout.standard3D)`: Rain knows the shader folder (`Graphics.shaderFolder`), and `VertexLayout` is an enum Rain extends by hand. The forms that take GLSL file names were left in (Philip: keep unless they cost upkeep).
	- `Material(shader, layout)`, `add(texture)`, `begin(step, clearColor, clearDepth)` gives the pass with pipe and textures bound. The game keeps what it draws with in variables of its module; `main`, `run` and `flightLoop` no longer hand 13 values down. `Buffer` faults with its own message, so the game has no `!? fatal`.
	- **The vertex layout comes from the shader** (step 1 built 2026-12-30). The compiler gives every shader module `vertexInputCount()`, `vertexInput(index)` and `vertexSize()` (`Specification/Shaders.md`, "The shader as a value"). `RenderPipe(shader)` is a 3D pipe and `RenderPipe.flat(shader)` a 2D one, both laid out from that; `Material(shader)`. `VertexLayout`, `MeshVertex2D`, `MeshVertex3D` and the pipe made from GLSL file names are gone: the presets fill `Shaders.VertColor.Vertex` (float colors now) and the square `Shaders.Sprite.Vertex`. A mesh keeps the size of its vertex and `mesh.bindTo(pass)` faults when the pass's shader takes another size. `StandardVertex3D` is still Rain's own struct for model files, and must match the `Vertex` of the shader that draws them (`Shaders.Ship.Vertex`) field for field: only the size is checked.
	- **Step 2: a mesh is made for a shader, matched by name** (built 2026-12-30; Philip chose this over `Mesh3D<Vertex>` for now). A shader also gives `vertexInputName(index)` and `vertexLayout()`, a hash of its inputs. `Meshes.get(path, shader)` and `Mesh3D(path, shader)` read a model file into the vertices that shader takes, each input by its name (`position`, `normal`, `tangent`, `uv`, `color`); `Mesh3D(shader, vertices, count, indices, indexCount)` is a mesh from code. `StandardVertex3D` is gone. A mesh keeps the hash of the shader it was made for and `bindTo(pass)` compares it with the pass's: one number, and a fault that says what the mesh has. Why not generic meshes: a generic aspect is not possible yet (`MeshInstance3D`), a generic body cannot reach the fields of `Vertex`, and a shader is handed over as a value, so no type links `Shaders.Ship` to `Shaders.Ship.Vertex` and a pipe could not be typed without writing the pair by hand. Philip sees a path to `Mesh3D<Vertex>` later with more generic options for `RenderPipe` (TODO.md, "Modules and builds"). The names also serve an editor: it can show what a shader takes.
	- **`RGBA`** (built 2026-12-30; Philip chose the names: `Color` stays the HDR type, `RGBA` is four bytes). In `Ez.Math`, with `RGBA(color)` and `Color(rgba)`. The struct `vert` takes may hold one, and nothing else in a shader may; `vertexInput` reports it as `GPU.NumberKind.byteUnit` and Rain hands it to the GPU as four normalized bytes. `Shaders.VertColor.Vertex` holds one, so a preset vertex is 16 bytes again, and a model file fills a `color` input of either kind.
	- **`buffer.write(data, size)` and `buffer.clear()`** (built): the transfer, copy pass and submit that were written out in `Mesh2D`, twice in `Mesh3D`, in the game's `Dust` and in `Trail.clear`. A mesh no longer fails, so nothing writes `!?` after one. `InstanceBatch.upload` keeps its own transfer: it writes every frame, in the copy pass of the step.
- **Built before the choice, and used by it:** the Assimp import is out of the game and in Rain as `Assets.MeshFile(context, path)`, a `MeshResource3D` made from a model file. `Rain/Assets.ini` gives the module its include path, so only a program that names `Rain.Assets` is built with Assimp.

## 8. The editing path, as planned

1. **Pause and time scale.** Nothing can be picked while it flies away.
2. **Lines in 3D** in Rain: a line, a box, a circle, an axis. The first thing drawn with them is the bounds of the rocks, which also checks the culling by eye.
3. **Picking.** A ray from the mouse against bounding spheres, on the CPU, in an `all` loop. The result is a weak reference to the entity.
4. **The mid-term target.** A panel made of GUI nodes shows the picked rock and changes its color. This needs a color per instance (the flags word of 7.1) and nothing of the editing build yet: the panel is written by hand for one type.
5. **The editing build** (`PLAN_NODES.md` 8, step 4): the description of hosts as a table in the program, find and set by path. The hand-written panel of 4 becomes one that lists the fields of whatever is picked.
6. **A gizmo**: three axes drawn with the lines of 2, dragged with the mouse, on a thing whose place is in a resource.
7. **Save**: the changed value as a line of the resource, applied by the tool (`Rain set`), as the Model example's probe was meant to show.
8. **Only in an editor build.** A build switch leaves all of 1 to 7 out of the game. `[Defs]` and `#if` do that today; whether a module can be left out as a whole by configuration is to check.

Steps 1 to 4 need nothing new in the language as far as I know. Step 5 is the large one.

## 9. Phases

Each ends with something to run. The order inside a phase can change; the phases themselves build on each other.

| Phase | What | Philip checks |
|---|---|---|
| **Folder** (done 2026-12-30) | The game copied to its own project with this file as `PLAN.md` | Builds and runs from the new place; the example is untouched |
| **A. Batch** (done 2026-12-30) | The instance batch as a Rain type, `InstanceBatch<Item>`; the rocks still a `Block` | The game looks and runs as before |
| **B. Leftovers** (begun) | Done: the mesh import in Rain (`Assets.MeshFile`), the game's own depth resize gone. Open: `Camera3D`, a material, and how Rain holds resources (section 7b) | Same picture, less code in the game |
| **C. Rocks as entities** (done 2026-12-30) | `Game/Rocks.z`: a `Rock` is an entity with Rain's place, motion and size and the game's `Boulder`; `all` loops move them and fill the batch; a shot finds the rock it hits with an `all` loop that gives a weak reference to it | Same picture; shooting a rock five times still bursts it |
| **D. Cull and indirect** (done 2026-12-30, without the counter on screen) | The compute cull and the indirect draw | A counter of drawn rocks on screen that falls when turning away from the field |
| **E. Shots and hits** (begun) | Done another way: hits are ray casts of `Rain.Physics`, and rocks, crates and the ship's box are bodies. Open: the ship as a moving body steered by forces, the game's loop on the fixed step, shots as entities, a rock that breaks into smaller ones | Shooting a rock splits it |
| **F. Pause, lines, picking** | 8.1 to 8.3 | Pause, click a rock, see its bounds drawn |
| **G. The mid-term target** | 8.4 | Change the color of the picked rock |
| **H. The ship as nodes** | The ship as a host with nodes from a resource; the HUD with GUI nodes | The ship is built from `Ship.ini` |
| **I. Editing build, gizmo, save** | 8.5 to 8.8 | Move a node of the ship with the gizmo, save, restart, it is where it was put |

Particles (4.3) move into Rain in phase B or beside C; nothing waits on them.

## 10. Still open

1. ~~Where the game lives and its name.~~ Decided: `Ez.Projects/Asteroids`, for now.
2. **Is the instance a fixed struct of Rain or the game's own?** Built as the game's own (`InstanceBatch<RockInstance>`), with nothing required of it yet. Still open for the cull pass: a small required head (place and radius), so that Rain's cull pass can read any batch.
3. ~~Does phase A come before the folder?~~ The folder came first, since Philip named it and wants the example kept. Phase A happens here.
4. **What turns an editor build on**: a `[Defs]` value, a build mode of its own, or a second entry module that adds the tools to the same game.

## 11. For the session that continues

What a new session cannot know from the code alone.

**State.** The game has its folder and builds and runs from it. Phases A and C are done: the rocks are entities (`Game/Rocks.z`), moved and submitted by `all` loops and drawn through `InstanceBatch`. The frame rate in the game was not measured (the probe of section 7 stands in for it). Nothing else of this plan is built. Open in section 10: points 2 and 4, and Philip has not confirmed the phases. The two probes of section 7 are done and written there; the counter for the cull pass is a draft that Philip has not agreed to. All four questions of section 10 are open, and Philip has not seen the phases of section 9 before this file was written, so they are a proposal. Next: the rest of phase B (`Camera3D`, material), or D (cull and indirect, which waits on the counter of section 7 unless the fallback is taken).

**The game today.** `Ez.Projects/Asteroids`, built with `ez build Game` in that folder, from PowerShell (anything that builds C). Its window is not resizable. It needs `glslangValidator` for the shaders and Assimp from `Ez.Projects/libs`. A missing media file or shader now ends as `Unhandled fault: Problem: <what SDL says>`.

**What changed in Rain on 2026-12-30 that the game does not use yet.**

- `step.begin(pipe, ...)` gives a pipe with depth a depth texture of the size drawn to. The game still resizes its depth by hand in `flightLoop` (`depthWidth`, `pipe.resizeDepth`), which can go.
- `context.update()` after `Events.update()` fits every `Camera3D` of the window to a new size. `context.justResized()` is there for a program's own needs.
- `var step = RenderStep(context) !? return` (or a block): the step fails when there is nothing to draw to, as a minimized window.
- `Color` in `Ez.Math` with named values (`Color.sky`, `Color.red.mix(...)`), passed as a `Vec4` to a shader by `@autoCast`.
- `SDL.getError()` gives a `Text`; an error goes into the fault (`fault Problem("...: `SDL.getError()`")`), not into a log line. `ComputePipe` faults, it no longer fails.
- Rain is built with `Free = true` in `Rain.ini`: every function of the module is inside a free scope, so an `all` loop there may free.

**In the language since the game was ported.** `@flags` and `@mode` on an `enum` (a pooled or dead rock is a case for `@mode`), `!up` in an `all` loop, `step` points in a function, text literals in a row join into one, an `in` parameter takes a formatted text.

**Facts met that cost time.**

- A weak reference is checked once and stays checked only until a call that could clear it. Put the check last before the use, or pass the thing on as a parameter.
- `fatal` takes a literal only. A field has no value where it is declared: assign it in each `init`. `error` is a keyword, so a local is named `reason`.
- An owned call result cannot be the receiver of the next call; it takes a `var`.
- A shader uniform block follows std140: a `Num` after a `Vec4` breaks the layout check, so pad with `Vec4`.
- Two programs cannot share a folder, which is why each example has its own.

**How a visual change was checked here.** Start the program, resize or drive its window from PowerShell (`SetWindowPos`), capture it with `PrintWindow`, look at the picture, close it with `CloseMainWindow`. Stop only programs the session started, and never the `ez-isp` processes.

**Working rules Philip set** (also in the session memory): commit locally in steps and by path, Philip pushes; before compiler work on a new language feature, show the rule as a short draft; a change to the C runtime that costs at run time is told to him exactly; every new language word gets an `ez guide` term and `ez guide -check` passes; the full `ez suite` runs when the compiler, driver or a library changed, and not for Rain alone.

**Where the rest is.** Nodes: `PLAN_NODES.md` (section 8, step 4 is the editing build). GUI and the tool: `PLAN_EDITOR.md` (section 24 is rows made at run time). What to run on Linux: `LINUX_CHECK.md`. Language ideas that touch this work, in `TODO.md`: `use name = Value(...) { }` and the `step` block forms (a render pass is the model case), the short form for one function of a node.

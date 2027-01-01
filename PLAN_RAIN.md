# Rain: what comes after the first game loop

Written 2027-01-01, with Philip. The Asteroids game (`Ez.Projects/Asteroids/PLAN.md`) has reached the point where more gameplay waits on artwork and other real assets. This plan orders the engine work that follows. It is a plan of directions and first steps; each track gets its own section here as it is taken up.

## Where Rain stands

- **Drawing**: passes to the window, with depth, and since 2027-01-01 into a `RenderTarget` (colors, depth, or both), which a shader of a later pass reads. Meshes, instance buffers, compute stages that cull and sort, indirect draws, shaders written in Ez.
- **Impostors**: `Impostor` bakes a model from every side into an atlas, and Asteroids draws its far rocks from it, since 2027-01-01.
- **Sky**: `Sky` draws six pictures as a cube behind everything, since 2027-01-01, in Asteroids.
- **Light**: one sun and fog, from `SceneLight` of Rain, the same for every shader. Shadows from `SunShadows`, four maps fitted to the camera's view, in `Examples/Shadows` and in Asteroids.
- **Models**: `Mesh3D` from Assimp files. `Examples/Animation` reads bones and animation and prints them; nothing draws a skinned mesh.
- **Physics**: `Rain.Physics` on Box3D: boxes and balls, layers, rays, knocks. No joints, no height field, no mesh shapes, though Box3D has all three and the bindings name them.
- **GUI**: `Rain.Graphics.GUI` with `Examples/GUI/Menu`, `Title` and `Panels`, made by the editor tool.
- **Menu**: Asteroids has a title screen, a pause menu and health, gems and lock on screen since 2027-01-01, from `Rain.GUI`.
- **Sound**: `Rain.Audio` since 2027-01-01: WAV files, 32 voices with volume and pitch, sounds at a place of the world. No music, no other file format.

## Philip's long-term goals

1. Skinned monsters that are active ragdolls, to shoot at. Reference: `D:\Projects\FloppyFliers\addons\JerkRagdolls`.
2. Impostors for far asteroids, and clusters of them, made by an automatic step from the meshes.
3. A landscape, from his endless clipmap terrain: `D:\Projects\Godot\GD4_Shaders\WanderingClipmap`. Later wrapped round a sphere for small moons, with falling asteroids and other hazards on it.
4. Impostor surfaces, a port of `D:\Projects\JetLeague\addons\ImposterSurfaces`, as an extension of 2 and 3.

The reference projects are read and never changed.

## What the references need from Rain

Read 2027-01-01.

- **JerkRagdolls** (about 800 lines). Each bone is a physics body joined to its parent by a joint with a motor on three axes. Every physics step, a bone takes the rotation its animation wants relative to its parent, compares it with where the bodies are (looking one step ahead by its own spin), and sets the motor's target speed to `stiffness * error - damping * relative spin`. The ragdoll as a whole averages the spin of its bones and can pin that average toward a wanted spin (upright, facing a way), which is how it steers itself. The strength of every motor is one ratio, so a creature goes limp by turning it down.
	- Needs: skinned drawing, animation that gives a pose for each bone, bodies with capsule or hull shapes, and joints. Box3D's spherical joint has what the motor needs (`b3SphericalJoint_SetMotorVelocity`, `SetMaxMotorTorque`, cone and twist limits), so no joint has to be written.
- **WanderingClipmap** (about 900 lines, nearly all shader). Rings of a flat grid follow the camera. The vertex stage snaps each vertex to the grid of its ring, so the ground does not swim, and lifts it by a height map; the fragment stage takes color and normal from maps of the whole world. Grass and foliage are drawn the same way.
	- Needs: a mesh of rings, textures read in the vertex stage, and for physics a height field, which Box3D has (`b3CreateHeightFieldShape`).
- **ImposterSurfaces** (about 1600 lines). A bake step draws a thing from many ways, laid out by an octahedral mapping, into atlases of color, normal, depth and material, and widens the edges of each cell. The shader picks the three cells nearest the way it is seen from, blends them, and moves the lookup by the depth for parallax. It fades against the real mesh by distance with a dither.
	- Needs: drawing into textures from chosen cameras, reading those textures back to write files, and the shader. The same bake makes impostors of single rocks (whole sphere) and of surfaces (half sphere).

Three of the four goals need **passes that draw into textures**, and so do shadows. That is the one piece nearly everything waits on.

## The tracks

### A. Render targets, then shadows

1. **Built 2027-01-01.** `RenderStep` and `RenderPass` draw to a texture as they do to the window: a color target, a depth target, or both, of any size. A depth texture that a shader can read.
2. **Built 2027-01-01.** A shadow map for the sun: one pass from the sun's side with a depth-only pipeline, read in the mesh shader with a few taps. First in an example with a floor, boxes and a turning light (`Examples/Shadows`).
3. **Built 2027-01-01.** Cascades, so it holds across the 400 units the game sees: `SunShadows` (`Graphics-Shadows.z`). Up to four maps side by side in one texture of depth, each for a slice of the camera's view, ending at even steps of growth from the first end to the reach, as Bevy sets them. A cascade is a square as wide as its slice is from corner to corner, in whole units, and its middle moves in whole pixels of its map: the size as Bevy has it, the snap as both have it. `shadowPlace(sun, world, normal)` is the part a shader calls. Seen in the example: shadows from 2 to 180 units away with four maps of 2048, with no seam where two maps meet. Left open: nothing blends from one cascade to the next, so the sharpness steps there; the last cascade ends hard and does not fade; the caller draws everything into every cascade, since nothing is culled for the sun (A4); `above`, how far toward the sun a thing still throws its shadow into view, is a plain 100 units.
4. **Built 2027-01-01.** In Asteroids: the ships, the crates and the rocks throw shadows on each other, up to 400 units from the camera, from four maps of 2048 (`Game.z`; `Shaders.Shadow` draws into them, and `Shaders.Ship` reads them with nine taps). The rocks are not culled a second time for the sun yet: every rock is sent to each map in one draw, and the vertex stage throws away the ones outside it, which saves the pixels and not the vertices. That held 120 frames a second with 2048 rocks on Philip's machine; the second list, packed by a compute stage for each map, waits until a profile asks for it. Left open besides: smoke, dust and shots throw no shadow; a rock more than 300 units toward the sun from what is seen throws none; the look is Philip's to judge, since with light at 0.2 in the shadow many rocks are now dark.
5. **Built 2027-01-01.** Light and fog move out of each game's shader into something Rain gives, since every later shader (terrain, impostors, skinned meshes) wants the same light and the same shadow. `SceneLight` (`Graphics-Light.z`) is the sun, the light in its shadow and the fog, a uniform the program pushes each frame; a shader asks `sunLit(light, base, normal, reaching)` and `fogged(light, color, world)`, and `sunReaching(sun, shadowMap, world, normal)` for the shadow (`Graphics-Shadows.z`). Asteroids' `Ship` and `Specks` and the `Lit` of `Examples/Shadows` ask them, and the game's own `Environment.z` is gone. It needed the language to let a shader function take a texture as a parameter, which Philip agreed to (`Specification/Shaders.md`, "Buffers and textures"; tests `ShaderTextureParam` and `ShaderTextureLocal`). Left open: one sun and no other lights; a buffer cannot be handed to a function the same way yet; the shape of `SceneLight` is a first one, for Philip to look over.

#### What A1 and A2 built, and what they left open

- `RenderTarget(width, height)`, `RenderTarget.color(...)` and `RenderTarget.depth(...)` (`Graphics-Target.z`) own a `Texture.color` and a `Texture.depth`. `RenderPipe(shader, target)` makes a pipe for what the target has, so a target of depth alone gives a pipe that writes depth alone. `step.begin(target, clearColor, clearDepth)` aims the passes that follow at the target, and `step.begin(pipe, ...)` back at the window, in one frame. `target.bindDepthTo(pass, slot, sampler)` and `bindColorTo` hand a texture to a shader. `Sampler(filter, Sampler.Edge.clamp)` reads the last pixel past the edge.
- `Examples/Shadows`: a sun with an orthographic view of 40 units into a map of 2048 pixels, read with nine taps of the nearest pixel. The point is moved off its surface before the lookup: along the normal by three pixels of the map times the sine of the angle between normal and sun, and one pixel toward the sun. Godot and Bevy both move along the normal and along the light (`scene_forward_clustered.glsl`, `shadow_normal_bias` and `shadow_bias`; Bevy's defaults are 1.8 pixels and 0.02). With `1 - facing` in place of the sine, which is Godot's factor, the lit faces of the boxes had speckles under a nine-tap read.
- Checked by eye on Windows: the example, a color and depth target drawn into and shown on a box (a probe, not kept), and that `GUI/Model`, `GUI/Menu`, `Physics` and Asteroids draw as before. Not run on Linux.

Left open:

- **A step without the window.** `RenderStep()` acquires the swapchain and fails without one, so a tool that only bakes (D1) cannot make a step yet. Reading a target back into memory, to write a file, is also for D1 (`SDL_DownloadFromGPUTexture` is not bound).
- **One format each**: colors are RGBA of 8 bits, depth is 32 bits. No smaller levels, no multisampling, no second color target. The clear color is black.
- **A pipe drawn with into a target it was not made for is not caught** by Rain: SDL or the driver of the GPU reports it.
- **The shader compares the depth itself.** Ez's shaders have `GPU.Texture2D` only, so the map is read with the nearest pixel and nine taps. A sampler that compares (`sampler2DShadow`), which gives four blended comparisons for one tap, needs a type in `Ez.GPU` and the backend. To decide with A3, where the taps are paid for each cascade.
- **A pipe has no settings**: the shadow pass leaves out the faces that look away from the sun, as every 3D pipe does, and has no depth bias of the rasterizer. Enough for boxes; thin or open meshes may want the front faces left out, or both drawn.
- **The sun's view is fixed** in the example. Fitted to what the camera sees since A3.

### B. Sound

Small, and separate from everything else.

1. **Built 2027-01-01.** Bind SDL's audio: open a device, load WAV, audio streams (`libs/SDL3/Library/SDL-Audio.z`).
2. **Built 2027-01-01.** `Rain.Audio`: a sound is loaded once and played any number of times. Each voice is a stream bound to the device, and SDL mixes them, so no mixer is written. A voice has a volume and a pitch.
3. **Built 2027-01-01.** Sound in the world: volume and left and right from where it is to the camera (`Audio.listen`, `playAt`, `loopAt`, `moveTo`). `Examples/Sound`.
4. **Built 2027-01-01.** In Asteroids (`Game/Sounds.z`): laser, hit, rock breaking, engine, gem, pirate shot, and also a ship that bursts and the player's ship knocking into something. The seven WAV files in `Media/Sounds` are placeholders made from tones and noise by `Placeholders.py` there; a real sound takes the place of one by its file name.

How it is built: every sound is kept as one channel of decimals at 44100 a second. A play writes it for the two ears, each with its share, into the stream of a free voice, so where a sound is heard is fixed when it starts; how loud it is and its pitch can change while it plays. A sound that goes round is fed 0.15 seconds ahead by `Audio.update()` each frame, so it follows a move that fast. When all 32 voices are busy the oldest play that ends gives way. A sound of the world that would be too faint is not played.

**Not heard by anyone yet.** It was written without ears: checked are that the device takes the samples at the right speed, that a play ends when its sound is over, that the loop stays fed, the numbers for volume and sides as a thing goes round the camera, and that the game plays the pirates' shots and hits at their distance. How the placeholders sound, how loud each is against the others, and whether a loop clicks are for Philip to hear.

Open: music and file formats other than WAV; Ez cannot hand a callback to C, so sound is pushed each frame, which SDL allows. A sound that is played once does not follow a thing that moves while it plays (no Doppler either). Behind and in front sound the same. There is no volume for a group (effects, music) yet, only `Audio.setVolume` for everything: the menu of track C will want one.

### C. Menu and title screen

1. **Built 2027-01-01.** States in the game: title, playing, paused, with the world drawn behind the menu (`Asteroids/Game/Menu.z`). The world stands still in the two that are not playing; on the title screen the camera goes round the ship. `Game -play` starts without the title screen.
2. **Built 2027-01-01.** The title screen and a pause menu from the GUI examples, flown with the gamepad: one panel of `Rain.GUI` with two buttons, for both. The mouse clicks; the arrows, W and S or the pad choose, and Enter, Space or A press; Escape or Start pauses and goes on. Escape no longer ends the game: Quit is a button.
3. **Built 2027-01-01.** Health, gems and the lock shown on screen, which the game lacks anyway: a bar from green to red, "Gems 12", and "Locked".

Left open, and found on the way:

- **Which button the keys are on is the game's own code.** `Rain.GUI` knows the mouse only, so the menu keeps a number and colors its buttons itself after `GUI.update`. Focus that moves with the keys and the gamepad belongs in `Rain.GUI` once a second menu wants it.
- **Nothing hides a control.** A panel that is not shown is put far off the screen. A way to say that a node and what is in it are not there, for drawing and for the mouse, is wanted.
- **No see-through rectangles**: the flat pipe does not blend, so the world cannot be dimmed behind the menu.
- **Not checked by hand**: the screens were looked at in screenshots in all three states. No key, mouse click or gamepad button was pressed on them by anyone yet.
- No options (volume, keys), no game over: a ship that is destroyed comes back as before.

### D. Impostors

After A1. In this order:

1. **Built 2027-01-01, by the program in place of a tool** (see the approach below). `Impostor` in Rain (`Graphics-Impostor.z`) holds two atlases, the colors and the normals of a model from 12 by 12 sides, with smaller levels, and says how each view stands; the program draws the model into them in its first frame. The bake as files beside the mesh, run by the build, is still open.
2. **Built 2027-01-01.** The rocks of the farthest level of detail in Asteroids are a square each (`Game/FarRocks.z`, `Shaders.FarRock`, `Shaders.RockBake`), lit, shaded and fogged by Rain as the near rocks are. The level was there already, so the compute stage is unchanged.
3. Clusters: a group of far rocks baked as one, from the clumps the field's noise makes.
4. Impostor surfaces. **First built 2027-01-01 as an example of its own**, as Philip asked: the math of `ImposterSurfaces`, none of its tooling, and arguments to the program in place of its panel. `ImpostorSurface` in Rain (`Graphics-ImpostorSurface.z`) and `Rain/Examples/ImpostorSurface` (`Surface`).
   - **What is the same as the addon**: half an octahedron of views with a lowest one, a view at each corner of the cells and three blended; a window as wide as the tile from corner to corner, so the tile's place is read without a search; the tile drawn among its neighbors; height over the ground in the atlas, and the pixels of tiles and surface giving way to each other by a speck for each pixel of the screen.
   - **What is different**: two atlases in place of four (colors; normals with the height in `w`); normals kept in the tile's own space, not that of each view; the height moves the read by what is exactly seen aside (`surfaceAt`), in one step; the depth of a pixel is that of the place where its height is reached on the way to the camera. The tiles of a view are picked by whether they are in its picture, a few dozen, not a fixed grid.
   - **Left open**: the surface lies level (on a Terrain3D it needs the ground's own space for each pixel); one tile, so rows show far out; no smaller levels of the atlas, so it flickers far out in motion (a cell bleeds into the next in a smaller level, which needs a rim of its own); the one step of height warps thin blades seen from near, where the tiles are drawn anyway; no shadow on it or from it; on a surface that is lifted off the ground the tiles and the surface are not yet made to meet (Philip's own open point in his Godot version: it was flush only with the surface at `y` 0, and he thinks the pictures look best far out when they cut what stands in them).
   - **On a Terrain3D, first pass 2027-01-01** (`Rain/Examples/Landscape`). The ground itself is the surface: its fragment stage reads the atlas where grass grows (where the color map is green) and writes the depth of the blade, so there is no second square and no pixel that neither draws. On a slope the way to the camera is lowered by how fast the ground rises along it (`slopedWay`, in the example for now), which keeps the blades upright. The blades near the camera stand at the height under each foot, read in the vertex stage. The hills throw sun shadows on ground, surface and blades (the ground alone is drawn into the maps of a `SunShadows`; grass throws none). Rocks fall on it (2027-01-01), as Philip laid out for the distance: a falling rock is a place and a speed the program moves, with `heightAt` for the ground; far away it bursts on landing, within 90 of the camera it becomes a ball of `Rain.Physics` on the `Terrain3DGround` (at most 60, taken away 170 behind). With 120 falling and 40 bodies a frame took 8 to 9 ms. The rocks throw shadows (`SunShadows.beginMore` draws with a second pipe into a map). The burst is a glowing blob as a placeholder, and the grass does not yet give way under a rock. No skybox yet: the only sky Rain has media for is the one of space. Seen in stills only. Open: the tile repeats in rows at middle distances (no mips, one tile), the step in brightness where the grass goes over into plain ground, and `slopedWay` belongs in the library once it has proven itself.
   - **The hand-over, fixed 2027-01-01** after Philip saw the background through it: the speck of a pixel was worked out from where its triangle is on the screen, which is off by more than a pixel in one triangle of the large far square, so tiles and surface left pixels neither drew (11208 of them in one view, counted with a red background and black ground). A fragment stage now asks the GPU which pixel it is (`GPU.pixel()`, new in the language, `Specification/Shaders.md`), and the surface keeps a hair more than the tiles leave. None left in 30 views.
   - **Where Philip wants it to go** (2027-01-01), none of it built: grass on the terrain as a layer of such surfaces ("GrassSurface"), not the grass of the clipmap demo. Impostors of clusters for larger things too, in place of one picture for each thing: a tile (a cube for the asteroids) is a list of instances with an ID, made from a seed and a list of meshes or from exact places kept in an `.ini` file; near the camera the instances are drawn where the picture has them. Tiles then go together as in a 2D tile game, with pieces that join one kind to another, but over how densely things are scattered: a noise over the ground picks the tiles, and a few tiles give a pattern at large. His prototype in Godot joined tiles and surface almost without a trace on level ground.

**The approach for 1 and 2, written 2027-01-01 before building** (after reading `ImposterSurfaces`, whose shader picks a cell of an atlas of views by the direction to the camera, laid out as an octahedron):

- **What it buys today is little, and that is known.** The rock model is 257 vertices, so a rock drawn as two triangles saves almost nothing yet. It is built for what comes: Philip's artwork, which will be heavier, the clusters of step 3, where many rocks become one picture, and the impostor surfaces of step 4, which read an atlas the same way.
- **The bake is done by the program when it loads a model, on the GPU, not by a tool into files.** Render targets make that a few dozen draws at the start, and it needs no reading back of a target, which Rain cannot do yet. Files beside the mesh, written by the build, can follow once a target can be read back; the atlas is the same.
- **The atlas**: the model seen from 12 by 12 directions all round it, laid out as an octahedron folded flat, each with a camera without perspective that just holds the model, each into its cell of one `RenderTarget` through the viewport of the pass. Two atlases: the colors of the model with how much of the cell it covers in `w`, and its normals in the model's own space.
- **The draw**: one square of two triangles for each rock, without a mesh, as the dust is drawn. The vertex stage turns the way to the camera into the rock's own space (a rock is turned), picks the nearest cell, and stands the square up as the camera of that cell stood, turned as the rock is. The fragment stage reads the two atlases there, throws away what the model did not cover, turns the normal back into the world, and asks Rain for the light, the shadow and the fog as every shader does.
- **Where**: the rocks of the farthest level of detail, which the compute stage already sorts into a list of their own.
- **Left for later**: blending the three nearest cells, so a rock does not snap from one view to the next as it turns (it is small on screen at that distance); depth in the atlas, for a picture that is right where two rocks meet; smaller levels of the atlas.

Left open after 1 and 2: the picture snaps from one view to the next as a rock turns, with no blend of the nearest three; the square is flat, through the middle of the rock, so two far rocks that touch cut each other along a straight line; the light is asked about a point on a ball round the rock, not on its true surface; far rocks still throw their shadow as models; a view holds the rock model alone, with one reach given by hand (`FarRocks.modelReach`), since a `Mesh3D` does not know how far it reaches.

### E. Skinned meshes and active ragdolls

1. Skinning in the vertex stage, from a buffer of bone matrices. PLAN_ALL.md section 12 decided bones are kept apart from a prefab's nodes; this is where how they are stored is settled.
   - **Done 2027-01-01** (`Graphics-Skin.z`, `Rain/Examples/Animation`). How bones are stored: a `Skeleton` is flat lists, apart from any scene. Every node of the file's tree in one list with its parent before it (`SkinNode`: parent, which bone of the mesh it moves, where it rests), the bind matrix of each bone, and the animations as clips of channels over one list of keys, in seconds. A `SkinPose` holds where each node stands now and the buffer of one matrix for each bone (`SkinBone`, bind to posed), which the vertex stage reads by the four `bones` and `weights` that `Mesh3D(path, shader)` fills into a vertex. `pose.node(index)` gives where a node is, for what a ragdoll or a hand needs. One clip plays, round and round; nothing is blended yet (step 2). Assimp's bones, nodes and matrices are in the binding now. Seen in stills at three moments; the man of the old C++ example runs.
2. Playing and blending animations.
   - **First part done 2027-01-01.** A `SkinPose` keeps each node as a place, a turn and a size, so `pose.blend(skeleton, clip, time, part)` brings it part of the way to another animation; `skeleton.clip(name)` finds one by its name. The example fades between two (`-clip`, `-other`, `-mix`) and takes another model (`-model`). Tried on the player of FloppyFliers (`Gameplay/Player/TestRagdoll.glb`): 16 bones and 60 animations, most of them single poses named by what they are blended by (`G_Stand_N`, `G_Crouch_N`, `A_Fall_VLx+`), which is the use `blend` is for. Standing to crouching at 0, a half and 1 looks right. A file with several meshes gives each (`Mesh3D(path, shader, index)`, `meshCount(path)`), and a bone has one number in the whole file (`fileBones`), so one pose moves them all: the whole player shows. **Open:** nothing plays a clip once, fades by time or lays one animation over a part of the body; no events.
3. Joints and capsule shapes in `Rain.Physics`.
   - **Done 2027-01-01** (`Physics-Joints.z`, `Rain/Examples/Joints`). `capsuleBody` (along its own `y`), and `ballJoint(first, second, at)` with `setJointCone`, `setJointTwist`, `setJointSpring` and `setJointTarget` (what an animation says of a bone in its parent), over Box3D's spherical joint; a `JointHandle` is plain numbers as a `BodyHandle` is. The example hangs two chains of six capsules and throws their ends: joined ends stay within a millimetre of each other over ten seconds. Open for step 4: a capsule is made upright and is turned afterwards (`jumpTo`), the motor of the joint is not reached yet, and nothing frees a joint with its bodies.
4. The port of JerkRagdolls: bone bodies, motors toward the animated pose, the whole-body pin. The model for it is the Player mesh of FloppyFliers, which is already rigged for animation by physics (Philip, 2027-01-01).
   - **The doll that only falls, done 2027-01-01** (`Physics-Ragdoll.z`, `Rain/Examples/Ragdoll`). A `Physics.Ragdoll` makes a capsule for each bone of a `Skeleton` as a pose stands it (from where the bone begins to where its first child begins, along the bone's own `y`; the shapes are worked out, not those of the Godot scene) and joins each to its parent with a ball joint, cone 1.0 and twist 0.6 for all. `doll.move(skeleton, pose)` stands the pose where the bodies are (`SkinPose.place`, `placed`), and the mesh is drawn in the world. The player dropped from 1.5 lands, crumples and lies still within two seconds, its bodies between 0.04 and 0.11 over the floor and neck to head steady at 0.07. Still to do: the motors toward the animated pose, the whole-body pin, limits for each joint of its own, the shapes of the Godot scene, bodies read between two steps.
   - **Joints pulled toward a pose, done 2027-01-01.** `doll.drive(skeleton, wanted, hertz, damping)` aims the spring of each joint at how a pose has the bone turned in its parent, `doll.hold(node, held)` holds a body in the air, and `doll.off` says how far the doll is from a pose, as the mean angle over its joints. Held by its hips and driven from standing to crouching and back (`-hold 1 -drive 20`) it is 0.02 to 0.04 radians off; at 8 hertz 0.1 to 0.3, and not driven 0.8 to 1.5. Not held it follows the pose as it falls over: nothing balances it. A cone over a quarter turn breaks the target of Box3D's joint (2.0 gave 0.6 off), so all joints have cone 1.5 and twist 1.0 for now. Still to do: a spring is not the motor with a force limit of JerkRagdolls (`set_motor_force_limit`, scaled by the mass of the limb), the whole-body pin, limits and shapes from `TestRagdoll.tscn` (the coordinator's suggestion; Philip has not said), bodies read between two steps.
   - **Shapes of the Godot scene, done 2027-01-01.** A `Physics.RagdollShapes` gives bones by name a radius, a height from where the bone begins, and a mass; `Ragdoll(skeleton, pose, at, shapes)` takes them, and works out the bones it names no shape for. The example has those of `TestRagdoll.tscn` (`playerShapes`; `-shapes 0` for the worked out ones). The joints of that scene have no limits at all (every `angular_limit` is off: only the motors keep the limbs), so with shapes the joints are free unless `shapes.cone` is set. Held and driven it is 0.02 to 0.05 radians off; not driven it falls and lies still with its limbs folded as free joints let them. Left out: the second shapes of a bone (the jetpack capsules and the cross capsule of the chest, the box under a foot), friction for each bone, the layers.
   - **The doll stands, done 2027-01-01.** `doll.pin(skeleton, wanted, stem, up, ratio, damp, dt)` is the angular pin of `JerkRagdoll3D._physics_process`: every body gets the same turning speed, the mean of all, brought by `ratio` squared toward the speed that stands the stem upright by the shortest turn (which has no part about `up`). Nothing pushes the doll up: its driven legs stand on the floor. With `-drive 20 -pin 0.5` it stands on its feet, crouches (hips from 0.92 down to 0.40) and stands again, leaning 0.02 to 0.07 radians and 0.06 to 0.11 off the pose; with `-pin 0` it is on its back within a second and a half. `doll.leans` measures the lean. A knock on the chest while it stands (`-knock 2 -hard 10`, the chest given a speed of 10) sways the hips 0.4 aside and it stays up, leaning under 0.05: a pin of 0.5 cannot be toppled by a knock, so a hit has to lower the pin as the knockout of `TestRagdoll.gd` does. Not done: the pin fading by what the game knows (feet on the ground, jetpack, knockout: `TestRagdoll.gd`), up taken from the ground under the hips, the pin given once a frame and not once a step of the physics, the motor with a force limit.
5. A creature in the game to shoot.

### F. Terrain

After A, for shadows on it. It does not wait on E.

1. The clipmap rings and the shader, over a height map. **Built 2027-01-01**: `Graphics-Terrain3D.z` in Rain, named Terrain3D at Philip's word (`terrain3DRings` makes the mesh; `terrain3DPlace`, `terrain3DHeight`, `terrain3DFold` and `terrain3DNormal` are what a shader asks) and `Rain/Examples/Terrain3D`, with the maps of the reference at 1k and 2k. The height is held in two channels, 65536 steps, and blended in the shader. The maps are read folded, forth and back, so the ground has no edge though the maps do not tile. The seams Philip saw between rings were not rounding or mips: where two rings lie over each other the outer one is flat between its corners and the inner one is not, so one showed through the other. `terrain3DLift` brings the vertices near the rim of a ring to where the ring outside it has the ground, and there the two are one surface (B in the example shows it without, G shows the rings). **To revisit** (Philip, 2027-01-01, in `TODO.md`): he believes he has a better answer than the two extra reads of the height map saved somewhere, and will look it up. Left open: no shadows on it or from it; no sky; the program cannot ask how high the ground is (step 2).
   **Step 2 built 2027-01-01** (Philip: start small, think of distance as with the asteroids). `Terrain3DHeights` is the height map held by the program, with `heightAt(x, z)` and `normalAt`: what a far thing asks to know that it met the ground, with no physics at all. `Physics.Terrain3DGround` is the ground for bodies near a place: the folded ground is the same again every two spans, so one Box3D height field of two spans each way (a grid of 16-bit heights, triangles found by place, no search) is shared by four fixed bodies, and `follow(x, z)` keeps them on the four stretches round the player; a stretch moves only when it is more than a span away. Measured in the example: 1025 by 1025 heights at 2 units made in 0.4 s; 150 boxes rest between 1.15 and 1.7 over `heightAt` with a half size of 1.2, none under it, across six stretches at 120 units a second. Not built: a field finer near the player than far (one grid for all of it), holes, materials by place, and anything for a ground that is not folded maps. Found on the way: a generic of Ez's own library over a type of a C library (`List<B3.BodyId>`) puts that library's header into `Ez.c`, which has not its include path; Rain keeps such things as plain numbers.
2. A height field in `Rain.Physics` under it.
3. Grass and foliage as in the reference.
4. Round a sphere, for moons. To be designed with Philip.

**Wrapped up for now, 2027-01-01** (Philip): this one layer of ground is all that is taken from the clipmap demo. Its grass is not; grass comes through impostor surfaces (D4). The rings are to get more later ("a few things", his words, not said which). A ground of a texture that repeats can be one fixed body that is the same again, and a ground of folded maps the four that share one field: the folding also gives more to look at from one texture.

### G. Skybox

Asked for by Philip on 2027-01-01. Small, and it builds on what A made.

1. **Built 2027-01-01.** A cube texture in Ez's shaders (`GPU.TextureCube`, read with `sample(way)`; `Specification/Shaders.md`, "Buffers and textures"; test `ShaderTextureCube`) and in Rain: `Texture.cube("Media/Sky/Space_", ".png")` loads six pictures, 'px', 'nx', 'py', 'ny', 'pz', 'nz'.
2. **Built 2027-01-01.** The sky behind everything: `Sky` (`Graphics-Sky.z`, `Shaders.Sky`) draws one triangle over the screen at the far depth, where nothing nearer was drawn, and reads the cube along the way each pixel looks.
3. **Built 2027-01-01.** In Asteroids: stars and a nebula in place of black, and what is far away fades into what the sky shows behind it (`foggedToSky` in `Graphics-Light.z`) where it faded to black. The six pictures in `Media/Sky` are placeholders, written by `Placeholder.py` there; a real sky takes their place by the same names.

Left open: one picture laid out as a cross is not read, only six files; the cube has no smaller levels, so small stars may flicker as the camera turns; the sky is drawn for the window only, not into a `RenderTarget`; the dust specks still fade to black; which way each side is turned was checked by eye only, with a sky that has no up or down, so a real sky may show a side mirrored or turned.
4. Later: the light in shadow taken from the sky, so shaded sides have its color.

### H. Motion blur

Asked for by Philip on 2027-01-01 as a reference for later, **not to be attempted soon**: it needs more of compute and of putting passes together than Rain has. His reference is `D:\Projects\JetLeague\addons\godot-motion-blur` (read only), which does it well in Godot, after Guertin (`guertin`, `pre_blur_processing`).

What it will need first: the scene drawn into a target and shown by a pass of its own (a target in place of the window, D1 of "left open" under A); a target that holds how each pixel moved, written by every shader from where its point was the frame before; passes that shrink and spread that (the tiles of the method); and the blur itself over the picture, by depth.

### I. Light from the lasers

Asked for by Philip on 2027-01-01, **to be thought through first**: each laser lights what is near it. He names a Forward+ renderer as the likely way.

What there is to decide: a shot is a point light with a short reach, and there are up to a few hundred of them (`Laser.capacity`, twice), already kept in a buffer on the GPU that a shader can read.

- **The plain way**: every lit pixel walks all the lights. Right for a dozen lights, and too slow for hundreds.
- **Forward+**: a compute stage sorts the lights into the tiles of the screen (or into clusters, which also cut by depth), and a pixel walks only the lights of its tile. It needs the depth drawn first in a pass of its own, which a compute stage then reads, and a list of lights for each tile in a buffer. Rain has compute stages, buffers and targets; it does not have a compute stage that reads a texture.
- **A cheaper middle**: the lights in a grid of the world round the camera, filled by a compute stage from the lasers' buffer, as the rocks are sorted today. No depth pass, and the same list serves the fog of J.

The shape in Rain is one more function beside `sunLit`: what the lights near a point add to it. Shadows from the lasers are not meant.

### J. Volumetric fog

Asked for by Philip on 2027-01-01 as **a stretch goal, not soon**: fog that a laser lights up as it flies through. It follows I, since it reads the same lights. The usual way is a grid of the view (a texture of three dimensions, wide, high and deep) that a compute stage fills with how much light is scattered in each cell, and that every shader reads by where its pixel is. It needs textures of three dimensions in Rain and in Ez's shaders, and a compute stage that writes one.

### K. Rocks with depth in their surface (SPOM)

Asked for by Philip on 2027-01-01: silhouette parallax occlusion mapping, as the way to detail on near rocks without a pipeline of meshes, and one that scales: few steps on weak hardware, many on strong. His reference is `D:\Projects\test-stuff\SPOM` (read only), three versions of a Godot shader he made after an example.

What the reference does, in the fragment stage:

1. **Parallax**: it walks along the way the camera looks, in the space of the surface, through layers of a height map (8 to 32, more where the surface is seen at a slant) until it is under the surface, and reads color and normal there in place of where the pixel is.
2. **Self shadow**: the same walk toward the light, from the point that was found.
3. **The silhouette**: where the surface turns away from the camera, a pixel whose height is under a threshold is left out, so the edge of the rock is as rough as its surface. The threshold grows toward the edge.
4. **Depth adjustment**, which Philip names as important and the harder part (`SPOM_2`): the pixel writes the depth of the point that was found, not of the flat triangle, so that two rocks, a shot and a rock, and the shadow maps meet the surface where it is seen.

What Rain and Ez need for it:

- A height map for the rock beside its color and normal. The texture set the rock uses has one ('disp').
- Loops in a shader are there. **A fragment stage that writes its depth is not**: a new rule in `Specification/Shaders.md` and in the GLSL that is written. It also costs: the GPU can no longer leave out a hidden pixel before it runs the stage.
- Reading a texture at a level that is given, since inside the walk the GPU cannot choose the level by itself.
- The shadow maps: a rock drawn into them is the flat model, so the shadow a rock receives must be asked about the point that was found, and the bias may need to grow by the depth of the surface.

Order within it: 1 on the near level of detail, then 3, then 4, then 2.

**Built 2027-01-01, 1, 3 and 4, as a first cut. 2 is not wanted** (Philip, 2027-01-01): the small shadows of a surface are to come from contact shadows later, for everything, and not from the walk toward the light of the reference. It was built and taken out the same day. In Ez's shaders: `GPU.writeDepth(depth)`, `sampleLevel(at, level)` on both textures, and `log` and `log2` of a number (`Specification/Shaders.md`; tests `ShaderDepthLevel`, `ShaderDepthVertex`). In Rain: `Graphics-Relief.z`, shader functions any shader asks (`reliefSeen`, `reliefCut`, `reliefFurther`, `reliefDepth`), with 8 to 24 layers and a low and a high setting beside it. In Asteroids: the rocks of the nearest level of detail, with the height map of the texture set they already had, at 1k (`rock_boulder_dry_disp_1k.png`, made from the 4k one in Philip's artwork folder). The relief grows in from none where the level begins, so a rock does not jump as it comes near. `Game -rock` shows one large rock from near, still and not turned, for looking at it.

**What made the parallax wrong at first, found with Philip's eyes (2027-01-01):** the rock's texture lay once over the whole rock, so the relief was too large and soft (it now lies 4 times each way, `rockTiles`); green of the normal map was taken the wrong way round, since Assimp turns `v` of a glTF file over and the picture lies upside down on the model; the normal map of the cracked set is stored with the curve of sRGB and leaned every normal to one side (undone in the 1k copy); and its height map held the slabs at half depth with the cracks little deeper, so the surface slid as one sheet (the 1k copy has its slow rise and fall taken out and its levels set so the tops are near the surface). Agreed with Philip: textures are made to one standard when they are brought in, at build time, and not met in the shader; and Rain is to read a model with `v` as its file has it. Keys 1, 2 and 3 in the game turn the relief off and on and make it less and more deep.

**Wrapped up with Philip 2027-01-01.** The edge is cut as a ball's would be (`reliefCut`). The textures of a rock are as large in the world on every rock (`rockTiles` to a rock of size 1), and the depth is a length in the world (`reliefDepth`), no more than a part of the rock's size. Philip's direction for the real rock shader: two or three repeating detail textures, as these are now, under one larger fixed texture for tint and for blending by height.

Left open: contact shadows, a short walk toward the sun through the depth of the screen, which Rain needs a depth pass for; the numbers are first guesses (`reliefUV`, `reliefDepth` in `Game.z`, and the defs in `Graphics-Relief.z`) and want Philip's eye; the rock model is 257 vertices, so its edge is still made of straight pieces, which the cut roughens but does not round; the picture smears where the surface is seen at a slant and breaks along the seams of the model's texture, as parallax does; the whole `Ship` shader now runs for hidden pixels too, since a stage that writes its depth cannot be left out early (a depth that only ever grows could be told to the GPU, which Ez cannot say yet); the shadow maps and the far levels know the model alone; how many layers is fixed in the shader and not a setting of the game yet.

### L. Impacts as decals that go into the surface

Asked for by Philip on 2027-01-01: where a shot lands it leaves a mark that is also a dent, by a decal renderer that can offset the depth, so the relief of K sells it. He is not sure where it fits among the changes to rendering.

Where it fits: the dent has to be part of the walk of K, which happens in the shader of the thing that is hit, so a decal drawn afterwards over the picture cannot make it. That rules out the usual decal pass for the dent itself, and leaves two ways:

- **In the shader of the thing** (suggested). The thing is handed its impacts: a place in its own space, a size and a depth each. The walk of `reliefSeen` adds the dent to what the height map says at each layer, from where the layer's point is in the thing's space, and the color darkens there. It needs no new pass and works with the forward renderer as it is. First step: the newest few impacts (four) in the record of each rock, beside its place and turn; no lists. Later, when there are lists a pixel walks for the lights of I, impacts use the same lists and are no longer four to a rock.
- **A decal pass over a picture of the surface** (deferred decals): the scene's color, normal, height and depth go into targets first, boxes of decals change them, and the light is worked out afterwards. It is the general decal renderer, for marks on anything, and it is a different renderer: everything K, A and I do in one pass would be split in two. Not suggested before there is a reason beyond impacts.

It follows K, and does not wait for I. A mark that is only color, on things without relief (the ship, a crate), is the same record with a depth of none.

### M. Distance: from physics to a grand background

Philip, 2027-01-01. He wants the view and fog distance two to three times what it is, now that impostors work, but not at once: the worry is physics, and how the field is held at each distance. **Kept open on purpose**, with no one goal yet; what matters most is that the step from one layer to the next is smooth, or the scale he wants to show ("fake but still grand") does not come across. His ideas, none decided:

- **Three ranges.** Near: bodies of the physics. Middle: single rocks that are drawn but meet nothing. Far: clusters as impostors, and a tracing of a volume of noise as a background.
- **Clusters from the noise.** A cluster of the far range stands for "rocks of about this size are likely here", from the noise the field is made of, and is not a bake of rocks that exist.
- **A walk through the density of the noise**, like a very coarse volumetric fog, except that each step is "met something or not" against a layer of impostors or clusters.
- **The cheapest far layer: in the skybox itself.** A dummy world with a great many rocks out to a truly great distance, baked into two cube maps that are blended a little, drawn in the pass that clears to the sky.
- **A coarse fluid simulation in a compute stage, as a flow map**: for the background, and as a steady force on the bodies near by, so that a "massive explosion" is shown without the physics simulating all of it, as long as the background and the near bodies agree well enough.

Step 3 of D (clusters) is to be built with this in mind, and does not wait for it.

**A first try, 2027-01-01: the field drawn again in the fields next to it.** The rocks already repeat every 800 (a rock that leaves the cube round the camera comes back in on the other side), so the compute stage that sorts the rocks in view also places each rock in the 26 cubes next to its own (`rockCopies` in `Game.z`, `Shaders.RockField`), with the level of detail its size on screen asks. The fog now runs from 300 to 1200 and the view to 1300. It is true to the world as it is: what is seen far away is what is met there, and a rock that wraps lands where its copy was. Its flaw is that the world is only 800 wide, so a large rock is seen again 800 further on. What would mend that is a field that does not repeat within the view: rocks made anew from the noise where they come in, and a noise with a longer period, which is the question of this track. Copies meet nothing and throw no shadow.

**Philip on the first try, 2027-01-01:** no repetition shows, the rocks are too many and too noisy; it stays as it is, a prototype of the idea, to come back to with impostor clusters and surfaces. Clusters (D3) wait for that. Where he wants to take it:

- **An asteroid belt that is a field.** The player flies in a belt and can rise above its "surface". The rocks near by cross over to the other side at a rate that follows how dense the belt is where the player is, so above the ring there are few. The background is a kind of impostor surface: large geometry that reads impostors. The skybox tells the way by its detail and color, and going through the disc takes a little travel, short enough to leave and come back and feel the distance.
- **The terrain as an endless trick.** The wandering clipmap follows under the player, so nothing stops it from being bent round a sphere (under the player is then the point of the sphere between the player and the planet's middle), with a seamless texture or box mapping with blended seams: a planet that is cheap to fly down onto, to the eye.
- **The scale is small on purpose**: a "mini space" arcade game, where things are large enough to feel grand and small enough to get around in. No real-world sizes. Terrain will most likely be scenes of their own with their own play, perhaps with a strong bend so that it feels like a small moon; flying from the asteroids down to a surface is not expected.

## Order

Suggested: **A1 and A2 first**, since D, F and good-looking E all build on them, and shadows are the most visible gain for what the game already draws. **B next**, as a short break between two large pieces; it makes the demo feel finished for little work. Then **A3 to A5**, then **C**, then **D**, **E** and **F** in the order Philip wants the long-term goals.

**2027-01-01: A, B and C are built.** **G is built too, and D as far as its steps 1 and 2.** Next suggested: the rest of **D** (clusters), **E** and **F** in the order Philip chooses. **H** waits. Added by Philip the same day: **K** (SPOM, for detail on near rocks, built the same day as a first cut), **L** (impacts as dents in the relief, after K), **M** (distance, from physics to a grand background: ideas kept open), **I** (light from the lasers, to be thought through first) and **J** (volumetric fog, a stretch goal after I).

C is last of the near ones because it is mostly putting together what exists, and its third step (health and gems on screen) is worth more once sound and shadows are in.

**2027-01-01, after K: Philip chose the order** asset import standard (models read with `v` as their file has it, normal and height maps made ready at build time), then D3 (clusters, with M in mind), F (terrain), E (skinned meshes and ragdolls), then contact shadows. I, J and L wait on his choice between a Forward+ and a deferred renderer, which is to be whatever goes best with a mesh pipeline.

**Asset import standard, first part built 2027-01-01.** A model in Rain has `v` down the picture whatever its file (`Assimp.flipUVs`), and the `w` of its tangents is worked out from its triangles so that the bitangent points up the picture, the way green of a `nor_gl` normal map points (`Mesh3D(path, shader)`, `fillHandedness`): a normal map is read as `tangent * x + bitangent * y + normal * z`, with nothing turned over in a shader. `checkNormalMap(path)` and `checkHeightMap(path)` say in the log when a file does not meet the standard of a texture (`Graphics-Texture.z`). Still open: the build making textures ready (undoing a curve, setting the levels of a height map, smaller sizes), which needs a step of the build for assets that Ez does not have yet.

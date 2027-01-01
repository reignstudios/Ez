# Rain examples

Each folder is one program. Build and run it from inside its folder:

```
ez run <Name>
```

`<Name>` is the name of the folder's `.ini` file: `Demo` in `Shapes`, `Physics`, `Hello`, `Window` in `Events`, `Check` in `Binds`, `Planet` in `Planets`, `Fleet`, `Shadows`, `Deferred`, `Terrain3D`, `Surface` in `ImpostorSurface`, `Landscape`, `Chain` in `Joints`, `Ragdoll`, `Sound`, and `Skinning` in `Animation`. The GUI examples are grouped in `GUI`: `Menu` in `GUI/Menu`, and `App` in `GUI/Title` and in `GUI/Panels`.

`Title` is `Menu` with its scene made by the editor tool (`Rain/Editor`, built with `ez build Editor` in its folder). `Title-gen.z` is written from `Title.ini` by `Rain gen Title`, run in the `GUI/Title` folder, and is in the repository. `ez build` and `ez run` write it again first, through `ExecBeforeBuild` in `Title.ini`, so the tool is built once before these examples: the build says so when it is not. `ez run Check` there runs the scene with no window. `Panels` is made the same way from `Desk.ini`: three windows that are dragged by their bars. `Model` (`App` in `GUI/Model`, from `Yard.ini`) draws a ship of parts in 3D with a window that lists the parts and hides or shows each.

`Terrain3D` flies over hills and peaks without end: the rings of `Rain.Graphics` Terrain3D, one mesh that stays round the camera, fine near it and coarser ring by ring, lifted by a height map in the vertex stage. The program holds the heights too (`Terrain3DHeights`): the camera asks them how high the ground is under it, and `Physics.Terrain3DGround` makes of them the ground that boxes fall on, near the camera only. Left and right turn, up and down change the height, and G shows the rings. Its shader is in `Terrain3D.z` itself.

`Surface` (in `ImpostorSurface`) is a field of grass without end that is, past the first steps from the camera, one flat square: an `ImpostorSurface` of `Rain.Graphics`. A tile of grass is made by the program and drawn among its neighbors from 16 by 16 sides into an atlas; near the camera the tiles themselves are drawn, further out each pixel of the square reads the atlas as the tile is seen from the camera, and between the two the pixels of one give way to those of the other. 1, 2 and 3 show both, the surface alone and the tiles alone; P, C and N show how it works; what it is made with is given as arguments (`Surface -views 12 -cell 96`, listed at the top of `Surface.z`).

`Landscape` puts the two together: the ground of `Terrain3D` with the grass of `Surface` on it. Near the camera the blades themselves stand on the ground, each at the height under its foot. Further out the ground itself shows the grass, each pixel reading the atlas of the tile, with the way to the camera lowered by the slope of the ground (`slopedWay`) so that blades stand upright on a hillside. Grass grows where the color map is green. The hills throw shadows on the ground and the grass (`SunShadows`; `-sun` and `-sunhigh` place the sun). Rocks fall from the sky (`-rocks`): a falling rock is moved by the program and asks `Terrain3DHeights` for the ground, one that lands far away bursts, and one that lands near the camera becomes a body of `Rain.Physics` on a `Terrain3DGround` and rolls. It takes the media of `Terrain3D`. 1, 2 and 3 show both, the surface alone and the blades alone; `-near`, `-far`, `-blades`, `-speed`, `-height`, `-heading` and `-show` as arguments. A creature stands in the grass ahead, the player of FloppyFliers as a ragdoll that holds itself up (read from `D:/Projects/FloppyFliers`, or `-model`; `-creature 0` without): a rock that hits it knocks it down, and after a while it gets up. H throws a rock at it, and `-speed 0 -ahead 7 -height 2.6` watches from near.

`Shadows` draws a long floor and boxes under a sun that turns, with the shadows they throw, near the camera and far down the floor. Each frame the boxes are drawn from the sun into the four maps of a `SunShadows`, each for a slice of what the camera sees, and then to the window, where the shader reads them. C colors everything by the map that shades it. Its two shaders are in `Shadows.z` itself.

`Deferred` draws the same floor and boxes in two steps (deferred rendering). First into the textures of a `RenderTarget.surfaces`, with no light: the color of each surface, the way it faces (with how rough it is), what it glows with, how fast it goes, and its depth. Then one triangle over the window, whose shader reads them for each pixel, works out where in the world the pixel is, and lights it with the sun, the maps of `SunShadows` and contact shadows: a short walk toward the sun through the depth texture, which gives the small stones on the floor the shadows the maps are too coarse for. 1 to 5 show the lit picture, the colors, the ways the surfaces face, the depth, and the contact shadows alone; X turns the contact shadows off and on, M the maps. `-show`, `-contact`, `-reach`, `-thick`, `-maps`, and `-time` to stand the clock still.

`Sound` is heard more than seen: a cube that hums goes round the camera and is heard where it is, Space rings a chime at its place, and Up and Down change the pitch of the hum (`Library/Rain/Audio.z`). The chime is a WAV file and the hum is made by the program.

## Input

No example reads the events of SDL itself. Each calls `Events.update()` once a frame and then asks its binds. A bind is an action such as "Fire" that keys and gamepad buttons are mapped to (`Library/Rain/Input-Binds.z`): `isPressed()` while it is held, `justPressed()` and `justReleased()` for the frame it went down or came up in. Every example has a `quit` bind that maps the Escape key and `Events.WindowEvent.quit`, the close button of the window. `Hello` has the shortest use, and the game in `Ez.Projects/Asteroids` (`Game/Player.z`) the fullest. `Events` (`ez run Window`) asks what happened to the window directly, with `Events.has(...)`, and prints it. `for event = Input.sdlEvents() { ... }` takes the place of `Events.update()` in a program that must see an event of SDL itself; no example needs it. `ez run Check` in `Binds` presses keys and buttons in code, with no window, and prints what the binds say.

## Shaders

The examples load compiled shaders from `bin/Shaders` at run time.

`Hello`, `Shapes`, `Physics`, `Planets` and `Fleet` use a shader written in Ez (`Rain.Graphics.Shaders.VertColor`, in `Library/Rain/Graphics/Shaders-Unlit.z`), which they hand to the render pipe by name. `Menu`, `Title` and `Panels` use `Rain.Graphics.Shaders.Flat` (`Library/Rain/Graphics/Shaders-Flat.z`) the same way. `ez build` writes and compiles it with the program, which needs `glslangValidator` on the `PATH`. They have no `SConstruct`.

The game in `Ez.Projects/Asteroids`, which began as an example here, has its own shaders, also written in Ez (`Game/Shaders.z`): the one that draws its meshes, the one that draws its dust, and five compute stages that move its particles.

No example has a GLSL file or a `SConstruct`, and none needs `scons`. `bin` is not in the repository, so a fresh checkout has no shaders until `ez build` has run.

**If an example stops at startup with `Unhandled fault: Problem`, the shaders are missing: build it again with `ez build`, and check that `glslangValidator` is found.** Do not copy shaders from another example's `bin`.

`Animation` (`Skinning`) is a man who runs: a mesh that its bones move in the vertex stage. `Mesh3D(path, shader)` fills the `bones` and `weights` of each vertex, a `Skeleton` holds the tree of bones and the animation of the model file, and a `SkinPose` works out each frame where every bone is and sends a matrix for each as a buffer. Space stops the animation, R shows the man at rest, B colors him by bone; `-time`, `-speed`, `-turn`, `-rest` and `-bones` as arguments, `-clip`, `-other` and `-mix` to fade one animation into another (`SkinPose.blend`), and `-model` for another file.

`Chain` (in `Joints`) hangs two chains of capsules by ball joints of `Rain.Physics` and throws their ends: one swings freely, the other bends only a little at each joint and springs back, as the bones of a ragdoll are held. Once a second it prints how far joined ends are apart at the worst.

`Ragdoll` drops the player of FloppyFliers (read from `D:/Projects/FloppyFliers`, or `-model`) as a ragdoll: a `Physics.Ragdoll` makes a capsule for each bone of the `Skeleton` and joins them, the physics moves them, and the skinned mesh follows. The bones have the shapes and weights of the player's Godot scene, and free joints as there (`-shapes 0` works them out of the skeleton). Left so it only falls. With `-hold 1 -drive 20` its hips are held in the air and its joints are pulled toward an animation, from standing to crouching and back. With `-drive 20 -pin 0.5` nothing holds it: it stands on its own feet, crouches and stands again. Space drops it again, K knocks its chest. Once a second it prints where it is.

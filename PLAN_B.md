# PLAN_B: shaders written in Ez

**Status: a first plan, written 2026-12-26 for Philip to review. Nothing here is built.** It details "Step B" of `PLAN_ALL.md`. LLVM is not part of it: that stays the last item of the whole agenda.

## Decided with Philip on 2026-12-26 (this replaces what differs below)

- **A shader is a module that takes a trait under `GPU.Shader`**: `module Unlit GPU.Shader { ... }`. This replaces `@GPU`, which is removed again. No `shader` keyword, no `proc`, no attribute on the module.
- **The library defines shader kinds, not the compiler.** `Ez.GPU` holds `trait Shader`. An engine adds its own: `trait StandardLitShader Shader { func vert() func frag() }`, `trait CustomLitShader Shader { func vert() func frag() func light() }`. A kind may supply `frag` as a default body that calls a `light` the module must write, which is what module inheritance was wanted for.
- **Stages by name**: `vert`, `frag`, `comp`. The root trait cannot fix their signatures, since each shader has its own structs; an engine trait can.
- **The root trait declares what the compiler fills in** and the module never writes: the path of a stage (`s.path(GPU.Stage.vert)`) and the resource counts of a stage. Proposed in place of one `getPath() Text`, because a module with two stages gives two files; waiting for Philip's yes.
- **A shader is passed as a value of the trait**: `func load(s GPU.Shader)`, `func load(s CustomLitShader)`. At run time it is a reference to one constant record the compiler makes for the module. What the record holds may change; it is behind the trait name.
- **One module, one set of files.** Shaders are written as block modules in ordinary files: `Shaders-Unlit.z` holds `module Unlit Shader { ... }`, so the shader is `Shaders.Unlit` and its files are `Shaders.Unlit.vert.spv` and so on. A whole file as a shader (a first line such as `impl as GPU.Shader`) is a separate, general feature for later.
- **A trait on a module is a trait without `me`**: its functions are module functions. Written as its own rule, since it is not about shaders.
- **A helper function of a shader module may be called by the program**; a stage function may not.
- **Translate first, map later**, and the mapping is part of this step, not after it. **Swizzles**: real syntax wanted, built on `def me.xy`, reading first, after the first shader runs and before the bulk is ported.
- **Resources as module-level `var`** with `@uniform`, `@buffer`, `@sampler`, the set never written: agreed.
- **Names**: `Vec3`, `Mat4` (done). `@C` (done).

## The goal

A shader is an Ez module. The compiler writes it as GLSL, a shader compiler turns that into SPIR-V, and Rain loads the file it loads today. **The step is done when every Rain shader is an Ez module and the examples look the same.**

Three things make this worth more than a translation:

- **One definition for both sides.** The uniform block, the instance record and the vertex layout are Ez structs, used by the program that fills them and by the shader that reads them. Today each is written twice, in Ez and in GLSL, and nothing checks that they agree.
- **The library's math is the shader's math.** `Vec3`, `Mat4` and their functions are used in a shader as they are anywhere else.
- **Errors at compile time, in Ez terms.** What a GPU cannot do is refused where it is written, by the Ez compiler and not by a GLSL error about generated text.

## What is there today

**The shaders.** 15 files, about 840 lines of GLSL 450, built by `glslangValidator -V` through scons into `bin/Shaders/SPIRV/<File>.spv`:

| Where | Files |
|---|---|
| `Rain/Shaders/Surface` | `Unlit_VertColor.vert`, `.frag` (13 lines together; used by Hello and others) |
| `Rain/Examples/Astroids/Shaders` | `Unlit`, `Mesh`, `Dust` (`.vert` and `.frag` each), `ShipPositionColorTransform.vert`, `ShipSolidColor.frag` |
| the same | five compute shaders: `DustField`, `RockField`, `RockDust`, `SmokeTrail`, `Laser` |

**What they use.** `float`, `int`, `uint`, `bool`; `vec2/3/4`, `mat3`, `mat4`; swizzles (`.xyz`, `.rgb`, `v.xy *= k`); about twenty built-in functions (`normalize`, `mix`, `dot`, `sin`, `clamp`, `texture`, ...); uniform blocks (`std140`), storage buffers whose last member is an array without a length (`std430`), `sampler2D`; the built-ins `gl_Position`, `gl_VertexIndex`, `gl_InstanceIndex`, `gl_GlobalInvocationID`; one `discard`; helper functions; no loops worth the name and no recursion.

**How Rain loads them.** `Rain-Shader.z` reads `<base>/SPIRV/<name>.spv`, with the entry point `main` and four counts written by hand at each use (`ShaderInfo(samplers, uniformBuffers, storageBuffers, storageTextures)`). SDL's GPU layer fixes which set a resource lives in by stage and kind, which is why the GLSL says `set = 1` for vertex uniforms and `set = 3` for fragment uniforms.

**The compiler.**

- Function bodies already go through a plain IR (`Lowering/Ir.cs`, `Lowering.cs`), and `IrPrinter_C.cs` (560 lines) writes it as C. A second printer for GLSL is the natural shape.
- `IrTarget` in `Ir.cs` already has the four switches a shader needs (`hasPointers`, `hasLabelledBreak`, `hasRecursion`, `hasFailure`). **Nothing reads them yet**: only the C target exists.
- Type definitions and module layout are written by `Builder_C-*.cs` straight from the syntax tree, not from the IR. A GLSL builder needs its own, much smaller, version of that.
- A struct receiver (`func me + (v Vec3)`) is passed by pointer in the C, and a large struct is returned through a destination pointer. GLSL has no pointers, but has `inout` and `out` parameters and returns any struct by value, so both have a direct form.
- `@extern("name", size, alignment)` is one attribute (`ExternAttribute`), used in about 20 compiler files and 77 source and document files.
- A module cannot take an attribute today.
- `glslangValidator`, `glslc` and the SPIR-V tools are installed on the Windows machine and on the Linux laptop.

## Decisions carried over from `PLAN_ALL.md`

- A shader is `module Effect @GPU { ... }`: a module attribute, and an ordinary library module for the built-ins. No module inheritance.
- The backend compiles whatever the entry functions reach, also from outside the module, and reports what does not fit at the point of use.
- `@extern` becomes `@C`, so `@GLSL(...)` can give a type or function another spelling for that backend.
- Rebuilding a shader only when its generated text changed comes after everything works.

## Proposed answers to the three open questions

- **B.3, one language out: GLSL only.** It is the path Rain has, on both machines. HLSL is a second printer later, when a platform needs it; nothing in the design below is GLSL-only except the printer and the `@GLSL` names.
- **B.4, files at build time.** A shader module writes `bin/Shaders/SPIRV/<Module>.<stage>.spv`, where Rain looks today. Embedding the bytes in the program is a later option and changes nothing in the language.
- **B.5, the attribute only.** `shader Effect { }` as sugar can be added when the shape has settled.

## The design, in the order it has to be decided

### 1. What a shader module looks like

A sketch, for the smallest pair Rain has. The names and attributes are proposals.

```ez
module UnlitVertColor @GPU
{
	using Ez.Math
	using Ez.GPU

	struct Vertex  { var me.position Vec3  var me.color Vec4 }
	struct Surface { var me.position Vec4 @position  var me.color Vec4 }

	func vert(vertex Vertex) Surface { ... }
	func frag(surface Surface) Vec4 { return surface.color }
}
```

- **Stages by name.** A function named `vert`, `frag` or `comp` at the top of a `@GPU` module is an entry point, and each gives one output file. A module may hold a vertex and a fragment stage that share their structs, which is the common case, or just one.
- **Stage inputs and outputs are the parameter and the result.** The fields of the struct become locations 0, 1, 2 in the order written. What the vertex stage returns is what the fragment stage takes, so the pair is checked against each other by the ordinary type rules, where GLSL only fails at link time.
- **Built-in values are fields with an attribute** (`@position`) or parameters of a built-in type (`vertexIndex`, `instanceIndex`, `invocation`). To settle in phase 2.

### 2. Resources: uniforms, buffers, textures

```ez
struct Camera { var me.viewProjection Mat4  var me.model Mat4 }

var camera Camera @uniform
var instances InstanceData[] @buffer
var albedo Texture2D @sampler
```

- A module-level `var` with `@uniform`, `@buffer` or `@sampler` is a resource. **The set is never written**: SDL fixes it by stage and kind, so the compiler assigns it. The binding is the order of declaration within its kind, or a number given in the attribute.
- **The counts Rain needs are known to the compiler.** `ShaderInfo(0, 1, 1, 0)` written by hand at each use can become a value the shader module provides. How the program reads it is question 4 below.
- **The layout is checked.** A uniform block follows `std140` and a buffer `std430`. The compiler knows the Ez layout of the same struct on the CPU side (`MemoryLayout`), so a struct whose two layouts differ is an error with the field that causes it, in place of a shader that reads the wrong bytes. This is the same idea as the layout asserts of step P.

### 3. Types and functions per backend

- `@C("name", size, alignment)` replaces `@extern` everywhere. A rename with no change in meaning.
- `@GLSL("vec3")` on a type or function gives its GLSL spelling. A type may have one for GLSL and none for C: `Vec3` stays an ordinary Ez struct in the C and is `vec3` in a shader.
- **The hard part is the functions, not the types.** `Vec3` has dozens of functions in the library. Two ways:
	- **Translate them.** The library's `func dot(a, b)` is compiled into GLSL like any other function. Nothing to annotate, and always right. The GLSL is longer and leaves it to the driver's optimiser to see a dot product.
	- **Map them.** `@GLSL("dot")` on the function makes the call a built-in. Shorter and faster GLSL, and one attribute per mapped function.
	- **Proposed: both, in that order.** Everything translates by default, so any library function works in a shader on day one. Mapping is then an optimisation applied to the functions that matter, and a mapped type needs its field access and operators mapped as one decision (`vec3` has `.x` and `+`, so `Vec3` maps cleanly).
- What has no Ez form yet: swizzles (`v.xyz`). A function such as `v.xyz()` covers reading. Writing through a swizzle (`v.xy *= k`) appears once and can be written out.

### 4. What a shader may not contain

Refused with an error at the point of use, when reached from an entry function:

- Pointers, `ref` bindings that outlive a call, weak references, trait bindings, `object`, `entity`, `piece` and anything that owns memory.
- Recursion. Labelled `break`. `fail`, `fault`, `fatal` and calls that may fail.
- Text, and C types other than the numbers.
- 64-bit numbers, unless the target says it has them.

Allowed: `struct`, `enum`, numbers and `Bool`, `def` constants, functions, `if`, `match`, loops, and arrays with a set count.

A function that is fine on the CPU and reached from a shader is checked under these rules there. The error names the function, what it does that a shader cannot, and the path from the entry function that reached it.

### 5. What the build does

- A `@GPU` module is written by the GLSL builder into the cache (`bin/cache/<Entry>/GLSL/<Module>.vert`), one file for each stage.
- The driver runs the shader compiler on each and writes the `.spv` into `bin/Shaders/SPIRV`. Which program that is comes from configuration, as the C compiler does (`[GLSL] Compiler = glslangValidator`), with a section for options where a system differs.
- **The C side.** The structs of a `@GPU` module are used by the program, so they are written into the C as for any module. Its entry functions are not. A helper function that the program also calls is written on both sides.
- A `@GPU` module is reached like any module: by a word in the program that names it. Whether naming it is also what loads it at run time is question 4.

### 6. How it is tested

- **Text tests** in `ez suite`: a small `@GPU` module, and the GLSL it must give, as project tests with `text` steps. They need no shader compiler.
- **Validation** where `glslangValidator` is installed: the written GLSL must compile. A step that is skipped, and says so, where the tool is missing.
- **Fail tests** for every refusal of section 4.
- **The examples** are the real test, and the only one that needs eyes.

## Phases

Each ends in a commit that leaves the suite and the examples working.

| Phase | Content | Done when |
|---|---|---|
| **B1 Groundwork** (built 2026-12-26) | `@extern` to `@C` in the compiler, the library, the tests and the documents. A module may take an attribute; `@GPU` is accepted and does nothing yet. | Suite and examples as before. |
| **B2 One pair, end to end** (built 2026-12-26) | `module Name GPU.Shader { }` in place of `@GPU`. The collector, the stage checks and the GLSL printer, on the same IR as the C. Stage inputs and outputs, `position` by name. The refusals of section 4. One uniform block for each module variable, with the std140 layout check. The compiler runs `glslangValidator`. `Rain.Shaders.VertColor` in Ez. | Hello runs on the Ez shader and looks the same. |
| **B3 Resources** | `@uniform`, `@buffer`, `@sampler`, sets and bindings, the layout check, `instanceIndex`, `texture`, `discard`. The first `@GLSL` mappings. `Unlit`, `Mesh`, `Dust` and the two ship shaders in Ez. | Planets, Fleet, Shapes and Physics look the same; Astroids except its compute effects. |
| **B4 Compute** | `comp` entry points, the work group size, buffers that are written, `invocation`. The five compute shaders in Ez. | Astroids looks the same. |
| **B5 Closing** | scons is no longer needed for shaders. A shader is rebuilt only when its GLSL changed. The counts of `ShaderInfo` come from the module. Specification and documentation pages. | The `.vert`, `.frag` and `.comp` files and their scons scripts are deleted. |

### How B2 was built, and what it left for B3

- **The files**: `Building/Builder_C-Shader.cs` lowers what a stage reaches, finding each callee again by the name it is called by. `Building/ShaderStage.cs` holds the checks, which know no shader language. `Building/IrPrinter_GLSL.cs` prints. `Building/ShaderCompiler.cs` runs the tool. The rules are in `Ez.Design/Specification/Shaders.md`.
- **A pointer in the IR is an `inout` parameter**, or a plain one when the function never writes through it. That is what lets a uniform be the receiver of a function (`camera.transform.transform(v)`).
- **`position` is found by name, not by an attribute**: in the result of `vert` and in the parameter of `frag`. An attribute can still be added if a shader needs a field of that name for something else.
- **Every variable of a shader module is a uniform block.** `@uniform`, `@buffer` and `@sampler` come with B3, when there is more than one kind.
- **The vectors of the stage interface are known by name** (`Ez.Math.V2D`, `V3D`, `V4D`), and the C math functions a shader may call are a table in the printer. Both become `@GLSL(...)` in the library with the mapping work.
- **The program may call any function of a shader module, a stage included.** I had said a stage could not be called; nothing is gained by forbidding it, and it is how `Pass/Shaders/ShaderModule.z` tests a shader.
- **Kinds of shader are built** (B3, first part): `trait LitShader GPU.Shader` with functions without `me`, required or with a default body; a module that takes it is checked and gets the defaults (`Module.attachTrait`, `Module.validateTrait`). A default body finds names from the module that takes it, as for a type, so an engine names its own types in full there; looking in the trait's module second would be kinder and is not built.
- **The shader as a value is built** (B3, second part): `GPU.Shader` declares `has`, `path` and `resources` by `GPU.Stage`. Every shader module gets an injected `object ShaderValue_` that implements it (`Module.injectShaderValue`), made at first use behind `shaderValue_()`; an argument that names a shader module is rewritten to that call (`Module.tryShaderValue`, from `Bracket`). The counts come from a C function the C builder writes into the module's file from the stages (`writeShaderCounts`). Rain has `RenderPipe(context, useDepth, path, shader, standard)` and `MeshShader(device, path, shader)`; Hello uses them. Not built: a parameter of a kind (`load(s LitShader)`), which needs the record to implement the kind too; a shader module as a value outside an argument.
- **Five of the six examples are on the Ez shader**: Hello, Shapes, Physics, Planets and Fleet all used `Unlit_VertColor`, and now name `Shaders.VertColor`; their `SConstruct` files are removed. Astroids (and Animation, outside the six) still use GLSL through scons, so `Rain/Shaders/Surface` stays until they move.
- **Swizzles are built**, in the form Philip chose on 2026-12-26: `var me.x|y|z T` declares the fields together, `v.zy` reads and `v.xy = other`, `v.xy *= k` write, and the type of a swizzle is found by rule (the type of the same module that declares that many together). `Vec2`, `Vec3`, `Vec4` declare theirs. Reading is a constructor call the dot stands for (`DotOperator.tryResolveSwizzle`); writing spills the value and assigns each field (`BinaryOperator.tryResolveSwizzleWrite`, `Lowering.lowerAssignment`). In a shader both are written out field by field for now; a real GLSL swizzle belongs to the mapping part. Not built: `r|g|b|a`. Philip leans to a distinct `Color` type; it is in `TODO.md` under "Deferred" and is not a blocker.
- **Resources are built, by type and not by attribute**: `var models GPU.Buffer<T>` (read with `get`), `var albedo GPU.Texture2D` (read with `sample`), and a `GPU.VertexIndex` parameter of `vert`. This differs from the `@uniform`/`@buffer`/`@sampler` attributes agreed earlier: the type already says what the variable is, so no attribute is needed, and the same module still runs in the program (a buffer refers to memory there). `get` and `sample` are the first functions the GLSL printer writes in its own form (`ShaderStage.intrinsicOf`, `IrPrinter_GLSL.writeIntrinsic`); `resources(stage)` counts them. A bug found on the way and fixed: `Path.Type<Arg>` could not find `Arg` (its scope was lost behind the path). Not built: storage textures, a buffer a stage writes (compute, B4), `discard`.
- **Astroids draws its meshes with a shader in Ez**: `Game/Shaders.z`, `module Ship Ez.GPU.Shader`, in place of `ShipPositionColorTransform.vert` and `ShipSolidColor.frag` (removed). It reads the program's own `MeshUniforms` and `Environment.FragmentUniforms` as its uniforms, a buffer of instances and two textures, and the pipe gets its counts from `resources`. Checked by a capture of the window: ship, textured rocks, fog. What writing it showed:
	- `call().xyz` and a call on a value a type makes (`Vec3(1.0, 1.0, 1.0).lerp(...)`) needed a local first. Both are fixed: a computed value is held once for its swizzle (`Call.heldNode`, `Lowering.heldValues`), and a constructed value is a receiver.
	- The math functions are the number's own (`angle.cos()`, `n.max(0.0)`), which the compiler already gives every decimal type as a small function over the C one; `clamp` was missing and is added for every number type. In a stage they are written as a function that calls the shader language's own. Philip (2026-12-26): the `@GLSL` mappings belong on these functions of `Num32`, `Num64` and `Int32`, not on `Math.whatever`; a direct `C.Math` call in a shader stays allowed for now and may become an error later.
	- Inside a program that has `using Rain`, `GPU` is `Rain.GPU`, so the shader writes `Ez.GPU.Shader`.
	- GLSL's constant array and `offset[axis] = ...` were written as `if`s (`cubeCorner`).
- **B4, compute stages, is built**: `func comp(index GPU.WorkIndex)`, `buffer.set(index, value)`, a fixed work group of 64 (no attribute; `resources(GPU.Stage.comp).workGroup` hands it to the program), `writtenBuffers` in `GPU.Resources`. Rain's `ComputePipe(device, basePath, shader)` reads everything from the shader value. The five Astroids compute shaders are modules of `Game/Shaders.z` (`Lasers`, `Smoke`, `RockDust`, `RockField`, `Dust`) and their GLSL files are removed; they share `hash`, `isSpawn` and `age`, written once outside the modules, and read the program's own uniform structs. What it showed:
	- `Bool` as a local, a parameter or a result was refused in a stage (the check took it for a narrow number), though the specification allowed it. Fixed.
	- A function that can fault or fail gave a confusing message about a `char`. It is now refused by name.
	- A decimal literal with many digits makes its expression a `Number`, so `seed.sin() * 43758.5453123` needs the constant in a `Num` variable first.
	- Not built: a work group other than 64 or in more than one direction, storage textures, a buffer of anything but a struct or a vector checked for its std430 layout.
- **Astroids has no GLSL left**: the dust specks are `Shaders.Specks` (a vertex stage without a mesh, and `GPU.discard()` for the round dot). `Mesh` and `Unlit` there were not loaded by the program and are removed with the rest, as is its `Sconstruct`. Only `Animation` still needs `scons`.
- **"Map later" is built** (2026-12-26): `@GLSL("name")` on a type and on a function (`GLSLAttribute`, `ShaderStage.shaderName`/`mapped`/`mappedShape`, `IrPrinter_GLSL.writeMapped`/`structName`/`writeField`/`swizzleOf`). The library's `Vec2`, `Vec3`, `Vec4`, `Mat3`, `Mat4` and the number functions are marked. A stage is now about half as long and uses `vec3`, `mat4 * vec4`, `dot`, `mix` and real swizzles. The layout checks know the built-in vectors (a number may follow a `Vec3`), and a buffer's record is now checked too (std430), which it was not before.
	- Choices made without asking: one attribute text for a generic vector, with `i`/`u`/`b` put before `vec` from the element type; a mutating operator is marked with the compound sign (`@GLSL("+=")`); nothing checks that a mapped function's body means what the built-in does.
	- Not mapped: `N2D`/`N3D` (a stage that reaches one still gets it written out as a struct), `init()` without arguments, `Quat`, `Basis3D`, `mod` and `round` (the C and the shader meaning differ for some values). The table of C math functions in the printer stays, as Philip allowed.
	- The written GLSL still has many temporaries (`ez_t3 = ez_t2;`): the IR's, which the shader compiler removes. Folding them is cosmetic and not planned.
- **B5 closing is done** (2026-12-26): no `.vert`, `.frag`, `.comp` or scons file is left in the repository. `Rain/Shaders` (the old `Unlit_VertColor` and its scons script) and Animation's `SConstruct` are removed; Animation is a console program that draws nothing and never loaded a shader, so there was nothing to port. A build removes the GLSL and SPIR-V of a stage the program no longer has (`Project/ShaderRemoved`).
- **Not done yet**: the binding slot of each uniform is its order among those the stage reads, which the program must match by hand. A helper in another module that changes rewrites the stage text, which is compared, so the stage is rebuilt; but a deleted `.spv` with unchanged text is only rebuilt because the file is missing, and stale `.spv` files of renamed shaders are not removed.
- **`Rain.GPU` hides `Ez.GPU` inside Rain**, so the Rain shader is written `module VertColor Ez.GPU.Shader`. Rain's own shader traits will make this moot; otherwise `Rain.GPU` (one function, `sizeof`) could take another name.
- **A pass test with a shader needs `glslangValidator`** on the machine that runs `ez suite`.

B1 is mechanical and large in files touched. B2 is where the design is proven or changed. B3 is the bulk. B4 is small once B3 stands.

## What I need from Philip

- **Review of this plan**, and above all the sketch in sections 1 and 2, since that is what shader code will look like.
- **Eyes three times**: Hello after B2; Planets, Fleet, Shapes and Physics after B3; Astroids after B4. I build, run and take a screenshot of each myself first and compare with one taken before the change, so the ask is to confirm and not to find.
- **The Linux laptop** once per phase, since the shader compiler and the GPU driver differ there.

## Questions

1. **Stages by function name** (`vert`, `frag`, `comp`), or by an attribute on any function (`func surface() @fragment`)? Names are less to write; attributes allow two fragment stages in one module.
2. **Translate first, map later** for library functions (section 3): agreed? The alternative is to map the math types fully before the first shader runs, which delays B2.
3. **Resources as module-level `var`** with `@uniform`, `@buffer`, `@sampler`, the set never written: agreed? This is the part most tied to SDL's rules, and another GPU layer would assign sets differently, which the compiler can do per target.
4. **How does the program name its shader?** Today it is a file name in a string (`"Unlit_VertColor.vert"`). With the shader as a module, the program could name the module and get the path and the counts from it (`MeshShader(device, UnlitVertColor)`), which also lets the compiler know which shaders a program uses. That needs a way to pass a module, or a value the module provides. Worth settling before B3, not before B2.
5. **Swizzles**: functions (`v.xyz()`) for now, or is a real swizzle syntax wanted as its own small language feature?
6. **The `Vec3D` to `Vec3` rename** (`PLAN_ALL.md`, "Math type names"): answered yes, and done on 2026-12-26.

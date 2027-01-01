# Shaders

A shader is a module of the program whose stage functions are also written for the GPU. This file holds what is built: a vertex, a fragment and a compute stage, with uniforms, buffers and textures.

## A shader is a module that takes a trait

```ez
module Unlit GPU.Shader
{
	...
}
```

- **A module written with a body may name one trait after its name.** The trait is `Ez.GPU.Shader` or a trait under it, and it makes the module a shader. Any other trait is an error. A generic module takes no trait.
- **A module takes no attribute.** What kind of module it is, is said by the trait.
- **A shader is still a module of the program.** Its types, functions and variables follow every rule of a module, and the program can call its functions, a stage function included. This is how a shader's arithmetic is tested.
- A shader is read by a build like any module: only when the program names it ([Modules.md](Modules.md), "Loading modules").

## Kinds of shader

```ez
trait LitShader GPU.Shader
{
	func vert(vertex Vertex) Surface
	func light(normal Vec3) Num
	func frag(surface Engine.Surface) Vec4 { ... }
}
```

- **A trait with `GPU.Shader` as its base is a kind of shader.** An engine declares one for each shape of shader it can draw with. `GPU.Shader` itself is the kind that asks for nothing.
- **Its functions are functions of a module, written without `me`**, as declarations or with a default body. A function with `me`, or a field, is an error.
- **A module takes the kind after its name**, `module Toon Engine.LitShader { ... }`, and is a shader. A type cannot take it: `impl Type as LitShader` is an error.
- **The module has every function the kind declares**, with the same name, the same parameters and the same result. The error names the first that is missing or written differently.
- **A default body is given to each module that does not write a function of that name.** The module gets the function as its own, as if the text were written in the module, under the rules of a default body of a trait ([Types.md](Types.md), "`trait`"): names in it are found from the module that takes it, so a type of the engine is named in full (`Engine.Surface`), and each module has its own copy.
- This is how a kind fixes the stages and leaves one step open: `frag` as a default body that calls `light`, which each shader writes.
- A kind of shader has no other base, and is not the base of another kind.
- A parameter cannot have a kind of shader as its type yet, only `GPU.Shader` ("The shader as a value").

## The shader as a value

```ez
func load(shader GPU.Shader)
{
	if shader.has(GPU.Stage.vert) { open(shader.path(GPU.Stage.vert), shader.resources(GPU.Stage.vert)) }
}

load(Shaders.Unlit)
```

- **A shader module named as an argument is handed over as a value of `GPU.Shader`.** It is the one place a module is written as a value: any other module there is an error, and so is a shader module outside an argument.
- **`GPU.Shader` declares what the value offers**, and the compiler writes it for every shader module. No module writes these functions.
	- `has(stage) Bool`: whether the module has the stage. `GPU.Stage` is `vert`, `frag` or `comp`.
	- `path(stage) Text`: the name of the stage's file, the path of the module and the stage, without a folder or an extension: `Shaders.Unlit.vert`. It is empty for a stage the module does not have.
	- `resources(stage) GPU.Resources`: how many `samplers`, `uniformBuffers`, `storageBuffers` and `storageTextures` the stage binds, as counted when the stage is written. For `comp` it also holds `writtenBuffers`, the buffers the stage writes (`storageBuffers` are then the ones it only reads), and `workGroup`. All are zero for a stage the module does not have.
	- `vertexInputCount() Int32`: how many inputs the vertex stage has, the fields of the struct `vert` takes ("Stages"). Zero when `vert` takes no struct, or the module has no `vert`.
	- `vertexInput(index) GPU.VertexInput`: one of them, counted from 0 in the order the struct declares them, which is also its location. `kind` is what number it is made of (`GPU.NumberKind`: `decimal` for `Num32`, `signed` for `Int32`, `unsigned` for `UInt32`, and `byteUnit` for the bytes of an `RGBA`, each of which stands for 0 to 1), `count` how many of them (1 for a number, 2 to 4 for a vector, 4 for an `RGBA`) and `offset` where the field starts in the struct, in bytes. All are zero for an index that is no input.
	- `vertexInputName(index) Text`: the name of that field, as the struct declares it. Empty for an index that is no input.
	- `vertexSize() Int32`: the size of that struct in bytes.
	- `vertexLayout() Int32`: one number that stands for all of the above, a hash of the name, kind, count and offset of every input. Two shaders give the same number when their inputs are the same, so vertices made for one are checked against another by one comparison. Two different layouts may give the same number, but it is unlikely. It is zero when there are no inputs, and never otherwise.
- **The struct `vert` takes is what the program fills its vertices with.** `vertexInput` and `vertexSize` describe that struct as the program lays it out, so a pipeline made from them reads an array of it as it is: no second description of a vertex is written, and none can disagree with the shader.
- So an engine loads a shader from the module alone: no file name and no count is written by hand, and neither can disagree with the shader.
- The value is a reference to one record of the module, made at its first use and kept until the program ends.
- A type cannot implement `GPU.Shader`.

## Stages

- **A stage is a function of the shader module with the name of the stage**: `vert` for the vertex stage, `frag` for the fragment stage, `comp` for a compute stage ("Compute stages"). A shader has at least one of them, and one function of each name. What follows here is about `vert` and `frag`.
- **A stage takes at most one struct of its inputs, by value. Its fields are the inputs of the stage.**
- **`vert` may also take a `GPU.VertexIndex`**, in any place among its parameters, once: `func vert(vertex Vertex, index GPU.VertexIndex) Surface`. The pipeline fills it: `index.vertex` is which vertex the stage runs for and `index.instance` which instance, both `Int32`. A vertex stage without inputs takes it alone. On `frag` it is an error.
- **A stage gives back what it writes.** `vert` gives back a struct. `frag` gives back a struct, or one number or vector.
- **An input or output is a number or a vector**: `Num32`, `Int32`, `UInt32`, or a type the shader language has as a vector of them (`Vec2`, `Vec3`, `Vec4`). Any other field type is an error.
- **An input of `vert` may also be an `RGBA`**, the color of four bytes of `Ez.Math`. The vertex holds it in its four bytes, and the stage has it as four numbers from 0 to 1.
	- `Color(rgba)` gives them, as a `Color`. A stage does not read or write a part of an `RGBA` (`color.r`): in the program a part is a byte from 0 to 255.
	- It is a field of the struct `vert` takes and nowhere else in a shader: not in a result, not in what `frag` takes, not in a variable or a buffer of the module. `frag` and `comp` do not hold one at all.
- **Each field takes the next location, in the order the struct declares them**, starting at 0, for inputs and for outputs separately.
- **`position` is the exception.** It takes no location.
	- In the result of `vert` it is where the vertex is on screen, in clip space. It is a `Vec4` of `Num32`, and the result must have it.
	- In the parameter of `frag` it is where the pixel is: the position `vert` wrote, as the pipeline hands it on.
- **What `frag` reads at a location is what `vert` wrote there**, with the same type. A mismatch is an error. Giving `frag` the struct that `vert` gives back always matches.
- **`GPU.discard()` in `frag` leaves the pixel as it was**: the stage stops there and writes nothing. In another stage it is an error, and in the program it does nothing.
- **`GPU.writeDepth(depth)` in `frag` gives the pixel a depth of its own**, a `Num32` from 0 (near) to 1 (far), in place of the depth of the triangle: for a surface that is seen deeper than it is drawn. A stage that calls it anywhere, also in a function it calls, keeps the depth of the triangle on every way through it that does not. In another stage it is an error, and in the program it does nothing. A stage that writes its depth runs for every pixel of a triangle, also one that is hidden.
- **`GPU.pixel()` in `frag` gives where on the screen the pixel is**, a `Vec2` counted in pixels from the left and from the top of what is drawn into. It is the middle of the pixel: (0.5, 0.5) for the first. Every triangle that covers a pixel is given the same place for it, which a place worked out from what `vert` gave is not. Also in a function the stage calls. In another stage it is an error, and in the program it gives (0, 0).
- A whole number that goes from `vert` to `frag` is not blended across the triangle: every pixel gets the value of one corner.

## Uniforms

- **A variable of a shader module that a stage reads is a uniform of that stage.** The program hands it to the GPU as the bytes it has in memory.
- **It is a struct** other than a buffer or a texture ("Buffers and textures"). A variable of another type cannot be read by a stage yet.
- **A stage only reads it.** A stage that writes it, itself or through a function it calls, is an error. A function no stage reaches may write it, which is how the program sets it on its own side.
- **Its binding is its position among the uniforms the stage reads**, in the order the module declares them, starting at 0. Each stage counts for itself.
- **Its layout on the GPU must be its layout in memory.** The GPU reads a uniform by the rules of std140: a `Vec3`, a `Vec4`, a matrix and a struct each start on a multiple of 16 bytes, a `Vec2` on a multiple of 8, a struct's size is a multiple of 16, and a `Bool` takes 4 bytes. A vector takes only its own numbers, so a number after a `Vec3` sits in its fourth place, as it does in memory. A struct whose numbers sit at other offsets under those rules is an error, which names the first byte that differs.
- A stage cannot reach a variable of another module. A function of another module is handed what it reads: a uniform as any struct, and a texture as a parameter ("Buffers and textures").

## Buffers and textures

```ez
var models GPU.Buffer<Model>
var albedo GPU.Texture2D

var model = models.get(index.instance)
var color = albedo.sample(surface.uv)
```

- **A variable of the type `GPU.Buffer<T>` is a buffer of records**, which the program hands to the stage whole. A stage reads one record with `get(index)`, an `Int32` from 0, which gives a `T`. `T` is a struct a stage can reach.
	- **A record's layout on the GPU must be its layout in memory**, as for a uniform. The GPU reads the records by the rules of std430, which are the rules above without the two about a struct: a struct starts where its widest part does. A record that differs is an error.
- **A variable of the type `GPU.Texture2D` is a picture with its sampler.** A stage reads it with `sample(at)`, where `at` is a `Vec2` from (0, 0) to (1, 1), which gives a `Vec4`.
- **A variable of the type `GPU.TextureCube` is six pictures with their sampler, the sides of a cube.** A stage reads it with `sample(way)`, where `way` is a `Vec3` of any length from the middle of the cube, which gives the `Vec4` seen along it. It is a texture in every rule below: its binding, and as a parameter.
- **A stage reads them through these functions only.** Reading a part of one (`models.count`) is an error. Only a compute stage writes a buffer, with `set`.
- **`sampleLevel(at, level)` reads a texture at a level the stage names**, a `Num32`: 0 is the picture itself, and each level after it is half as wide and high. Of a `TextureCube` it is `sampleLevel(way, level)`. `sample` lets the GPU choose the level by how fast `at` changes from one pixel to the next, which it cannot know inside a loop or a branch: a read there names its level.
- **A function takes a texture as a parameter**, of either type, and reads it with `sample`: `func blurred(picture GPU.Texture2D, at Vec2) Vec4`. A stage hands it a texture of its module, and the function may hand it on. That is how a function of another module reads a texture, which it cannot reach by name.
	- A texture the stage only hands to a function is one the stage reads, with a binding.
	- A texture is nowhere else: a local, a field or a result that is a texture is an error.
	- A buffer is not handed to a function yet (planned).
- **Each has a binding in the stage that reads it**: the textures first and then the buffers, each kind in the order the module declares them, starting at 0. Uniforms count for themselves.
- **In the program they are ordinary values.** A `Buffer<T>` refers to records in memory and `get` reads one, so a function that reads a buffer runs in the program too. A `Texture2D` or a `TextureCube` has no pixels there, and `sample` and `sampleLevel` give black.
- `resources(stage)` counts each ("The shader as a value").

## Compute stages

```ez
func comp(index GPU.WorkIndex)
{
	var particle = particles.get(index.x)
	particle.position.xyz += particle.velocity.xyz * step.seconds
	particles.set(index.x, particle)
}
```

- **`comp` is run once for each item of the work the program asks for.** It has no inputs and gives nothing back: it reads uniforms, buffers and textures, and writes buffers.
- **It takes a `GPU.WorkIndex`, or nothing.** `index.x`, `index.y` and `index.z` say which item this run is for, each an `Int32` from 0. Any other parameter, or a result, is an error.
- **`buffer.set(index, value)` writes a record.** A buffer the stage calls `set` on is one it writes; the others it only reads. In `vert` and `frag`, `set` is an error.
- **`GPU.Counters` holds counts the items share**: `var drawn GPU.Counters`, a buffer of `UInt32`.
	- `counters.add(index, amount)` adds to a count and gives what it held before. It is whole: when many items add to one count at once, no add is lost, which `get` followed by `set` does not promise.
	- A count and the records it counts are how a stage packs what it keeps, one after another: `kept.set(Int32::drawn.add(0, 1), record)`. The order the records land in is not fixed.
	- `get` and `set` are as on a buffer. A `Counters` the stage calls `add` or `set` on is one it writes. In `vert` and `frag`, `add` is an error, as `set` is.
	- In the program a `Counters` refers to the numbers in memory, and `add` is a plain add.
- **Items are run in groups of 64 along `x`**, which is `workGroup` in `resources(GPU.Stage.comp)`. The program asks for a number of groups, so a stage may be run for an item past the end of its data, and checks its index against a count it is handed.
- **Bindings**: the buffers the stage writes count from 0 among themselves, in the order the module declares them. Textures and the buffers it only reads count together as in the other stages. Uniforms count for themselves.
- A shader module may have `comp` alongside `vert` and `frag`, or alone.

## What a stage can reach

A stage and every function it calls, in any module, are written for the GPU. Each of the following is an error at the place it is written, with the calls that lead there from the stage:

- A 64-bit number, or a number narrower than 32 bits. `Bool` is allowed.
- Text.
- A reference kept in a local or a field (`ref`), a raw pointer, a weak reference, a trait reference, `nil`.
- A type that owns memory (`object`, `entity`, `piece`, `memory`, `error`, a collection), a `union`, and an `enum` (planned).
- A function that calls itself, directly or through others.
- A function that takes a type or a `def` as a parameter (planned).
- A function that can fault or fail: a shader has nowhere to report it.
- A C function, other than the ones a shader language has itself: `sqrt`, `sin`, `cos`, `tan`, `asin`, `acos`, `atan`, `atan2`, `pow`, `exp`, `log`, `log2`, `floor`, `ceil`, `abs`, `min` and `max` of `Num32`. A stage reaches them through the functions of the number itself (`angle.cos()`, `n.max(0.0)`, `n.clamp(0.0, 1.0)`), which is the form to write.
- `break` out of an outer loop from inside an inner one.
- A call that hands one value to two parameters the function changes.

A struct, a function with `me`, an operator, `if`, `for`, `match` on a number, and a call of a generic type's function (`Vec3`, `Mat4`) are all allowed.

## Types and functions the shader language has

```ez
struct V3D<T> @GLSL("vec3")
{
	var me.x|y|z T

	init(x T, y T, z T) @GLSL("vec3") { ... }
	func me.dot(v V3D<T>) T @GLSL("dot") { ... }
	func me * (n T) @GLSL("*=") { ... }
}
```

- **`@GLSL("name")` after a type's name says the shader language has the type itself.** In a stage it is written as `name` and not declared. In the program the attribute means nothing: the type is the struct it is written as.
	- Its fields are read and written as the parts of that type. For a vector (`vec2`, `vec3`, `vec4`) they are `x`, `y`, `z`, `w` in the order the fields are declared. For a matrix (`mat2`, `mat3`, `mat4`) each field is a column, in order.
	- A vector of whole numbers is written as the shader language names it, from the type of its fields: `ivec3`, `uvec3`, `bvec3`.
	- A swizzle of such a type is written as the shader language's own.
- **`@GLSL("name")` after a function's signature says the shader language has the function itself.** The function keeps its body, which is what runs in the program; a stage writes the call as the shader language's and never reads the body. The two must mean the same, which is not checked.
	- A name of letters is a function, called with the receiver first: `v.dot(w)` is `dot(v, w)`.
	- An operator sign is written between its two values, or before its one: `@GLSL("*")` on `me.transform(v)` is `me * v`.
	- An operator sign followed by `=` is for a function that changes its receiver, as the operators of a type do: `@GLSL("*=")`.
	- On an `init` it is the type's own constructor, and the name is the type's. The type must have `@GLSL` as well.
- A function without `@GLSL` is written out for the stage as any other, also when its type has `@GLSL`.
- **Two types with the same `@GLSL` name and the same kind of number are one type to a stage.** A value of one passes as the other where `@autoCast` allows it in the program (`Color` as a `Vec4`), and is written as it is. Any other `@autoCast` between structs is refused in a stage, since it reads the bytes of one type as another.
- `RGBA` is marked `vec4` too, and `Color(rgba)` is all a stage does with one ("Stages").
- The library marks `Vec2`, `Vec3`, `Vec4`, `Color` (a `vec4`), `Mat3` and `Mat4` with their constructors, operators, `dot`, `cross`, `length`, `lerp` and `transform`, and the functions of a number: `abs`, `min`, `max`, `clamp`, `floor`, `ceil`, `sqrt`, `pow`, `exp`, `log`, `log2`, `sin`, `cos`, `tan`, `asin`, `acos`, `atan`.

## What a build writes

- **Each stage is written whole as GLSL** to `bin/cache/<Program>/GLSL/<Module.Path>.<stage>`, as in `Rain.Graphics.Shaders.VertColor.vert`. The text holds every type and function the stage reaches, but for those the shader language has itself ("Types and functions the shader language has").
- **`ez check` reads the stages and reports their errors.** It writes nothing.
- **`ez build` turns each file into SPIR-V** with `glslangValidator`: `bin/Shaders/SPIRV/<Module.Path>.<stage>.spv`. A stage whose text has not changed is not compiled again. When the program no longer has a stage that an earlier build wrote, the build removes that stage's GLSL and SPIR-V; a `.spv` file the build did not make is left alone.
- The tool is found on the `PATH`, or at the path `EZ_GLSLANG` gives. A program with a shader module cannot be built without it.
- The set of a uniform block is the one SDL's GPU API expects: 1 in the vertex stage and 3 in the fragment stage. Textures and buffers are in set 0 in the vertex stage and set 2 in the fragment stage. In a compute stage, textures and the buffers it reads are in set 0, the buffers it writes in set 1 and uniforms in set 2.

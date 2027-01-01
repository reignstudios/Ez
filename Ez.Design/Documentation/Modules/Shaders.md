---
title: Shaders
description: A module that takes `GPU.Shader` is a shader, and its `vert` and `frag` functions run on the GPU.
nav_order: 5057
---

# Shaders

A shader is written in Ez, as a module. `module Name GPU.Shader { ... }` makes the module a shader, and its functions named `vert` and `frag` are the vertex and fragment stages.

## Intent

A shader shares its types and its arithmetic with the program that feeds it, so both are written once, in one language, with one set of rules. A shader module is still a module: the program can call its functions, which is how the example below checks its lighting without a GPU.

## Example

```ez
using Ez.Math

module Lit GPU.Shader
{
	struct Scene { var me.transform Mat4  var me.light Vec4 }
	struct Vertex { var me.position Vec3  var me.normal Vec3 }
	struct Surface { var me.position Vec4  var me.normal Vec3 }

	# What the program hands over: a uniform of each stage that reads it.
	var scene Scene

	func shade(normal Vec3, toLight Vec3) Num
	{
		var amount = normal.dot(toLight) / (normal.length() * toLight.length())
		if amount < 0.0 { return 0.0 }
		return amount
	}

	# The vertex stage. The fields of `Vertex` are its inputs, in order.
	func vert(vertex Vertex) Surface
	{
		var surface Surface
		surface.position = scene.transform.transform(Vec4(vertex.position, 1.0))   # Where the vertex is on screen.
		surface.normal = vertex.normal                                             # Handed on to `frag`.
		return surface
	}

	# The fragment stage. Its result is the color of the pixel.
	func frag(surface Surface) Vec4
	{
		var amount = shade(surface.normal, Vec3(scene.light.x, scene.light.y, scene.light.z))
		return Vec4(amount, amount, amount, 1.0)
	}
}

init main()
{
	# The same function, run by the program.
	IO.print("Facing the light: `Lit.shade(Vec3(0.0, 1.0, 0.0), Vec3(0.0, 2.0, 0.0))`")
}
```

A build writes `Lit.vert` and `Lit.frag` as GLSL and compiles each to SPIR-V in `bin/Shaders/SPIRV`.

## Limits at a glance

- The library's vectors, matrices and number functions are the shader language's own in a stage (`vec3`, `dot`, `v.xyz`). `@GLSL("name")` marks a type or a function of your own the same way.
- The stages are `vert`, `frag` and `comp`. A compute stage takes a `GPU.WorkIndex`, gives nothing back, and writes a buffer with `set(index, value)`. Counts that its items share are a `GPU.Counters`, with `add(index, amount)`.
- Besides uniforms, a module variable can be a `GPU.Buffer<T>`, read with `get(index)`, a `GPU.Texture2D`, read with `sample(at)`, or a `GPU.TextureCube`, the six sides of a cube, read with `sample(way)`. `sampleLevel` reads either at a level the stage names, `GPU.writeDepth(depth)` gives a pixel a depth of its own, and `GPU.pixel()` says where on the screen the pixel is. A function takes a texture as a parameter, so one function of a library reads the texture of any shader. `vert` may take a `GPU.VertexIndex` for the index of its vertex and instance.
- A shader module is handed to a function by its name, `load(Shaders.Unlit)`, where the parameter is a `GPU.Shader`. The function asks it for the file of each stage and what the stage binds.
- The same value describes the struct `vert` takes: `vertexInputCount()`, `vertexInput(index)`, `vertexInputName(index)`, `vertexSize()`, and `vertexLayout()`, one number for all of it. The program fills its vertices with that struct, and a pipeline is laid out from the shader.
- An engine declares its kinds of shader as traits with `GPU.Shader` as their base: `trait LitShader GPU.Shader { func light(normal Vec3) Num ... }`. A module that takes one has each function the kind declares, and gets the ones the kind writes itself.
- An input or output is a `Num32`, `Int32`, `UInt32`, or a `Vec2`, `Vec3` or `Vec4` of them. The struct `vert` takes may also hold an `RGBA`, a color in four bytes, which the stage reads as `Color(vertex.color)`.
- The result of `vert` has a `position` field of `Vec4`.
- A variable a stage reads is a struct, and a stage never writes it.
- A uniform struct must have the same layout on the GPU as in memory. Build it of `Vec4` and `Mat4`.
- A stage reaches no text, no 64-bit number, no reference, no type that owns memory, and no function that calls itself.
- Building a program with a shader needs `glslangValidator`.

## Specification

- [Shaders](../../Specification/Shaders.md): [Kinds of shader](../../Specification/Shaders.md#kinds-of-shader), [The shader as a value](../../Specification/Shaders.md#the-shader-as-a-value), [Buffers and textures](../../Specification/Shaders.md#buffers-and-textures), [Compute stages](../../Specification/Shaders.md#compute-stages), [Types and functions the shader language has](../../Specification/Shaders.md#types-and-functions-the-shader-language-has), [Stages](../../Specification/Shaders.md#stages), [Uniforms](../../Specification/Shaders.md#uniforms), [What a stage can reach](../../Specification/Shaders.md#what-a-stage-can-reach), [What a build writes](../../Specification/Shaders.md#what-a-build-writes)
- [Modules and naming: A module that takes a trait](../../Specification/Modules.md#a-module-that-takes-a-trait)

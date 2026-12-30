---
title: Math
description: The vector, normal, matrix, quaternion and color types of the Ez.Math module.
nav_order: 7120
---

# Math

The module `Ez.Math` has the types for 2D and 3D geometry: vectors, normals, matrices, bases and quaternions. Write `using Ez.Math` to use their names directly.

## Intent

These are the small value types that graphics and game code is made of. They are all `struct` types, so they are copied, kept inline and never allocated.

A normal (`Norm3D`) is a type of its own, apart from a vector (`Vec3`). A function that needs a direction of length one asks for a `Norm3D`, and the conversion that makes one normalizes. A normal passes where a vector is expected; the other way round is written out.

## Example

```ez
using Ez.Math

init main()
{
	var position = Vec3(1, 2, 3)
	var velocity = Vec3(0, 4, 0)

	var next = position + velocity * 0.5        # A new vector. `position` is unchanged.
	position += velocity                        # Changes `position`.
	var back = -velocity

	var distance = next.length()
	var facing = velocity.normal()              # A Norm3D.
	var side = facing.cross(Norm3D.front)
	var bounce = velocity.reflect(Norm3D.up)

	var turn = Quat(Norm3D.up, 1.5708)          # A quarter turn about the Y axis, in radians.
	var turned = turn.transform(Vec3.right)

	var model = Mat4(position, turn)
	var ahead = model.transform(Vec3.front)    # Turned by the matrix. The position is not added.

	IO.print("`distance` `side.x` `bounce.y` `back.y` `turned.z` `ahead.x` `model.w.y`")
}
```

## Types

| Type | Is | Fields |
|---|---|---|
| `Vec2`, `Vec3`, `Vec4` | A vector of `Num` | `x`, `y`, `z`, `w` |
| `Norm2D`, `Norm3D` | A direction of length one | `x`, `y`, `z` |
| `Point2D`, `Point3D` | A position of `Number` (64-bit) | `x`, `y`, `z` |
| `Mat2`, `Mat3`, `Mat4` | A matrix of vectors. In a `Mat4`, `w` holds the position. | `x`, `y`, `z`, `w` |
| `Basis2D`, `Basis3D` | The axes of a rotation or a scale | `x`, `y`, `z` |
| `Quat` | A rotation | `x`, `y`, `z`, `w` |
| `Color` | A color, each part from 0 to 1 | `r`, `g`, `b`, `a` |
| `RGBA` | A color packed in four bytes, each part from 0 to 255 | `r`, `g`, `b`, `a` |
| `Line3D` | A line through a point | `origin`, `direction` |
| `Plane3D` | A plane | `normal`, `offset` |

The vector, normal and matrix names are aliases of generic types (`Vec3` is `V3D<Num>`, `Norm3D` is `N3D<Num>`, `Mat4` is `M4x4<Num>`), so the same types exist for another number type.

## Vectors

| Member | Gives |
|---|---|
| `Vec3()`, `Vec3(n)`, `Vec3(x, y, z)` | Zero, every field `n`, or the fields given |
| `Vec3(v2, z)`, `Vec4(v3, w)`, `Vec3(normal)` | A vector from a smaller one or from a normal |
| `-v` | The opposite vector |
| `v + n`, `v - n`, `v * n`, `v / n` | Each field with a number |
| `v + u`, `v - u`, `v * u`, `v / u` | Field by field with a vector or a normal |
| `dot()`, `dot(v)` | The dot product, with itself or with `v` |
| `cross(v)` | The cross product (a number in 2D) |
| `length()` | The length |
| `normal()` | The direction as a normal |
| `lerp(v, t)` | The blend toward `v` |
| `slerp(v, t)` | The blend along an arc. `Vec2` only. |
| `reflect(normal)` | The mirror image in a surface. `Vec2` and `Vec3`. |
| `reset()` | Sets every field to zero |

The binary operators are written without a return type, so `a + b` gives a new vector and `a += b` changes `a`. See [Operator overloads](../Types/OperatorOverloads.md).

## Named values

Vectors and normals have named values, read through the type: `Vec3.up`, `Norm2D.left`.

| Name | Value |
|---|---|
| `zero`, `one`, `two`, `half`, `neg` | every field 0, 1, 2, 0.5 or -1 |
| `left`, `right` | -1 or 1 on `x` |
| `down`, `up` | -1 or 1 on `y` |
| `back`, `front` | -1 or 1 on `z` (3D and 4D) |

`Mat2.identity`, `Mat3.identity`, `Mat4.identity`, `Basis2D.identity`, `Basis3D.identity` and `Quat.identity` are the values that change nothing.

## Normals

| Member | Gives |
|---|---|
| `Norm3D(v)` | The direction of the vector `v`, with length one |
| `Norm3D.assume(x, y, z)` | A normal from fields that are trusted to have length one already |
| `-n` | The opposite normal |
| `dot(v)`, `dot(n)` | The dot product |
| `cross(v)`, `cross(n)` | The cross product, a vector. `Norm3D` only. |
| `reflect(n)` | The mirror image in a surface. `Norm3D` only. |

## Matrices, bases and quaternions

| Member | Gives |
|---|---|
| `Mat3(x, y, z)`, `Mat4(x, y, z, w)` | A matrix from its vectors |
| `Mat4(position, basis)`, `Mat4(position, quat)` | A placement, with an optional third argument for a scale (a number or a `Vec3`) |
| `Mat4.orthographic(left, right, bottom, top, near, far)` | A projection without perspective |
| `Mat4.perspective(fieldOfView, aspectRatio, near, far)` | A projection with perspective |
| `Mat3.lookAt(position, target, up)`, `Mat4.lookAt(...)` | A matrix that faces `target` from `position` |
| `matrix.transform(v)` | The vector `v` turned and scaled by the matrix. A `Mat4` does not add its position. |
| `matrix.transform(m)` | The two matrices combined |
| `matrix.translate(offset)` | A `Mat4` moved by `offset`, measured along its own axes |
| `Basis3D(x, y, z)`, `Basis3D(quat)` | A basis from its axes or from a rotation |
| `basis.transform(v)`, `basis.transform(n)` | The vector or normal in that basis |
| `basis.orthonormalize()` | The basis with axes of length one at right angles |
| `Quat(axis, angle)` | A rotation of `angle` radians about a `Norm3D` |
| `Quat(x, y, z, w)` | A quaternion from its fields, normalized |
| `Quat(basis)` | The rotation of an orthonormal, right-handed basis |
| `Quat.euler(x, y, z)` | A rotation from three angles |
| `Quat.assume(x, y, z, w)` | A quaternion from fields trusted to be normalized |
| `quat.normal()`, `quat.invert()` | The normalized and the opposite rotation |
| `quat.dot(q)`, `quat.slerp(q, t)` | The dot product, and the blend toward `q` |
| `quat.transform(v)`, `quat.transform(n)` | The vector or normal turned by the rotation |

## Colors

A `Color` has four fields of `Num`: `r`, `g`, `b`, and `a` for how solid it is (1 is solid). It is laid out as a `Vec4`, passes where one is expected, and in a shader it is one.

| Member | Gives |
|---|---|
| `Color()` | Solid black |
| `Color(r, g, b)`, `Color(r, g, b, a)` | A solid color, or one as solid as `a` |
| `Color.gray(level)` | A solid gray |
| `Color(rgba)` | From an `RGBA`: each part from 0 to 1 |
| `Color(v4)` | From a `Vec4`. The other way needs nothing: `var v Vec4 = color` |
| `color.alpha(a)` | The same color, as solid as `a` |
| `color.shade(amount)` | Darker under 1, lighter over 1 |
| `color.mix(other, amount)` | The color between the two: this one at 0, `other` at 1 |
| `color.light()` | How light it looks, from 0 to 1 |
| `a == b` | True when all four fields are the same |

An `RGBA` is the same color packed in four bytes, `r`, `g`, `b` and `a` of `UInt8`: what a pixel of an image holds, and what a vertex keeps where 4 bytes are wanted in place of 16. Arithmetic is done on a `Color`. In a shader it is a field of the struct `vert` takes ([Shaders](../Modules/Shaders.md)).

| Member | Gives |
|---|---|
| `RGBA()` | Solid black |
| `RGBA(r, g, b)`, `RGBA(r, g, b, a)` | A solid color, or one as solid as `a`, each part from 0 to 255 |
| `RGBA(color)` | The nearest to a `Color`. A part under 0 or over 1 becomes 0 or 255 |
| `a == b` | True when all four fields are the same |

Named values, read through the type (`Color.teal`): `clear`, `black`, `white`, `silver`, `slate`, `red`, `green`, `blue`, `yellow`, `cyan`, `magenta`, `orange`, `amber`, `lime`, `teal`, `sky`, `azure`, `cobalt`, `navy`, `mint`, `maroon`, `violet`, `pink`, `brown`.

```ez
var warning = Color.amber
var dim = warning.shade(0.5)
var glass = Color.sky.alpha(0.4)
```

## Lines and planes

| Member | Gives |
|---|---|
| `Line3D(origin, direction)` | A line |
| `line.pointAt(t)` | The point `t` along the line |
| `line.closestPoint(p)` | The point of the line nearest to `p` |
| `Plane3D(point, normal)` | A plane through `point` |
| `plane.signedDistance(point)` | The distance to the plane, negative behind it |
| `plane.project(point)` | The point of the plane nearest to `point` |

## Limits at a glance

- Angles are in radians.
- A vector and a normal of different sizes do not mix in an operator: `Vec2 + Vec3` is an error.
- A normal converts to a vector on its own. A vector becomes a normal only through `Norm3D(v)` or `v.normal()`.
- The module is young. `Mat4.rotate` is declared and does nothing yet, `Ray2D` and `Ray3D` are empty, there is no `Norm4D`, and the constants such as pi are not declared yet.
- The number functions (`Num.sqrt`, `Int.min` and the like) are built into the number types. See [Numbers](../Basics/Numbers.md).

## Specification

`Ez.Math` is library code and has no section of its own. The language rules it relies on:

- [Expressions and operators: Operator overloads](../../Specification/Expressions.md#operator-overloads)
- [Construction and finalization: Named initializers](../../Specification/Construction.md#named-initializers), for `Vec3.up` and `Quat.euler`
- [Type marks and casts: Casts](../../Specification/TypeMarks.md#casts), for `@autoCast` from a normal to a vector
- [Type categories: Type aliases and generic parameters](../../Specification/Types.md#type-aliases-and-generic-parameters)

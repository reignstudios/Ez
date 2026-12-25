---
title: Math
description: The vector, normal, matrix and quaternion types of the Ez.Math module.
nav_order: 7120
---

# Math

The module `Ez.Math` has the types for 2D and 3D geometry: vectors, normals, matrices, bases and quaternions. Write `using Ez.Math` to use their names directly.

## Intent

These are the small value types that graphics and game code is made of. They are all `struct` types, so they are copied, kept inline and never allocated.

A normal (`Norm3D`) is a type of its own, apart from a vector (`Vec3D`). A function that needs a direction of length one asks for a `Norm3D`, and the conversion that makes one normalizes. A normal passes where a vector is expected; the other way round is written out.

## Example

```ez
using Ez.Math

init main()
{
	var position = Vec3D(1, 2, 3)
	var velocity = Vec3D(0, 4, 0)

	var next = position + velocity * 0.5        # A new vector. `position` is unchanged.
	position += velocity                        # Changes `position`.
	var back = -velocity

	var distance = next.length()
	var facing = velocity.normal()              # A Norm3D.
	var side = facing.cross(Norm3D.front)
	var bounce = velocity.reflect(Norm3D.up)

	var turn = Quat(Norm3D.up, 1.5708)          # A quarter turn about the Y axis, in radians.
	var turned = turn.transform(Vec3D.right)

	var model = Mat4x4(position, turn)
	var ahead = model.transform(Vec3D.front)    # Turned by the matrix. The position is not added.

	IO.print("`distance` `side.x` `bounce.y` `back.y` `turned.z` `ahead.x` `model.w.y`")
}
```

## Types

| Type | Is | Fields |
|---|---|---|
| `Vec2D`, `Vec3D`, `Vec4D` | A vector of `Num` | `x`, `y`, `z`, `w` |
| `Norm2D`, `Norm3D` | A direction of length one | `x`, `y`, `z` |
| `Point2D`, `Point3D` | A position of `Number` (64-bit) | `x`, `y`, `z` |
| `Mat2x2`, `Mat3x3`, `Mat4x4` | A matrix of vectors. In a `Mat4x4`, `w` holds the position. | `x`, `y`, `z`, `w` |
| `Basis2D`, `Basis3D` | The axes of a rotation or a scale | `x`, `y`, `z` |
| `Quat` | A rotation | `x`, `y`, `z`, `w` |
| `Line3D` | A line through a point | `origin`, `direction` |
| `Plane3D` | A plane | `normal`, `offset` |

The vector, normal and matrix names are aliases of generic types (`Vec3D` is `V3D<Num>`, `Norm3D` is `N3D<Num>`, `Mat4x4` is `M4x4<Num>`), so the same types exist for another number type.

## Vectors

| Member | Gives |
|---|---|
| `Vec3D()`, `Vec3D(n)`, `Vec3D(x, y, z)` | Zero, every field `n`, or the fields given |
| `Vec3D(v2, z)`, `Vec4D(v3, w)`, `Vec3D(normal)` | A vector from a smaller one or from a normal |
| `-v` | The opposite vector |
| `v + n`, `v - n`, `v * n`, `v / n` | Each field with a number |
| `v + u`, `v - u`, `v * u`, `v / u` | Field by field with a vector or a normal |
| `dot()`, `dot(v)` | The dot product, with itself or with `v` |
| `cross(v)` | The cross product (a number in 2D) |
| `length()` | The length |
| `normal()` | The direction as a normal |
| `lerp(v, t)` | The blend toward `v` |
| `slerp(v, t)` | The blend along an arc. `Vec2D` only. |
| `reflect(normal)` | The mirror image in a surface. `Vec2D` and `Vec3D`. |
| `reset()` | Sets every field to zero |

The binary operators are written without a return type, so `a + b` gives a new vector and `a += b` changes `a`. See [Operator overloads](../Types/OperatorOverloads.md).

## Named values

Vectors and normals have named values, read through the type: `Vec3D.up`, `Norm2D.left`.

| Name | Value |
|---|---|
| `zero`, `one`, `two`, `half`, `neg` | every field 0, 1, 2, 0.5 or -1 |
| `left`, `right` | -1 or 1 on `x` |
| `down`, `up` | -1 or 1 on `y` |
| `back`, `front` | -1 or 1 on `z` (3D and 4D) |

`Mat2x2.identity`, `Mat3x3.identity`, `Mat4x4.identity`, `Basis2D.identity`, `Basis3D.identity` and `Quat.identity` are the values that change nothing.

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
| `Mat3x3(x, y, z)`, `Mat4x4(x, y, z, w)` | A matrix from its vectors |
| `Mat4x4(position, basis)`, `Mat4x4(position, quat)` | A placement, with an optional third argument for a scale (a number or a `Vec3D`) |
| `Mat4x4.orthographic(left, right, bottom, top, near, far)` | A projection without perspective |
| `Mat4x4.perspective(fieldOfView, aspectRatio, near, far)` | A projection with perspective |
| `Mat3x3.lookAt(position, target, up)`, `Mat4x4.lookAt(...)` | A matrix that faces `target` from `position` |
| `matrix.transform(v)` | The vector `v` turned and scaled by the matrix. A `Mat4x4` does not add its position. |
| `matrix.transform(m)` | The two matrices combined |
| `matrix.translate(offset)` | A `Mat4x4` moved by `offset`, measured along its own axes |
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
- A vector and a normal of different sizes do not mix in an operator: `Vec2D + Vec3D` is an error.
- A normal converts to a vector on its own. A vector becomes a normal only through `Norm3D(v)` or `v.normal()`.
- The module is young. `Mat4x4.rotate` is declared and does nothing yet, `Ray2D` and `Ray3D` are empty, there is no `Norm4D`, and the constants such as pi are not declared yet.
- The number functions (`Num.sqrt`, `Int.min` and the like) are built into the number types. See [Numbers](../Basics/Numbers.md).

## Specification

`Ez.Math` is library code and has no section of its own. The language rules it relies on:

- [Expressions and operators: Operator overloads](../../Specification/Expressions.md#operator-overloads)
- [Construction and finalization: Named initializers](../../Specification/Construction.md#named-initializers), for `Vec3D.up` and `Quat.euler`
- [Type marks and casts: Casts](../../Specification/TypeMarks.md#casts), for `@autoCast` from a normal to a vector
- [Type categories: Type aliases and generic parameters](../../Specification/Types.md#type-aliases-and-generic-parameters)

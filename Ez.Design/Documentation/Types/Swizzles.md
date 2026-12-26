---
title: Swizzles
description: Fields declared together, read and written several at once, as in v.xy and v.zyx.
nav_order: 2125
---

# Swizzles

`var me.x|y|z T` declares three fields of one type together. Any of them can then be read at once, in any order, and written at once.

| Written | Is |
|---|---|
| `var me.x\|y\|z T` | the fields `x`, `y` and `z`, declared together |
| `v.zy` | a value made of `v.z` and `v.y` |
| `v.xy = other` | assigns `v.x` and `v.y` |
| `v.xy *= 2` | `v.xy = v.xy * 2` |

## Intent

Vector code reads and writes parts of a vector all the time: the flat part of a position, a color without its alpha, two axes swapped. One line in the type gives every combination, so no type lists them one by one, and nothing is written to say what type `v.xy` has: it is the type that declares two such fields together.

The vectors of the library (`Vec2`, `Vec3`, `Vec4`) declare their fields this way.

## Example

```ez
using Ez.Math

init main()
{
	var position = Vec3(1.0, 2.0, 3.0)

	var flat = position.xy                 # A `Vec2` of `x` and `y`.
	var color = Vec4(position.zyx, 1.0)    # Three fields in another order: a `Vec3`.

	position.xz = flat.yx                  # Writes `x` and `z`.
	color.xyz *= 0.5                       # Scales three of the four fields.

	IO.print("`position.x` `position.z` `color.x`")
}
```

## Limits at a glance

- Each field declared together has a name of one letter.
- The type of a swizzle is found in the module of the type it is read from. It is an error when no type there declares that many fields together, and when two do.
- A swizzle that names a field twice (`v.xx`) can be read and not written.
- A swizzle is written to only after a name or a path of names. After a computed value (`make().xy`) it is read only.
- A swizzle is a value: it cannot be borrowed with `ref`, and a function that changes its receiver is not called on it.

## Specification

- [Type categories: Fields declared together](../../Specification/Types.md#fields-declared-together)

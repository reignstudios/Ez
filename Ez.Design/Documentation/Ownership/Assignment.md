---
title: Assignment
description: What the = sign does, decided by what is on its left - a value, an owner, a reference or a place.
nav_order: 3040
---

# Assignment

`=` assigns the name or place on its left. What that means depends only on what the left side is.

| Left side | `x = v` |
|---|---|
| `var`, `out`, `in` | assigns the value, or replaces the owner |
| `ref`, weak `ref` | re-aims it; never writes through |
| a pointer `T*` | re-aims it |
| a place: `a.b`, `list[i]`, `r[]`, `p[]` | assigns the field, the element or the referred value |

## Intent

One rule for every type category. A `ref` to a number and a `ref` to an object behave the same under `=`: both are re-aimed. Writing to what a reference points at has its own spelling, `x[]`, so the two can never be confused.

## Example

```ez
struct Point
{
	var me.x Int
	var me.y Int
	init(x Int, y Int) { me.x = x  me.y = y }
}

object Node
{
	var me.value Int
	init(value Int) { me.value = value }
}

init main()
{
	var a = Point(1, 2)
	var b = a               # A struct is copied: `b` is independent.
	b.x = 5                 # A field is a place.

	ref r = a
	r = b                   # Re-aims `r` at `b`.
	r[] = Point(7, 8)       # Assigns the value `r` refers to: `b`.
	r.y += 1                # A field through the reference.

	var p Int* = a.x        # A pointer is aimed, like a `ref`.
	p[] = 3                 # `a.x` is 3.

	var node = Node(1)
	node = Node(2)          # Replaces the owner: node 1 is destroyed.

	var list = List<Int>()
	list.add(1)
	list[0] = 4             # An element is a place.
	list[0] += 1
	IO.print("`a.x` `b.x` `b.y` `node.value` `list[0]`")
}
```

## Limits at a glance

- Assignment is a statement and gives no value.
- The compound forms `+=`, `-=`, `*=`, `/=` and `%=` need a place or an owning name on the left. On a `ref` of an inline type, write `r[] += 1`.
- `x[]` is for a `ref` of an inline type and for an instance pointer. A `ref` of a heap type has no `x[]`.
- Replacing an owner destroys the old one once the new value is complete. An `out` or `in` name is the exception and must be emptied first.
- A place the module may not write cannot be assigned, directly or through a `ref`. See [Access](../Modules/Access.md).

## Specification

- [Bindings: Assignment](../../Specification/Bindings.md#assignment)
- [Bindings: `var`](../../Specification/Bindings.md#var), for what replacing an owner does
- [Type marks and casts: Pointer kinds](../../Specification/TypeMarks.md#pointer-kinds), for `p[]`
- [Expressions and operators: Index operator](../../Specification/Expressions.md#index-operator), for `list[i] = item`

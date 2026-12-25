---
title: Const
description: The const qualifier, which protects what a name refers to from being changed through that name.
nav_order: 3120
---

# Const

`const` before a type says that nothing can be changed through this name. It protects the content, not the name: a `const` pointer can still be aimed somewhere else.

## Intent

`const` lets a type hand out its data for reading while keeping the writing to itself. A `Text` does this with its characters: they are a `const` array, which is why a text can be shared safely. The protection follows the data through conversions, so it cannot be lost by accident.

## Example

```ez
struct Holder
{
	var me.items const Int[]
}

func sum(items const Int[], count Int) Int
{
	var total = 0
	for i = Int.countTo(count) { total += items[i] }
	return total
}

init main()
{
	var data Int[] = C.Lib.malloc(3 * C.sizeof(Int))
	data[0] = 1
	data[1] = 2
	data[2] = 3

	var items const Int[] = data        # Adding `const` is implicit.
	var total = sum(data, 3)

	var holder Holder
	holder.items = data                 # The field can be assigned: the content is what is protected.

	var value Int = holder.items[2]     # Reading copies the value. The copy is not `const`.
	value += 1

	var view = holder.items             # An inferred type keeps `const`.
	# view[0] = 9                       Error: writing through `const`.
	# var plain Int[] = view            Error: dropping `const`.

	IO.print("`total` `value` `items[0]` `view[1]`")
	C.Lib.free(data)
}
```

## Limits at a glance

- Adding `const` happens on its own. Dropping it never does: it takes an explicit cast, and only inside `@unsafe` code. See [Unsafe](../C-Interop/Unsafe.md).
- What is reached through a `const` value is `const` too: a member, an element, the result of an index operator.
- A function that changes `me` cannot be called on a `const` value.
- A `const` buffer cannot be passed to a C function whose parameter is writable, such as `C.Lib.free`.
- Known gaps: `const` cannot be written at an inner pointer level, a copy of a `const` struct hands out the plain pointers it holds, and a function called on a `const` value may return a borrow that is not `const`.

## Specification

- [Type marks and casts: Type name qualifiers and marks](../../Specification/TypeMarks.md#type-name-qualifiers-and-marks)
- [Type marks and casts: `const` in conversions](../../Specification/TypeMarks.md#const-in-conversions)
- [Type marks and casts: Casts](../../Specification/TypeMarks.md#casts), for casting `const` away
- [Functions: Receivers (`me`)](../../Specification/Functions.md#receivers-me)

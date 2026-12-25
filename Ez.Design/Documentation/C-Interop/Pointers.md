---
title: Pointers
description: Raw instance pointers and array pointers in Ez, and how to read, write and index through them.
nav_order: 8010
---

# Pointers

A raw pointer is an address with no owner and no checks. Ez has two kinds: `T*` points at one instance, and `T[]` points at an array.

## Intent

Raw pointers exist for C interop and for the inside of types that manage their own memory, such as the library collections. Everywhere else a `ref` or an owner does the job with checks.

The two kinds are the same thing to C and different things to Ez. Keeping them apart means that indexing is only possible where there is an array, and that pointer arithmetic on a single instance, which is almost always a mistake, does not compile.

## Example

```ez
func first(items Int[]) Int { return items[0] }

init main()
{
	var data Int[] = C.Lib.malloc(3 * C.sizeof(Int))
	data[0] = 5
	data[1] = 6
	data[2] = 7

	var p Int* = data[1]            # An element gives its address to an instance pointer.
	var value Int = p               # Reading through it is implicit: 6.
	p[] = 60                        # Writing through it is written `p[]`.
	p[] += 1                        # data[1] is now 61.

	p = data[2]                     # `=` re-aims the pointer. It never stores through.

	var tail Int[] = data[1]        # An array that starts at element 1.
	tail += 1                       # An array pointer can be moved.

	var one Int = 9
	var single = first(one)         # An instance passes as an array of one.

	var raw C.Void* = data          # `Void*` converts to and from any pointer.
	var back Int[] = raw
	var address = UIntPtr::data     # A cast takes the address as a number.

	IO.print("`value` `data[1]` `tail[0]` `single` `back[0]` `address != 0`")
	C.Lib.free(data)
}
```

## Limits at a glance

- **Nothing is checked.** Indexing has no bounds check, and a pointer can outlive what it points at.
- A raw pointer may be `nil` without a `?`, and nothing forces a test before it is used.
- `p = 7` is an error: `=` re-aims a pointer, so the right side needs an address. Write `p[] = 7`.
- `p += 1` on a `T*` is an error that suggests `p[] += 1`. Only a `T[]` can be moved.
- Only a `T[]` can be indexed. An `Int[]` does not convert to an `Int*`; take an element instead: `data[0]`.
- A `Void[]` cannot be indexed, and `p[]` is not available on a `Void*`. Cast to a typed pointer first.
- A pointer to `const` data (`const T[]`) cannot be written through. See [Const](../Ownership/Const.md).

## Specification

- [Type marks and casts: Raw pointers](../../Specification/TypeMarks.md#raw-pointers-t-and-t)
- [Type marks and casts: Pointer kinds](../../Specification/TypeMarks.md#pointer-kinds)
- [Bindings: Assignment](../../Specification/Bindings.md#assignment), for `=` and `x[]`
- [Type marks and casts: Type name qualifiers and marks](../../Specification/TypeMarks.md#type-name-qualifiers-and-marks), for how marks combine

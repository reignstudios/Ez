---
title: Unsafe
description: The @unsafe attribute, which switches off ownership checks on a binding or allows a function to cast const away.
nav_order: 8050
---

# Unsafe

`@unsafe` marks the places where the programmer takes over from the compiler. On a variable or a field it switches off the ownership checks and the automatic cleanup. On a function it allows the body to cast `const` away.

## Intent

Some code cannot be checked: a slot that is sometimes full and sometimes empty, a buffer that is read-only to the world and writable to its owner. `@unsafe` lets such code be written, and makes it easy to find. A reviewer can search for the attribute and read only those places with full attention.

It is narrow on purpose. It covers one binding or one body, and it says nothing to callers.

## Example

```ez
object Item
{
	var me.id Int
	init(id Int) { me.id = id }
}

object Slot
{
	var me.item Item @unsafe            # Not destroyed with the slot, and not tracked.
	var me.full Bool

	init(in item Item)
	{
		me.item = take item
		me.full = true
	}

	fini()
	{
		if me.full { free me.item }     # The type tracks the field itself.
	}

	func me.release() out Item
	{
		me.full = false
		return take me.item             # Moves out of a field that is not optional.
	}
}

piece Table
{
	var me.items const Int[]            # Read-only to everyone who reads the field.
	var me.count Count

	init(count Count)
	{
		var items Int[] = C.Lib.malloc(count * C.sizeof(Int))
		for i = Count.countTo(count) { items[i] = Int::i }
		me.items = items
		me.count = count
	}

	func me.double() @unsafe
	{
		var items Int[] = Int[]::me.items       # Dropping `const` needs `@unsafe`.
		for i = Count.countTo(me.count) { items[i] = items[i] * 2 }
	}

	fini() @unsafe { C.Lib.free(C.Void*::me.items) }
}

init main()
{
	var slot = Slot(Item(2))
	var item = slot.release()

	var table = Table(4)
	table.double()
	IO.print("`item.id` `table.items[3]`")
}
```

## Limits at a glance

- An `@unsafe` owning field is not destroyed with its instance, and assigning to it drops nothing. The type's own code, usually its `fini`, must do both.
- An `@unsafe` owning local is not cleaned up at scope exit.
- The attribute does not make a type accept `nil`. A field that may be empty still needs its own flag, or a `?`.
- On a function it covers that body only. A function called from unsafe code is checked as usual.
- It does not switch off bounds checks or type checks. Raw [pointers](Pointers.md) are unchecked with or without it.

## Specification

- [Bindings: Definite assignment, `@unsafe` and global facts](../../Specification/Bindings.md#definite-assignment-unsafe-and-global-facts)
- [Type marks and casts: Casts](../../Specification/TypeMarks.md#casts), for casting `const` away
- [Type marks and casts: `const` in conversions](../../Specification/TypeMarks.md#const-in-conversions)

---
title: In and out
description: Moving ownership between functions with out locals and results and in parameters.
nav_order: 3030
---

# In and out

`out` declares an owner that is going somewhere. An `out` local or an `out` result owns its value and must hand it on. `in` is the same thing on a parameter: the function receives ownership from its caller.

## Intent

Ownership that moves must be visible at every step. A `var` cleans up silently, which is right for a value that stays put. A value that travels is marked where it is made (`out`), where it is received (`in`) and where it moves (`take`), and it is never cleaned up behind your back: the compiler makes you say what happens to it. Choose `out` over `var` when the value is built to be given away.

## Example

```ez
object Fruit
{
	var me.kind Text
	init(kind Text) { me.kind = kind }
}

func grow(kind Text) out Fruit              # Returns an owner.
{
	return Fruit(kind)
}

func relabel(in fruit Fruit, kind Text) out Fruit    # Receives one and returns it.
{
	fruit.kind = kind
	return take fruit
}

func discard(in fruit Fruit) { free fruit }  # Receives one and destroys it.

init main()
{
	out apple = grow("apple")
	out pear = relabel(take apple, "pear")   # `apple` cannot be used after this.

	var kept = take pear                     # A `var` takes over: cleanup is automatic again.

	out spare = grow("plum")
	discard(take spare)
	IO.print(kept.kind)
}
```

## Limits at a glance

- An `out` local or `in` parameter must be taken or freed on every path before its scope ends. Leaving one is a compile error.
- It is not dropped on assignment either. Take or free it before assigning it again.
- `in` and `out` are for the owning types: `object`, `memory`, `error`, `piece` and `tuple`. A `struct` is copied, and an `entity` is never owned by a name.
- They live on the stack. A field is never `in` or `out`, except an `out` field of a `tuple`.
- A `piece` or `tuple` is borrowed unless `in` or `out` is written, and an optional (`T?`) `piece` or `tuple` cannot be `in` or `out`.

In a generic type, `in item Item` moves an owner when `Item` is an owning type and passes a plain value otherwise. See [Generics](../Types/Generics.md).

## Specification

- [Bindings: `out`](../../Specification/Bindings.md#out)
- [Bindings: Function parameters and return bindings](../../Specification/Bindings.md#function-parameters-and-return-bindings)
- [Ownership operations: `copy`, `take` and `free`](../../Specification/Ownership.md#copy-take-and-free)

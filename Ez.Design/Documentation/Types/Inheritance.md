---
title: Inheritance
description: Extending a type with a base type, and using the derived type where the base is expected.
nav_order: 2150
---

# Inheritance

A type extends another by naming it after its own name: `object Dog Animal`. The derived type gets the base's fields, functions and operators, and can be used wherever the base is expected.

## Intent

Inheritance in Ez is for sharing data and code between related types. It is deliberately one-way: a `Dog` can be treated as an `Animal`, and an `Animal` can never be turned back into a `Dog`. There is no downcast by design. Code that needs to ask "which kind is this?" is what [traits](Trait.md) are planned for.

## Example

```ez
object Animal
{
	var me.name Text

	init(name Text) { me.name = name }

	func me.describe() { IO.print("`me.name` is an animal") }
}

object Dog Animal
{
	var me.trick Text

	init(name Text, trick Text)
	{
		me.base(name)               # Runs the base `init`.
		me.trick = trick
	}

	func me.perform() { IO.print("`me.name` can `me.trick`") }
}

func introduce(animal Animal) { animal.describe() }

init()
{
	var rex = Dog("Rex", "sit")

	rex.describe()                  # Inherited.
	rex.perform()
	introduce(rex)                  # A `Dog` is accepted as an `Animal`.
}
```

## Limits at a glance

- There is no downcast: a value known as the base type cannot be converted to a derived type.
- A type has at most one base.
- Give a type a base of its own category. A `piece` can only inherit from a `piece`, only a `tuple` can inherit from a `tuple`, and a `memory` type has no base and is no base.
- Finalizers run from the derived type to the base. See [Finalizers](Finalizers.md).
- Whether a derived type may replace a function of its base is not decided yet. Give functions distinct names.

## Specification

- [Type categories: Inheritance](../../Specification/Types.md#inheritance)
- [Construction and finalization: Constructors and base initialization](../../Specification/Construction.md#constructors-and-base-initialization)

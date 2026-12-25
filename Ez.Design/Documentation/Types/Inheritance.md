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

init main()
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
- A base has the category of its derived type: an `object` extends an `object`, an `entity` an `entity`. A `tuple` may also extend a `piece`, and a `memory` type has no base and is no base.
- A derived `object` is borrowed where its base is expected, but never owned as its base: `var kept Base = Derived()` is an error, as is giving one to an `in Base` parameter or a `List<Base>`.
- A derived `entity` cannot be passed to a function that frees its base-typed parameter, nor call a base function that frees `me`. Free it through its own type. A reference read from a field cannot be freed when its type has derived types.
- Finalizers run from the derived type to the base. See [Finalizers](Finalizers.md).
- A derived type cannot declare a function its base has with the same parameters. Give it another name, and call the inherited one from it if needed.

## Specification

- [Type categories: Inheritance](../../Specification/Types.md#inheritance)
- [Construction and finalization: Constructors and base initialization](../../Specification/Construction.md#constructors-and-base-initialization)

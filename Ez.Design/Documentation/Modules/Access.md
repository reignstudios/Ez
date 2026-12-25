---
title: Access
description: Who may read and write a field or a global, and the three attributes that change it.
nav_order: 5040
---

# Access

Anyone can read a field. Only the module family that declares it can change it. The same holds for a module-level `var`.

| Marked | Declaring module | Its child modules | Its sibling modules | Everyone else |
|---|---|---|---|---|
| (nothing) | write | write | write | read |
| `@public` | write | write | write | write |
| `@private` | write | write | nothing | nothing |
| `@hidden` | write | nothing | nothing | nothing |

## Intent

Reading a field is harmless and writing one can break what the type relies on. With this default a type needs no getter functions, and it still keeps control of its own state: everyone else changes it through the type's functions.

## Example

```ez
module Bank
{
	object Account
	{
		var me.owner Text @public       # Anyone may write.
		var me.balance Int              # Anyone may read.
		var me.pin Int @hidden          # Only this module sees it.

		init(owner Text)
		{
			me.owner = owner
			me.balance = 0
			me.pin = 1234
		}

		func me.deposit(amount Int) { me.balance += amount }
		func me.check(pin Int) Bool { return me.pin == pin }
	}
}

init main()
{
	var account = Bank.Account("Bob")
	account.deposit(5)                  # Changes the balance through the type.
	account.owner = "Robert"            # Allowed: `@public`.
	IO.print(account.balance)           # Allowed: reading.

	# account.balance = 100             Error: read-only outside its module family.
	# IO.print(account.pin)             Error: the field is not visible here.

	if account.check(1234) { IO.print("`account.owner` may withdraw") }
}
```

## Limits at a glance

- The fields of a `struct`, a `union` and an `aspect` are `@public` unless marked otherwise.
- Changing a part of an inline field is changing the field: `circle.center.x = 1` writes `circle.center`, and so does a call that changes it.
- A field that holds a heap type is different: `a.child.value = 1` only reads `a.child`.
- Modules of different packages are never siblings. A program reads `list.count` and cannot assign it.
- An attribute goes after the type, a declaration takes at most one, and they do not apply to a local or a `def`.
- An [extension](../Types/Extensions.md) written in another module has the access of that module, not of the type.

## Specification

- [Modules and naming: Field and variable access](../../Specification/Modules.md#field-and-variable-access)
- [Modules and naming: What counts as a write](../../Specification/Modules.md#what-counts-as-a-write)
- [Modules and naming: Compiler-made code](../../Specification/Modules.md#compiler-made-code), with the gap that is not covered yet

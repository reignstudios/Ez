---
title: Strict
description: Strict and Relax - holding a module to writing every copy and every move, from its configuration file or the command line.
nav_order: 3075
---

# Strict

`Strict` in the configuration file of a module turns off what the compiler does for it without being asked: the automatic copy of a `Text`, of every `@autoCopy` type, and the implied `take`. `Relax` turns them back on for a module inside.

## Intent

A `Text` is copied for you where another owner takes it, and that is nearly always what you want. The copy is one count up, and one count down when the copy is dropped. In a library that count can be paid for nothing. A function that stores a text it was lent copies it; when the caller made that text for the call alone, the caller drops it right after. Had the parameter been `in`, the text would have moved into its place and nothing would have been counted. Nobody sees this in the source.

With `Strict = Text` the hidden copy is an error, and the writer of the function chooses: `copy`, or an `in` parameter. A library is locked down once, at its root, and the programs that use it stay as care-free as they were. The Ez library and Rain are held to `Text`.

## Example

`Game.ini`, beside `Game.z`:

```ini
[Ez]
Strict = Text, Move
```

```ez
object Player
{
	var me.name Text @public
	init(in name Text) { me.name = take name }      # Handed over, and `Move` asks for the `take`.
	func me.rename(name Text) { me.name = copy name }   # A borrow: `Text` asks for the `copy`.
}

init main()
{
	var name = Text("Ann")
	var ann = Player(copy name)         # The copy is counted here, where it is written.
	var bob = Player("Bob")             # A literal costs nothing, so nothing is asked.
	out title = "Sir " + name           # A new text has no other owner.
	bob.rename(title)
	var kept = take title               # `var kept = title` would move it by name alone.
	IO.print("`ann.name` `bob.name` `kept`")
}
```

A folder of scripts inside the game goes back to the easy rules with `Relax = All` in `Game/Scripts.ini`.

## Limits at a glance

- The rules are `Text`, `Copy` (every `@autoCopy` type, `Text` included), `Move` and `All`.
- A rule holds for the module and the modules in it. It never reaches a module that uses it.
- `-strict`, `-strictText`, `-strictCopy`, `-strictMove` and their `-relax` forms decide the rules for the modules of the program that set none. They do not reach a library.
- A `return` of a local needs no `take`.
- Nothing changes at run time. A rule only refuses to compile what is not written out.

## Specification

- [Ownership operations: Strict rules](../../Specification/Ownership.md#strict-rules-strict-and-relax)
- [Ownership operations: `copy`, `take` and `free`](../../Specification/Ownership.md#copy-take-and-free), for the automatic copies and the implied `take`
- [Modules: Configuration files](../../Specification/Modules.md#configuration-files)

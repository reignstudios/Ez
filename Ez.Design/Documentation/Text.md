---
title: Text
description: Immutable text, how it is shared and built, and the tools around it.
nav_order: 9
---

# Text

`Text` holds characters and their count. A text literal is a `Text`.

```ez
var name = "Bob"
IO.print(name)
if name.count == 3 { IO.print("short") }
```

## Writing values into a text

Put a value between backticks inside a literal, and it is written into the text.

```ez
var name = "Bob"
var age = 45

IO.print("Hello `name`!")                    # Hello Bob!
IO.print("`name` is `age + 1` next year")    # Bob is 46 next year
IO.print("Adult: `age >= 18`")               # Adult: true
```

Anything that fits on the line can go between the backticks: a name, a field such as `bob.name`, a call, a sum. The one thing that cannot is another text literal. Give that a name first.

This is the `+` chain from "Joining" below, written a shorter way. `"Hello `name`!"` means `"Hello " + name + "!"`, so numbers, characters and `Bool` values convert on their own, and your own types do too once they have a conversion.

It only happens in a literal. A text you read from a file or built yourself is never searched for backticks.

To write a backtick itself, escape it, or switch the whole literal off with a prefix:

```ez
IO.print("Use \`name\` here")    # Use `name` here
IO.print(p"Use `name` here\n")   # p: plain. Escapes work, backticks are just characters.
IO.print(r"C:\new\`name`")       # r: raw. Every character is taken as written.
```

A literal with values in it is built when the program runs, so it cannot be a `def`, a `match` case or a global's starting value. Use `r"..."` or `p"..."` there.

## Printing

```ez
IO.print("One line")              # writes the text and ends the line
IO.write("No line end")           # writes exactly the text
IO.printf("%5.2f\n", ratio)       # C's printf, for its formats
```

`IO.print` and `IO.write` take a text, so anything that converts to one can be printed directly: `IO.print(count)`. A `%` in the text is just a character. `IO.printf` reads a C format, and for that reason it does not accept a literal with values between backticks.

## A text never changes

The characters of a text are never written once it exists. Changing a variable gives it a new value; it does not change the old characters. This is what makes a copy cheap: `copy` does not duplicate the characters, it shares them, and the characters are released when the last holder lets go.

```ez
var first = Text("Hello")
var second = copy first   # Shares the characters. One counter goes up.
second += ", world"       # `second` has a new value. `first` is still "Hello".
```

A literal lives in the program itself. It is never counted and never freed, so passing and copying literals costs nothing.

## Passing and keeping

A `Text` parameter borrows: the function reads the caller's text and nothing is copied or counted.

```ez
func greet(name Text)
{
	IO.print("Hello, " + name)
}
```

A function that keeps the text needs a value of its own. Just assign it. A text is copied for you wherever an owner takes one that already has an owner, because that copy is a single increment.

```ez
object Person
{
	var me.name Text
	init(name Text) { me.name = name }   # Shares the caller's characters.
}

var bob = Person("Bob")      # A literal costs nothing at all.
var label = bob.name         # Another holder of the same characters.
names.add(bob.name)          # And another.
```

You can still write `copy` to make the sharing visible, and it means the same thing. An `in` parameter, or an `out` local, hands its text over instead of sharing it, which saves even the increment.

```ez
init(in name Text) { me.name = name }   # The caller's text moves in. Nothing is counted.
```

This is special to `Text`. Types whose copy does real work still ask for `copy`, so that the cost is always in view.

## Joining

`+` joins texts into a new one. A whole chain is built in one buffer of the right size, and literals next to each other are joined when the program is compiled.

```ez
var line = "Name: " + name + " (" + count + ")"
```

Numbers, characters and `Bool` values (as `true` or `false`) convert on their own inside a chain, as long as the chain starts with a text. Your own types can do the same with a conversion (see [Types](Types.md), "Conversions").

`+=` appends. A text that holds its characters alone grows in place, so appending in a loop is cheap.

```ez
var list = Text()
for i = Int.countTo(10) { list += "item " + i + "\n" }
```

A new text does not need a variable when it is used straight away: as an operand, as an argument to a function that only reads it, or behind a `ref`.

## Searching, changing case, reading numbers

```ez
var line = Text("key=value")
var at = line.find("=")              # 3, or -1 when it is not there.
if line.startsWith("key") { }
if line.endsWith("value") { }
if line.contains("=") { }

var value = line.slice(4, 5)         # A new text: "value".
var loud = value.toUpper()           # "VALUE". `toLower` is its partner.

var input = Text("42")
var count = input.toInt() !? 0       # Fails when the text is not a whole number.
var ratio = line.toNum() !? 0.0      # Not a number, so the value after `!?` is used.
```

`toUpper` and `toLower` change the letters `a` to `z` only.

`view(start, count)` gives a `TextView`: a pointer and a count into the text, with nothing copied. A view is a borrow. Use it while the text it came from is unchanged, and call `toText()` on it when you need to keep the characters.

## TextBuilder

`TextBuilder` is the mutable tool. It holds its buffer alone, so it is edited in place. Reach for it to edit in the middle, to reuse one buffer for many texts, or to build a text in many steps.

```ez
var builder = TextBuilder()
builder.append("Hello world")
builder.insert(5, ",")
builder.set(0, 'J')
builder.remove(7, 5)
builder.add('!')

var copied = builder.toText()   # A copy. The builder keeps its characters.
var moved = builder.take()      # Hands the buffer over without copying. The builder is empty again.
```

`clear()` empties a builder and keeps its buffer, which is how one builder serves a whole loop. A `copy` of a builder duplicates the characters, since each builder must hold its own.

## Working with C

A `Text` passes to a C function that takes `const C.Char*`, and its characters always end with a NUL. A literal passes as a plain C literal. The other direction is explicit: `Text(cstring)` copies a C string into a new text. A text does not convert to a writable `C.Char*`, because its characters may be shared.

## Things to know

**A borrow follows the variable, not the value.** A `ref` to `bob.name` sees the new name after `bob.name` is assigned. The old characters are gone, not changed. This is safe, and it is how every `ref` behaves, but it is not a snapshot. To keep the value as it is now, `copy` it.

```ez
ref current = bob.name
var before = copy bob.name
bob.name = "Robert"
# `current` reads "Robert". `before` still reads "Bob".
```

**A `ref` to a list item does not survive the list growing.** `ref t = names[i]` points into the list's item array, and `names.add(x)` may move that array. Inside one function the compiler refuses a use of `t` after such a call; index the list again instead.

```ez
ref first = names[0]
names.add(Text("new"))
IO.print(first)          # Error: `add` may have moved the items.
first = names[0]         # Aim it again, then use it.
```

The compiler does not see through a call. If you pass the list to a function that grows it, or keep the `ref` from `first()`, `last()` or a loop, the same care is yours to take. This holds for every collection that stores its items inline, not only for text.

**Write to a borrowed text with `[]`.** A `Text` parameter is a reference to the caller's text, so `=` would re-aim it. A function that changes its caller's text writes `text[] += "more"`.

# Expressions and operators

Part of the [Ez language specification](../Overview.md).

## Literals

- Integer and decimal literals: see [Numerics.md](Numerics.md).
- Text literals are written in double quotes (`"ABC"`); character literals in single quotes (`'A'`). A text literal is a `Text` with static storage, see [Types.md](Types.md#text). Where a `C.Char` pointer is expected it is a plain C string literal.
- **Escapes**: a backslash escapes the next character. `\"` is a quote in a text literal and `\'` one in a character literal; a backslash before a backtick is one backtick; `\\`, `\n`, `\t` and the other C escapes mean what they mean in C. A literal ends on the line it starts on.
- **Formatted text**: a text literal with an unescaped backtick is a formatted text, written ``"Hello `name`!"``. Each pair of backticks holds an expression, and the literal is the `+` chain ``"Hello " + (name) + "!"`` ([Types.md](Types.md#text)).
- **Literals in a row**: text literals written directly after one another, with only whitespace or a line end between them, are one literal: `"foo" "bar"` is `"foobar"`. A long text is written over several lines this way. Each piece keeps its own form, so a raw piece (`r"..."`) can stand beside a plain one, and an escape never reaches into the next piece. Plain pieces alone give a literal, which is accepted where a compile-time value is required; with a formatted piece among them the whole is one formatted text. Two places read one literal only: the values of a `match` case, which whitespace separates (`"a" "b" { }` is two values), and the message of a `fatal`.
- **Prefixes**: a lower-case letter directly before the opening quote, with no space. `r"..."` is raw: every character is taken as written, so a backslash is a backslash and a backtick is a backtick. `p"..."` is plain: escapes are read, and a backtick is a backtick. Any other letter before a quote is a name followed by a literal, as is a prefix letter followed by a space.
- `true` and `false` are the `Bool` values. `nil` is the empty value of an optional (`T?`), weak (`T!`) or raw pointer binding.

## Operators

Listed from lowest to highest precedence. Operators on one row share a level.

| Level | Operators | Associativity | Meaning |
|---|---|---|---|
| 1 | `=` `+=` `-=` `*=` `/=` `%=` | right | assignment and compound assignment |
| 2 | `!?` `!!` `??` | left | fail, fault and invalid-value handlers ([Errors.md](Errors.md)) |
| 3 | `or` | left | logical or; the right side is evaluated only when needed |
| 4 | `and` | left | logical and; the right side is evaluated only when needed |
| 5 | `==` `!=` `<` `>` `<=` `>=` | left | comparison |
| 6 | `|` `&` | left | bitwise or, bitwise and |
| 7 | `+` `-` | left | addition, subtraction |
| 8 | `*` `/` `%` | left | multiplication, division, remainder |
| 9 | `Type::operand` | | cast ([TypeMarks.md](TypeMarks.md)) |
| 10 | `.` `()` `[i]` `[]` | left | member access, call, indexing, value of a reference |

- Unary `-` negates a number. Unary `!` negates a condition ([ControlFlow.md](ControlFlow.md), "Conditions").
- Parentheses override precedence.
- Assignment is a statement-level operation. `=` assigns the binding or place on its left: a `ref` or pointer is re-aimed, and the value it points at is written `x[]` ([Bindings.md](Bindings.md), "Assignment"). What an assignment does to an owner it replaces is specified there too.
- An empty index, `x[]`, is the value a pointer or a `ref` of an inline type points at ([TypeMarks.md](TypeMarks.md), "Pointer kinds"). It cannot collide with an index operator, which takes exactly one index.
- Result types of the built-in arithmetic and bitwise operators are specified in [Numerics.md](Numerics.md).
- Operands are evaluated left to right, each once ([CallingConventions.md](CallingConventions.md)).

## Operator overloads

A type declares an operator as a member function whose name is the operator symbol:

```Ez
struct Vec2
{
	var me.x Num
	var me.y Num

	init(x Num, y Num) { me.x = x  me.y = y }

	func me - () Vec2 { return Vec2(-me.x, -me.y) }                              # unary
	func me + (other Vec2) Vec2 { return Vec2(me.x + other.x, me.y + other.y) }  # binary
}
```

- `+` and `+=` on `Text` are built in: see [Types.md](Types.md#text).
- `func me <op> (other T) Result { ... }` declares a binary operator; `func me - () Result { ... }` declares unary minus. `<op>` is one of `+`, `-`, `*` and `/`. The index operator `[]` is described below.
- **A binary operator without a return type changes `me`**: `func me + (n Num) { me.x += n  me.y += n }`. Its result is a value of the declaring type.
	- `a + n` runs the body on a copy of `a` and gives the copy; `a` is unchanged.
	- `a += n` runs the body on `a` itself.
	- The library's vector types (`Ez.Math`) are written this way. Unary minus has no such form and always declares its return type.
- Overloaded operators use the same precedence and associativity as the built-in ones, and their declared return type.
- Operators may be overloaded on the right-hand type (`me * (n Num)` and `me * (v Vec2)`).
- Derived types inherit base operators ([Types.md](Types.md), "Inheritance").
- `struct` is planned to be the only category that allows mathematical operators ([Types.md](Types.md)). See the note below.
- Operator overloads must be total ([Errors.md](Errors.md)).

### Equality

`==` and `!=` compare two values. What they compare depends on the type:

- A number, a `Bool` and an `enum` compare by value, and a `Text` by its characters.
- A reference compares as the instance it refers to: an optional (`Thing?`), a weak reference (`Thing!`), a pointer, and a binding of trait type.
- An `object` or `entity` compares as the instance, unless its type declares `==`.
- A `struct` or `piece` that declares no `==` compares field by field, when every field compares: a number, a `Bool`, an enum, a `Text`, a field of an `object` or `entity` type (compared as the instance, also when optional or weak), or a `struct` or `piece` that compares this way.
	- It must have no base type and at least one field. These fields rule it out: a pointer or array (`*`, `[]`), a `union`, a binding of trait type, a `tuple`, and a field whose type declares its own `==`. The library collections hold a pointer, so a type with a `List` field declares its own `==`.
- Any other `struct` or `piece`, and a `tuple` or `union`, compares only when its type declares `==`. Without one, `a == b` is an error that names the declaration to write.
- **Declaring it**: `func me == (other T) Bool { ... }`, a member function with one borrowed parameter and the result `Bool`. `a == b` calls it, and `a != b` is its opposite; `!=` is never declared. The parameter may be of another type, and a derived type inherits it.
- A value compared with `nil`, and two values of which one is a reference, are compared as references, not through a declared `==`.
- **In generic code**, two values of a type parameter compare only when the parameter is constrained to `Equal`, or to `Numeric`. `Equal` is the trait of the library that declares `func me == (other Me) Bool` ([Types.md](Types.md), "`trait`").
	- These are `Equal` with no `impl`: numbers, `Bool`, enums, `Text`, every reference, a `struct` or `piece` that compares field by field, and an `object` or `entity` that declares no `==` (compared as the instance).
	- A type that declares `==` is `Equal` when it says so, `impl Point as Equal { }`. An `object` that declares `==` and has no such `impl` is rejected as a type argument, so generic code never compares it another way than `==` does.
	- Each specialization calls its type's `==` directly, or compares the values where the type has none.

### Index operator

A type declares what `value[index]` means with a member function named `[]`:

```Ez
piece Box<Item>
{
	var me.items Item[]
	var me.count Count

	func me [](index Count) ref Item
	{
		if index >= me.count { fatal "Index out of bounds." }
		return me.items[index]
	}
}

var box = Box<Int>(3)
box[1] = 5              # stores through the `ref` result
var x = box[1] + 1
```

- `func me []=(index Count, in item Item) { ... }` declares the **index setter**, the counterpart for `value[index] = item`. It takes a `Count` index and the value to store, under any parameter binding, and has no return type. A type declares at most one, with or without an index operator beside it.
	- A plain assignment `value[index] = item` calls the setter when the type declares one. Without a setter it stores through the index operator's `ref` result.
	- The setter is the place to destroy what the slot held, so a type that owns its items declares one: `list[i] = Obj()` moves the new owner in through `in item` and the setter frees the old one.
	- Reads and compound assignments (`value[index] += 1`) use the index operator, not the setter.
- `func me [](index Count) Result { ... }` declares the index operator. It takes exactly one `Count` parameter and must declare a return type, which may be any type and may carry a binding (`ref T`). A type declares at most one.
- `value[index]` calls the operator when the type of `value` has no pointer marks and declares one, in the type or in a base. A pointer or array (`T[]`, a flexible member) is always indexed directly ([TypeMarks.md](TypeMarks.md)), so in `boxes[1][2]` with `boxes Box<Int>[]` the first index is raw and the second calls the operator.
- The index follows the rules of an ordinary `Count` argument: a signed integer needs an explicit `Count::value`.
- The expression has the operator's return type. With a `ref` result it names the element itself, so it can be assigned, compound-assigned, bound to a `ref`, and used as a receiver (`box[1].x = 4`). With a by-value result it is a temporary.
- Storing through the operator follows the rules of its receiver: `box[i] = value` is an error when `box` is `const`.
- A fresh owner cannot be stored through the operator (`objects[0] = Obj(1)`), because nothing would destroy the owner it replaces ([Bindings.md](Bindings.md), "Fresh owners"). A type that owns its elements declares an index setter for that.
- The index operator is the checked way to reach an element: the declaring type is responsible for the bounds check. Raw array indexing stays unchecked.

> **Review:** the form without a return type is described above from what the compiler does today (checked with a `struct`). Still to decide: whether it is meant for `struct` only, what `a += n` means for an operator that declares a return type, and whether unary minus should get the same form (`TODO.md`).

> **Review:** which categories may declare mathematical operators? The plan is `struct` only. Today the compiler accepts an operator declaration on other categories too (an `object` or a `piece`), and `Text`, a `piece`, has the built-in `+` and `+=`.

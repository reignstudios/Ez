# Plan: formatted text literals, and `IO.print` / `IO.write` / `IO.printf`

Status: **implemented**, phases 1 to 5. Kept for review; the rules now live in `Ez.Design/Specification` (`Expressions.md`, `Types.md`, `CInterop.md`).

What differs from the text below, as decided in the thread after it was written: both prefixes exist (`r"..."` raw, `p"..."` plain); one backtick is written as a backslash and a backtick; and the guard for `printf` formats is the function attribute `@noFormat`, not a rule about variadic functions. `IO.write` uses `printf("%.*s")`, since `C.IO.stdout` is not declared.

## 0. Goal

A text literal that contains backtick marks is a formatted text. The marks hold expressions, and the literal means the same as the `+` chain written by hand.

```Ez
var name = "Bob"
var age = 45

IO.print("Hello `name`!")                 # Hello Bob!
IO.print("`name` is `age + 1` next year") # Bob is 46 next year
IO.print(r"Hello `name`!")                # Hello `name`!
```

1. `"Hello `name`!"` is exactly `"Hello " + (name) + "!"`. There is no format function and no new rule for conversions: an operand that is not a `Text` converts through the `@autoInit` conversion in view, as in any chain.
2. It applies to literals only. A text held in a variable, read from a file or built at run time is never scanned.
3. A prefix opts out. `r"..."` is taken as written.
4. `IO.print` and `IO.write` take a `Text`. The C format function gets its real name, `IO.printf`.

## 1. Decided in the thread

- Formatting is the default for a literal with backticks; raw is the opt-in. Backticks were chosen because they read as "a reference to a name" in prose.
- A formatted literal is a new text, not a literal. It is refused where a constant is required. Syntax colouring makes the difference visible.
- No separate literal parser. The parser carries a context flag while it is between two backticks and runs its normal expression parsing there, stopping only at the problem points (a double quote).
- No look-ahead. A prefix letter is recognised by the lexer when the very next character is `"`, and it is whitespace sensitive.
- `IO.write(format, ...)` was a stand-in for `printf` from before overloading. It becomes `IO.printf`. `IO.write(message Text)` writes exactly the text, `IO.print(message Text)` writes it and a new line.
- Number formats inside the marks come later, with the `Num` format question in `TODO.md`.

## 2. Today

Facts read from the code, which the design below relies on.

- **The lexer is inside the parser.** `Parser.readNextToken` (`Ez.Compiler/Parsing/Parser.cs`) reads one token at a time from `source.text` at `this.index`. There is one current token and no look-ahead. There is no `Context` in the parser now; it is added back by this plan.
- **A text literal is one token**, read by `readTextLiteral` with `readUntil('"')`. It stops at the first quote, so `"say \"hi\""` does not parse today (`Unknown character: \`). Other escapes work only because the spelling is written to C unchanged, quotes included, and C reads them (`IrPrinter_C.writeTextLiterals`, `EZTEXT(...)`).
- **A backtick is an unknown character** outside a literal, so `r"..."` and the marks are free syntax. Inside a literal it is an ordinary character today.
- **Chains.** `BinaryOperator.resolveTextConcat` (`Ez.Compiler/Syntax/Operators.cs`) flattens nested chains into one operand list, joins neighbouring literals, converts operands through `AutoInit.convert`, and makes one buffer. A chain must start with a `Text`. Its result is a new text: owned by a `var`, or held by the compiler when it is an operand of `+`, `==`, `!=` or an argument to a borrowing `Text` or `const C.Char*` parameter.
- **A new text in a variadic position is not lent.** `IO.write("%s\n", "Hello " + name)` is an error today ("must be assigned to an owning binding").
- **Overloads.** With `show(message Text)` and `show(message const C.Char*)` both in view, a literal, a text and a chain all choose the `Text` one. A C string given to a `Text` parameter is an error that asks for `Text(value)`.
- **`IO`** (`Ez.Library/Ez/IO.z`) is two lines: `print(text const C.Char*) @extern("puts")` and `write(format const C.Char*, ...) @extern("printf")`. `C.IO.stdout` is commented out in `Ez.Library/C/IO.z`.
- **Uses.** `IO.write(`: 89 in `Ez.Examples`, 27 in `Ez.Projects`, 18 in `Ez.Design`, none in `Ez.Tests`. `IO.print(`: 60, 7, 20 and 1. The tests check through exit codes, so the rename touches examples, Rain and the docs, not the suite.
- **Literals with backticks today:** three, all in `Ez.Examples/_test/Misc/Farm/Humans/Male.z`, and all already written as formatted text (`"Hi, I'm `me.name`. I'm `me.age` years old."`). Nothing else changes meaning.
- **Attributes on parameters do not parse.** `parseFuncParameters` never calls `tryParseAttributes`, so `@rawText` on a parameter needs parser work first.
- **Places that read a `TextLiteral` token directly:** attribute arguments (`@extern("...")`), `using @extern("...")`, the `fatal` message, generic value arguments, and `match` cases (`MatchAction`).

## 3. Design

### 3.1 Meaning

A formatted literal is split at its unescaped backticks into pieces of text and expressions, in order. It becomes a `+` chain:

| Written | Means |
|---|---|
| `"Hello `name`!"` | `"Hello " + (name) + "!"` |
| `"`count` items"` | `"" + (count) + " items"` |
| `"`a``b`"` | `"" + (a) + (b)` |

- Each expression is wrapped in parentheses, so its own operators never mix with the chain's `+`.
- When the literal starts with a mark, an empty literal leads the chain, so the "a chain starts with a `Text`" rule is met without the writer thinking about it. An empty piece anywhere else is left out.
- Everything after that is the existing chain: one buffer, conversions by `@autoInit`, the same errors (`Cannot convert `X` to `Text`: no conversion ... is in view`), the same ownership. `var s = "Hi `name`"` owns a new text. `IO.print("Hi `name`")` lends a temporary. `"Hi `name`" + tail` is one chain, because nested chains are flattened.
- The node keeps a flag that it came from a formatted literal, used only to word error messages.

### 3.2 Prefixes

A prefix is a lower-case letter directly before the opening quote, with no space. `r "x"` is still a name followed by a literal.

- `r"..."` is raw: no marks, and (see question 1) no escapes either.
- A second prefix means "escapes yes, marks no". It is what a `printf` format wants, and what the compiler's own messages will want once it is written in Ez.

A literal with no backtick in it needs no prefix and is what it is today.

### 3.3 Escapes

The lexer has to understand a backslash to find the end of a literal and to tell an escaped backtick from a mark, so escapes are read properly as part of this work.

- `\"` is a quote inside a literal. This fixes the gap in section 2.
- `` \` `` is one backtick (see question 2).
- `\\`, `\n`, `\t` and the other C escapes keep going to C unchanged. An escaped backtick is rewritten to a bare one before the spelling reaches C, since C has no such escape.
- In a raw literal a backslash is a backslash, so it is doubled when written to C.

### 3.4 What may sit between the marks

Any expression the normal parser accepts on one line: a name, a member path (`me.name`), a call (`total(items)`), arithmetic (`age + 1`), a cast (`Int::ratio`), an index.

Stopped with a clear error:

- A text literal inside the marks: `"a `pick("x")` b"`. The message says to bind the inner text to a name first. This is the one real problem point. It can be lifted later with a stack of contexts, without changing anything else, because the lexer already knows which state it is in.
- A new line before the closing mark, or the end of the literal ("the `` ` `` on line N is never closed").
- An empty pair of marks.

### 3.5 Where a formatted literal is refused

It is not a constant, so each of these is an error that names `r"..."` as the fix:

- an attribute argument and `using @extern("...")`,
- a `match` case, a `def` constant, a generic value argument,
- the `fatal` message (it can be allowed later; today it must be a literal).

A global initializer follows the rule for a `+` chain there, whatever that is today. Phase 4 checks it and writes the answer into the spec.

### 3.6 Lexing and parsing

No second parser, no look-ahead, no re-scan of the literal's characters.

**State.** `Parser` gets a `Context` field with two values, `Code` and `TextMark` (between two backticks).

**Tokens.** Three new kinds beside `TextLiteral`:

- `TextPiece`: literal characters that end at a backtick. More follows.
- `TextEnd`: literal characters that end at the closing quote of a formatted literal.
- `TextMark`: the closing backtick of an expression. Only produced in the `TextMark` context; anywhere else a backtick stays an unknown character.

**Lexer.**

- `readTextLiteral` reads until the first unescaped backtick or the closing quote, whichever comes first. A quote first gives a plain `TextLiteral`, as today. A backtick first gives a `TextPiece`. That is the whole detection: no scan ahead.
- A new `readTextPiece` continues from the current index, the same way, and gives `TextPiece` or `TextEnd`. The parser calls it instead of `readNextToken` after an expression's closing mark. This is possible because the parser is the lexer: it decides how the next characters are read.
- In the `TextMark` context, `readNextToken` turns a backtick into a `TextMark` token, and reports a quote or a new line as the errors of 3.4.
- `readLowerCaseWord`: when the word just read is exactly a prefix letter and the character at the index is `"`, it reads the literal in that mode. The lexer is already standing on that character, so nothing is peeked.

**Parser.** `parseExpression` gets a case for `TextPiece` that calls `parseFormattedText`:

```
operands = [ literal of the first piece ]        # may be empty
loop
    context = TextMark
    readNextToken()
    expression = parseExpression(...)            # the normal one
    expect TextMark
    context = Code
    operands.add( Parentheses(expression) )
    piece = readTextPiece()
    if piece has characters: operands.add( literal of piece )
until piece is TextEnd
readNextToken()
return operands folded left into BinaryOperator(+)
```

The pieces become `TextLiteral` nodes with a quoted spelling, built the way `addTextOperand` already builds a joined literal. The expression tokens are real tokens of the source, so errors inside the marks point at the right line and word.

Every place that requires a `TextLiteral` token (section 2) checks for `TextPiece` and gives the error of 3.5 instead of "expected a text literal".

### 3.7 `IO`

```Ez
# Formatted output, C style. The format is a C string and is never a formatted literal.
func printf(format const C.Char*, ...) @extern("printf")

# Writes the text exactly.
func write(message Text)
func write(message const C.Char*)

# Writes the text and a new line.
func print(message Text)
func print(message const C.Char*)
```

- The `Text` forms write by count, not up to a zero, so they do not read a format and a `%` in the text is just a character.
- The `const C.Char*` overloads let a C string from a C API be printed without the copy `Text(value)` would make. A literal, a text and a chain choose the `Text` form (checked in section 2).
- `print` ends the line with one character written directly. Going through `write('\n')` would convert a `Char` to a new `Text` for every line.
- `write` needs `stdout`. Either `C.IO.stdout` is switched on in `Ez.Library/C/IO.z`, or `write` uses `printf("%.*s", count, string)`. Phase 2 tries the first and falls back to the second.
- Because the parameter is a `Text`, `IO.print(42)`, `IO.print(ready)` and `IO.print("Hi `name`")` all work through the existing conversions and lending.

**Later: printing without the buffer.** `IO.print("Total: `count`")` builds one text and drops it after the call. Once a function can take a compile-time list of arguments (`func print(def messages ...)`), the compiler can hand a formatted literal to such a function as its pieces, `print("Total: ", count)`, and `print` loops over them at compile time, writing each one directly. Nothing is allocated and the call site reads the same. Two things in this plan keep that door open: the parser keeps the pieces as a flat operand list with the "came from a formatted literal" flag, and `print`/`write` promise only what is written, not that a `Text` is built. It is noted in `TODO.md`.

**Guarding `printf` formats.** A formatted literal as a format argument would put run-time text into a format, where a `%` in a name breaks it. The plan refuses a formatted literal as the last fixed argument before `...` of a variadic function. That covers the whole `printf` family with no annotation and no edits. `@rawText` on a parameter stays in `TODO.md` until parameters can carry attributes. See question 3 for the other option, converting every format to a prefixed literal.

## 4. Phases

Each phase is its own commit. The full suite runs at the end of each one that touches the compiler or library, and the examples and Rain are built and compared with the build before.

### Phase 1: `IO.write` becomes `IO.printf`

- Rename the function in `Ez.Library/Ez/IO.z`, and every `IO.write(` and bare `write(` that means it: 116 places in `Ez.Examples` and `Ez.Projects`, 18 in `Ez.Design`.
- Remove or rename `Token.Ez_IO_write` and `Token.Ez_IO_print` (`Ez.Compiler/Parsing/Token.cs`), which nothing appears to use.
- Check: suite passes, the examples build as before, and no `IO.write(` remains.

### Phase 2: `IO.write` and `IO.print` take a `Text`

- Add the four functions of 3.7.
- Fix what no longer compiles. Expected to be little: the non-literal arguments found today are all texts.
- Lend a new text in a variadic position, so `IO.printf("%s\n", "Hello " + name)` works (it is an error today). This is the same lending as for a `const C.Char*` parameter, dropped when the call returns.
- Tests: `Pass/Text/TextOutput.z` for writing by count (a `%` in the text, an empty text, a C string, a number).
- Check: suite, example output unchanged for a sample (`Greet`, `Animals`, `ECS`).

### Phase 3: escapes and prefixes

- Escape-aware reading of a literal: `\"` and the escaped backtick. Char literals get the same treatment for `'\''`.
- The prefixes of 3.2, and the spelling written to C for a raw literal.
- Tests: `Pass/Text/TextEscapes.z` (counts and contents), Fail tests for an unclosed literal and for a prefix before a char literal.
- Check: suite. No literal in the repo changes, since a backtick in a literal is still an ordinary character until phase 4.

### Phase 4: formatted literals

- The context, the three token kinds, `readTextPiece`, `parseFormattedText`.
- The errors of 3.4 and 3.5, and the `printf` format guard of 3.7.
- Tests: `Pass/Text/TextFormat.z` covering a name, a member path, a call, arithmetic, a number, a `Bool`, a type with its own `@autoInit`, a mark at the start and at the end, two marks in a row, an escaped backtick beside a mark, a formatted literal as a `var`, as an argument, in `==`, and continued with `+`; counted copies and drops, to show it is one buffer. Fail tests: unknown name, text inside the marks, unclosed mark, empty marks, no conversion in view, in an attribute, in a `match` case, as a `printf` format.
- `Ez.Examples/_test/Misc/Farm/Humans/Male.z` is the existing example of the syntax; it should print names and ages after this phase.
- Check: suite, examples.

### Phase 5: specification, documentation, examples

- `Specification/Types.md` (Text: formatted literals, prefixes, escapes), `Expressions.md` (the literal forms), `Modules.md` or `CInterop.md` (the format guard).
- `Documentation/Text.md` gets a section near the top, since this becomes the usual way to build a message. `Basics.md` and `GettingStarted.md` switch their `IO.write("%d\n", x)` lines to `IO.print("`x`")` where that reads better.
- `Greet.z` and a few other examples use it.
- `TODO.md`: number formats inside the marks, `@rawText`, text inside the marks.

## 5. Risks

- **Reading escapes changes how every literal is lexed.** It is a small change, but it runs on every file. Phase 3 is separate from phase 4 for that reason.
- **The parser is a struct with one current token.** `parseFormattedText` must leave it exactly as `parseLiteral` does, with the token after the literal loaded. The Fail tests for an unclosed mark guard against reading past the literal.
- **Line numbers.** A piece is a synthetic token. Its line is set from the literal, so an error on a piece still names the right line.
- **The Ez compiler port** will hold many messages with backticks. They take the second prefix. This is accepted in the thread.

## 6. To confirm

1. **What `r` turns off, and the second prefix.** I read "multiple prefix tokens" as two prefixes: `r"..."` fully raw (no marks, no escapes, as in other languages), and one more for "escapes, no marks". For the second I suggest `p"..."` ("plain"). `f` was floated, but in Python `f"..."` means the opposite, a literal that does inject, so it would mislead. If instead `r` should keep escapes and only turn off the marks, one prefix is enough for now.
2. **One literal backtick.** I suggest `` \` ``: a backslash and a backtick, two characters. The extra backticks in my earlier message were only how the chat showed it. A doubled backtick is the other option, but it would then be impossible to put two expressions side by side.
3. **`printf` formats.** The guard in 3.7 refuses a formatted literal as a format, so nothing needs converting. The other option from the thread is to prefix every format literal (116 places). I would do the guard only, and skip the conversion as noise that the guard makes unnecessary. Say so if the conversion is still wanted.

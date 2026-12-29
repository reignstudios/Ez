# Terminology

The terms of `ez guide`. Each record says where one term of Ez is explained, where its rules are, and where the compiler handles it. The rules of the command are in the specification: [C interop and toolchain: `ez guide` and `ez init`](../Specification/CInterop.md#ez-guide-and-ez-init).

**A record holds no rule.** It holds references and one line that says what the term is. What a program may or must do is written in the specification, once.

## Files

The name of a file is the kind of its terms, which `ez guide` prints as the header of a record.

| File | Kind | Holds |
|---|---|---|
| `Keywords.ini` | `Keyword` | Every keyword and reserved word |
| `Symbols.ini` | `Symbol` | What is written with a symbol: `!?`, `??`, `::`, `x[]` |
| `TypeMarks.ini` | `TypeMark` | `T?`, `T!`, `T*`, `T[]` |
| `Attributes.ini` | `Attribute` | Every `@attribute` |
| `Concepts.ini` | `Concept` | Words of the specification that are not written in a program: fresh owner, free scope, totality |
| `Tooling.ini` | `Tooling` | The driver, its files and its settings |
| `Library.ini` | `Library` | The types and modules of the library |

## A record

```ini
[weak]
Sign = T!
Also = weak reference, weakRef
Desc = A weak type: a reference that does not keep its target alive.
Docs = Ownership/Weak.md
Spec = TypeMarks.md#weak-t, Memory.md#heap-roots-and-headers
Code = Ez.Compiler/Syntax/TypeName.cs
See  = optional, ref, object
```

| Key | Meaning |
|---|---|
| `[name]` | The term: one word of letters and digits, in `camelCase` when it is more than one word. A keyword is its own name. |
| `Sign` | How the term is written in a program, when that is not its name |
| `Also` | Other names that find the term. These may hold spaces (`free scope`). |
| `Desc` | One line that says what the term is. Needed. |
| `Docs` | Pages, relative to `Documentation/` |
| `Spec` | Sections, relative to `Specification/`, each with the anchor of its heading |
| `Code` | Source files, relative to the repository |
| `See` | Related terms |

- `Also`, `Docs`, `Spec`, `Code` and `See` take a list separated by commas, the most useful first.
- A record needs `Docs` or `Spec`.
- A line that starts with `#` is a comment.
- The anchor of a heading is the heading in lower case, with each space as `-` and every character that is not a letter, a digit, `-` or `_` left out: `## Weak: T!` is `#weak-t`.
- No line numbers are stored. `ez guide` reads them from the file.

## Adding a term

Add the record to the file of its kind and run `ez guide -check`. Add a term when the specification uses a word a reader would look up: a new keyword or attribute, a new documentation page, or a concept that has a name. Prefer one more `Also` on a record that exists to a second record for the same section.

When `ez guide` answers `Invalid Term` for a word someone reasonably tried, that word is a missing `Also`.

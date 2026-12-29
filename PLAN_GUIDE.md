# PLAN_GUIDE (proposal)

Two driver commands that let a reader, mainly an agent, go from a term to the text that holds its rules in one step: `ez guide <term>` and `ez init`. Nothing here is built. Everything below is proposed, and the questions for Philip are at the end. Paragraphs marked **Asked** are what Philip's request (2026-12-28) fixes.

## The problem, measured (2026-12-28)

An agent that needs the rules of `struct` today reads `AGENTS.md`, then `Overview.md`, then picks a file, then searches or reads it. That is three to five model turns, and every turn sends the whole conversation again.

- The specification is 17 files and 228 KB. `Types.md` alone is 48 KB (about 12,000 tokens).
- The section `## struct` in `Types.md` is 786 characters. The section `## Weak: T!` in `TypeMarks.md` is 608 characters of an 11.5 KB file.
- So the text an agent needs is often 1 to 5 percent of the file that holds it. A file path removes the search. Only a section reference removes the reading.

What already exists and should not be written twice:

- `Documentation/KeywordIndex.md` has 56 keywords and symbols, each with a page link and one line of description. `AttributeIndex.md` has about 25 attributes in the same shape.
- Every feature page ends with a `## Specification` list of links to the sections that hold its rules.
- `Overview.md` already says that section headings of the specification are link targets and are not renamed without updating the links.

## 1. `ez guide <term>`

**Asked:** the command prints direct references to the documentation, the specification and the compiler source for a term, and prints `Invalid Term` when there is none.

```
$ ez guide struct
[Keyword]
Term = struct
Desc = "A type category: small plain data that is copied."
Docs = "D:/Projects/Ez/Ez.Design/Documentation/Types/Struct.md"
Spec = "D:/Projects/Ez/Ez.Design/Specification/Types.md#struct" (lines 77-86)
Code = "D:/Projects/Ez/Ez.Compiler/Syntax/Keywords/TypeDefine.cs"
See  = object, piece, copy
```

- **The header is the kind of term**: `Keyword`, `Symbol`, `Attribute`, `TypeMark`, `Concept`, `Command`, `Option`, `Library`.
- **`Term`** is the term as it is stored. It differs from what was typed when an alias matched (`ez guide weak` prints `Term = T!`).
- **Paths are absolute**, with `/`, in quotes. An agent can pass one to its file tool from any working folder with no further step.
- **`Spec` and `Docs` may hold more than one reference**, separated by commas, the main one first.
- **`Code` is printed only when the file is on the machine.** Someone who writes Ez programs has no compiler source and does not need it. Someone who works on the compiler does.
- **`See`** names related terms, so the next lookup needs no search either.
- **Exit code** is 0 for a term and 1 for `Invalid Term`.

### Lookup

1. All arguments joined by one space are tried as one term (`ez guide free scope`).
2. If that is no term, each argument is looked up alone and the records are printed in order (`ez guide struct object`).
3. A term matches exactly first, then without regard to case, then through its aliases.
4. When nothing matches, the first line is `Invalid Term`. After it come up to five near terms (`Near = strct -> struct`), so a misspelling costs no second guess.
5. `ez guide` alone prints every term, one per line with its kind. This is the cheap way to see the vocabulary.

**Symbols need word aliases.** A shell changes some terms before the driver sees them. In PowerShell `ez guide @autoCast` passes nothing at all, since `@name` is a splat. In bash `T*`, `T?` and `??` are patterns and `!` is history in an interactive shell. So every term that is not a plain word gets at least one alias that is: `autoCast`, `weak`, `optional`, `pointer`. The `AGENTS.md` that `ez init` writes says to quote a symbol or to use the word.

### Sections and not line numbers

Philip's point stands: a stored line number goes stale with every edit. Three ways to be exact without one:

| Way | Cost | Result |
|---|---|---|
| A. File path only | None | Agent still reads up to 48 KB to find 800 characters |
| B. Split the specification into one file per section | About 170 files, every link of the documentation and the website changes | A path is enough |
| C. File path with the heading anchor (`Types.md#struct`), and the driver finds the lines when asked | The anchor is stored; the heading rule of `Overview.md` already protects it; a check reports a broken one | A path is enough, and the line range is computed, never stored |

**Proposed: C.** The stored reference is `Specification/Types.md#struct`, the same form the documentation pages use. When `ez guide` prints it, it opens the file, finds the heading and adds `(lines 77-86)`. The numbers are right by construction, since they are read at that moment. B stays possible later and C does not get in its way: where a section grows too large, it is split in the specification on its own merits.

One step further is `ez guide struct -text`, which prints the specification section itself under the record. That is one turn for the rules and no file read at all. It is in step 3, after the benchmark shows what the plain record gives.

## 2. `Ez.Design/Terminology/`

**Asked:** a place in `Ez.Design` where every term is stored.

A folder of `.ini` files, one per kind of term, and a `README.md` with the format. The stored record is nearly what is printed, so the driver needs a small reader and no Markdown parsing.

```
Ez.Design/Terminology/
    README.md          The format, the kinds, how to add a term
    Keywords.ini       struct, var, take, fail, ...
    Symbols.ini        ??, !?, !!, ::, x[], ...
    TypeMarks.ini      T?, T!, T*, T[], const
    Attributes.ini     @autoCast, @public, @C, @shared, ...
    Concepts.ini       fresh owner, free scope, totality, receiver, swizzle, ...
    Tooling.ini        build, check, -reparse, EZLIB, [Ez], tree.ini, ...
    Library.ini        Text, List, IO, Math, RAM, ...
```

```ini
[struct]
Also = structs, value type
Desc = A type category: small plain data that is copied.
Docs = Types/Struct.md
Spec = Types.md#struct, Types.md#type-recursion
Code = Ez.Compiler/Syntax/Keywords/TypeDefine.cs
See  = object, piece, copy

[T!]
Also = weak, weak reference, ref!
Desc = A weak type: a reference that does not keep its target alive.
Docs = Ownership/Weak.md
Spec = TypeMarks.md#weak-t, Memory.md#heap-roots-and-headers
Code = Ez.Compiler/Syntax/TypeName.cs
See  = T?, ref, object
```

- The kind comes from the file, so it is not repeated in each record.
- `Docs` is relative to `Documentation/`, `Spec` to `Specification/`, `Code` to the repository.
- A header is everything between the first `[` and the last `]` of the line, so `[T[]]` and `[x[]]` work.
- The reader is its own small class in `Ez.Driver`. `ConfigFile` of the compiler is not used: it reads `[C.Linux]` as a name with options, which is wrong for `[Ez.RAM]` or `[T!]`.
- Expected size: about 60 keywords and symbols, 25 attributes, 40 concepts, 40 tooling terms, 30 library terms. Around 200 records and 25 KB.

### How it stays true: it holds no rule

The standing rule is that the specification holds every rule once. Terminology keeps to it by holding only pointers. `Desc` says what a term *is* in one line (as the `description` of a page does), never what it may or may not do. That is why a record cannot disagree with the specification, only point to the wrong place, and pointing to the wrong place is something a program can check.

`ez guide -check` reads every record and reports:

- a `Docs`, `Spec` or `Code` file that is not there, and an anchor with no heading;
- a term or alias that is stored twice, and a `See` that names no term;
- a keyword of `Lexer.cs` (the `...Keyword` constants) with no record;
- an entry of `KeywordIndex.md` or `AttributeIndex.md` with no record, or whose record names another page;
- a documentation page that no record points to (reported as a note, not an error).

A project test runs it, so `ez suite` fails when a heading is renamed and the record is not.

### Seeding

The first version is not written by hand. A one-time script reads the two index pages for term, page and description, and the `## Specification` list of each page for the anchors. That gives the keyword, symbol and attribute records. `Code`, `Also` and `See` and the whole of `Concepts.ini` are then written by hand, from the vocabulary the specification actually uses.

The two index pages and Terminology then hold the same links. To start, the check keeps them in agreement. Later the two pages can be written by the driver from Terminology, which makes Terminology the one source. See the questions.

### Where the driver finds it

The driver must find `Ez.Design` on a machine that has no repository in the working folder. In order:

1. The environment variable `EZDESIGN`, as `EZLIB` and `EZLIBC` today.
2. The folder `Ez.Design` beside the folder `EZLIB` names.
3. The first folder above the `ez` program that holds `Ez.Design` (how `ez suite` finds `Ez.Tests`).

If none is found, `ez guide` says which of the three it tried and exits with 1. It needs neither `EZLIB` nor a working folder with a program, so it is dispatched before the options are read, as `suite` is.

## 3. `ez init`

**Asked:** a command that sets up a default `AGENTS.md`, which tells an agent to use `ez guide` first.

`ez init` writes `AGENTS.md` into the working folder. The text is short on purpose, since an agent reads it in every session:

```markdown
<!-- ez:begin -->
# Ez

This project is written in Ez. Before you write or change Ez code, look up what you are unsure of:

- `ez guide <term>` prints where a keyword, symbol, attribute or concept is documented and specified.
  Read the section it names and nothing else. Example: `ez guide struct`, `ez guide "T!"`, `ez guide weak`.
- `ez guide` alone lists every term. `Invalid Term` comes with the nearest terms: try one of those.
- Quote a term that is not a plain word, or use its word alias (`weak` for `T!`, `autoCast` for `@autoCast`).
- `Spec` is the rule and is final. `Docs` is the explanation with one example that compiles.
- Check your work with `ez check <Module>`, and run it with `ez run <Module>`.
<!-- ez:end -->
```

- **No `AGENTS.md` yet:** it is written.
- **An `AGENTS.md` without the markers:** the block is added at the end, and the rest of the file is not touched.
- **An `AGENTS.md` with the markers:** only the text between them is replaced, so a later version of the driver can renew its own block.
- It prints which of the three it did.
- `init` is also a keyword of Ez. There is no clash: `ez init` is the command and `ez guide init` is the keyword.

The `AGENTS.md` of this repository gets the same lines by hand, with one more: `Code` names where the compiler handles the term.

## 4. Tags (future, not in this plan's steps)

**Asked as optional.** `Tags = PassByValue, AutoCopy, InlineStorage` with a `Tags.md` that says what each means, so that an agent holds a few words where it would otherwise read a section.

This is the one part that restates rules, and that is the reason to wait. `PassByValue` on `struct` is a rule of the specification written a second time, and nothing can check it against prose. Two things would make it safe, and either is more work than everything above:

- **A tag is a checked fact.** Each tag in `Tags.md` names a pass test and a fail test that prove it for a term (`AutoCopy`: assigning copies and compiles; `NoFini`: a `fini` is refused). A tag without both is not allowed. Then the suite, not a reviewer, keeps tags true.
- **Or a tag is computed.** The compiler already knows whether a category is copied, owned or stored inline. `ez guide` could ask the compiler's own tables for the category tags, and then nothing is stored.

The benchmark below should first show whether the plain record leaves a gap that tags would close. If agents already answer correctly after one section read, tags save little.

## 5. Measuring it

The aim is fewer turns, fewer tokens and less waiting for the same or better answers. Three measures, cheapest first.

**A. Static, no agent, free.** A script over Terminology prints, for each term, the size of the file and the size of the section it points to. The sum is the reading saved by anchors. It also counts coverage: of all words in backticks in the specification and documentation, how many are terms. Words that occur often and are no term are the list of what to add.

**B. Agent benchmark.** A fixed set of tasks, each run in a fresh session with nothing but the repository:

| Kind | Count | Example | Graded by |
|---|---|---|---|
| Rule question | 20 | "Can a `struct` hold a `Text`? Name the section." | Answer key with the section |
| Write a program | 6 | "A list of weak references that skips freed targets" | `ez test` passes |
| Fix a program | 6 | A program from `Ez.Tests/Fail` with the reason removed | `ez check` passes |
| Compiler location | 6 | "Where is a `take` of a field refused?" | The file named in the key |

Arms: (1) today's `AGENTS.md`, (2) the `AGENTS.md` of `ez init` with `ez guide`, (3) the same with `-text`. Later (4) with tags.

Per run, from the session log: model turns, tool calls, files read, bytes read, input and output tokens, seconds, and correct or not. Each task three times per arm, on a large and on a small model, since a small model has the most to gain. That is about 38 tasks x 3 arms x 3 runs x 2 models, near 700 short sessions for the full matrix. A first pass with the 20 rule questions, two arms and one model is 120 sessions and already answers the main question. The tasks and keys live in `Ez.Utils/GuideBench/`, and the runs are started by hand, never by `ez suite`.

**C. The misses.** Every `Invalid Term` in the benchmark logs is a term an agent expected and did not find. That list is the best source of aliases and new concepts. Run B once, add the misses, run it again.

## Other ideas

- **Errors that name their term.** A compiler error ends with `(ez guide free scope)` where a term applies. The agent that just broke a rule gets the lookup for it in the same output. This is probably worth more than tags, and it needs only a term on each error site, added a few at a time.
- **`ez guide -text`** prints the specification section under the record (step 3).
- **`ez guide -docs`** prints only the example of the documentation page: the shortest way to see correct syntax.
- **Generated index pages.** `KeywordIndex.md` and `AttributeIndex.md` written from Terminology.
- **A glossary on the website** from the same files. The website copies `Documentation/` and `Specification/` only, so `Terminology/` changes nothing there until this is wanted.
- **`ez guide -json`** if a tool wants the record as data. The `.ini` shape reads well enough for an agent, so not now.

## Steps

Each step is one commit. Specification first, then the page, as `AGENTS.md` requires.

1. **Terminology and lookup.** `Terminology/README.md`, the seeded `Keywords.ini`, `Symbols.ini`, `TypeMarks.ini`, `Attributes.ini`. `Ez.Driver/Guide.cs`: reader, lookup, `Invalid Term` with near terms, the list, anchors to lines, `-check`. `CInterop.md` "Driver commands" and `Tooling/Driver.md` gain `guide`; a new page `Tooling/Guide.md`; `Overview.md` names Terminology as the third body and states that it holds no rule. `Ez.Tests/Project/Guide` (`pass guide struct`, `output Types/Struct.md`, `fail guide nonsense`, `output Invalid Term`, `pass guide -check`). Help text in `Program.cs`.
2. **`ez init`.** `Ez.Driver/Init.cs`, the three cases, `Ez.Tests/Project/Init` (`pass init`, `file AGENTS.md`, `text . ez guide`, a second `init` with `keep` and `same` on the lines outside the markers). Specification and page. The repository's own `AGENTS.md`.
3. **Concepts, tooling and library terms**, with aliases. `-text`. Measure A.
4. **Benchmark B and C**, first pass. Add the misses.
5. Decide on tags, errors that name their term, and generated index pages from what step 4 shows.

`ez suite` runs at the end of steps 1 and 2, since `Ez.Driver` changes.

## Questions for Philip

1. **Sections.** Is C right (a stored `#anchor`, lines computed when printed), or do you want the specification split into small files (B)?
2. **`Desc`.** Your example wrote `Decs`. I took it as `Desc`.
3. **Output.** Your example had the kind as the header (`[Keyword]`). I kept that and added `Term =` and `See =`. Is that the shape you want, or the term as the header?
4. **Finding `Ez.Design`.** Is `EZDESIGN`, then beside `EZLIB`, then above the program the right order? It decides what a release has to ship.
5. **An existing `AGENTS.md`.** Is adding a marked block at its end acceptable, or should `ez init` refuse and print the block?
6. **How much `ez init` does.** Only `AGENTS.md` now. Should it later also start a program (`Main.z`, a configuration file)? The name suggests it.
7. **One source.** Should the two index pages be written from Terminology in step 5, or stay hand-written with the check?
8. **Benchmark.** Is the first pass of about 120 short agent sessions fine to run when step 3 is done?

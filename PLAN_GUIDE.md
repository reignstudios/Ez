# PLAN_GUIDE

Two driver commands that let a reader, mainly an agent, go from a term to the text that holds its rules in one step: `ez guide <term>` and `ez init`. Proposed 2026-12-28, settled with Philip and built the same day. Paragraphs marked **Decided** are Philip's. What is left is at the end.

The rules of the commands are in the specification (`CInterop.md`, "`ez guide` and `ez init`"), the page is `Documentation/Tooling/Guide.md`, and the format of a term is in `Ez.Design/Terminology/README.md`. This file keeps the reasons.

## The problem, measured (2026-12-28)

An agent that needs the rules of `struct` reads `AGENTS.md`, then `Overview.md`, then picks a file, then searches or reads it. That is three to five model turns, and every turn sends the whole conversation again.

- The specification is 17 files and 228 KB. `Types.md` alone is 48 KB (about 12,000 tokens).
- The section `## struct` in `Types.md` is 786 characters. The section `## Weak: T!` is 608 characters of an 11.5 KB file.
- So the text an agent needs is often 1 to 5 percent of the file that holds it. A file path removes the search. Only a section reference removes the reading.

## What was decided

- **Sections by anchor, lines computed. Decided.** A `Spec` reference is `Types.md#struct`, the form the documentation pages already use. `ez guide` reads the file when it runs and prints `(lines 77-85)`. No line number is stored, so none goes stale. A section ends before the next heading of its level or above.
- **Splitting files stays open. Decided:** the website must not hold the organization back. If a section or a file is still too much to read, it is divided (`Types/struct.md` or `Types-struct.md`) and the website is changed to show it. Anchors are the start, and they keep working inside smaller files.
- **Terms are plain words. Decided.** A shell changes `@`, `*`, `?` and `!` (PowerShell passes nothing at all for `@autoCast`). So the name of a term is letters and digits: `weak` for `T!`, `handleFail` for `!?`, `autoCast` for `@autoCast`, and the symbol is the `Sign` of the record. `ez guide` alone lists every name beside its sign. A sign that does reach the driver intact is still found, which costs nothing.
- **Terminology holds no rule.** A record is references and one line that says what the term is. It cannot disagree with the specification, only point to the wrong place, and `ez guide -check` finds that. **Decided:** the check runs in the suite (`Ez.Tests/Project/Guide`).
- **Tags are out. Decided.** `Tags = PassByValue, AutoCopy` restates rules that nothing can check against prose. If they come back, a tag should be a checked fact (a pass test and a fail test prove it) or be computed from the compiler's own tables.
- **Errors name their term. Decided.** A compiler error may end with `GUIDE: ez guide <term>`, as its last line, so the header is distinct and easy to find in output.
- **One block for `AGENTS.md`. Decided.** `Ez.Driver/Init.cs` holds the block. `ez init` writes it when there is no `AGENTS.md`, and otherwise prints it with a line that says to add it, and never changes a file that is there. The repository's own `AGENTS.md` starts with the same block, and `ez guide -check` compares the two word for word.
- **The benchmark is written and not run. Decided:** it waits until agent usage allows it (`TODO.md`).

Chosen without being asked, and easy to change: the field is `Desc` (the first example had `Decs`); the header of the output is the kind, with a `Term =` line under it; a reference is one line each, so `Spec` may be printed several times; `See =` names related terms; `Ez.Design` is found through `EZDESIGN`, then beside `EZLIB`, then above the compiler.

## What was built

- **`Ez.Design/Terminology/`**: 143 terms in seven files (`Keywords`, `Symbols`, `TypeMarks`, `Attributes`, `Concepts`, `Tooling`, `Library`), and `README.md`. The keyword, symbol and attribute records were seeded by a script from `KeywordIndex.md` and `AttributeIndex.md` (term, page, description) and from the `## Specification` list of each page (anchors), then corrected by hand. The concepts, tooling and library terms were written by hand.
- **`Ez.Driver/Guide.cs`**: the reader, the lookup (all words as one term, then each word; name, name without case, `Also`, sign), `Invalid Term` with a `Near` line, the list, the computed lines, and `-check`.
- **`Ez.Driver/Init.cs`**: the block and `ez init`.
- **`GUIDE:` lines on 349 of the compiler's 754 errors.** `Compiler.guide("take")` at the end of a message; `Compiler.Error` moves it under the context. The terms were chosen by a script: the first word in backticks of the message that is a term (`` `take` ``, `` `@shared` ``, `` `??` ``), then a few phrases, then the file where a file is about one feature (`FreeScope.cs`, `MatchAction.cs`). Messages about the compiler itself ("Failed to resolve ...") get none. `ez guide -check` reads every call and reports a word that is no term.
- **What `-check` found on its first run:** six links of the documentation into the specification that led nowhere (`#extern-declarations` and `#layout-queries-and-extern-layouts`, from before `@extern` became `@C`). Fixed.
- **Tests:** `Ez.Tests/Project/Guide` and `Ez.Tests/Project/Init`. The full suite passes (712 tests).
- **`Ez.Utils/GuideBench/`**: the method and the first tasks of the benchmark.

## What is left

1. **Review the `GUIDE:` terms.** They were chosen by rule, not one by one. A wrong one misleads, so a pass over the 349 is worth doing, starting with the terms a file gave (`impl` 28, `all` 28, `trait` 20, `ref` 19, `thread` 13). The 405 errors without a term are mostly parse errors ("Expected ...") and internal ones.
2. **Sharper `Spec` references.** A seeded record has the sections its page lists, which is sometimes one too many. Each record is cheap to tighten when someone lands on the wrong section.
3. **The benchmark: first pass run** (2026-12-28, 180 sessions on Sonnet; numbers in `Ez.Utils/GuideBench/README.md`). On one-rule questions there is no saving in turns or time: about three turns with or without `ez guide`. Agents ran it in only 29 of the 120 sessions that could. Where they did, the section they cited was right 29 times of 29, against 71% without. So the gain measured is exactness, and the open problem is that agents mostly skip the command. Next: the program and fix tasks, which test the `GUIDE:` lines; a smaller model; a block that gets used.
4. **The two numbers that need no agent** (read saved by sections, coverage of backticked words): not scripted yet.
5. **`ez guide -text`: built** after the first two arms. It prints the sections themselves under the record, and the `AGENTS.md` block now names it. In its own arm it was used too rarely (9 of 60 sessions) to say what it gives.
6. **Index pages from Terminology.** `KeywordIndex.md` and `AttributeIndex.md` hold the same links as the terms and are kept in agreement by the check. They could be written by the driver instead, which would make Terminology the one source.
7. **A release ships `Ez.Design`. Decided** as a design goal; no release yet, and the project structure is refactored first. One shared place for `EZLIB`, `EZLIBC` and `EZDESIGN` is a `TODO.md` item.
8. **`ez init` should also start a program. Decided**, later (`TODO.md`).
9. **A glossary on the website** from the same files. **Decided:** yes (`TODO.md`). The website copies `Documentation/` and `Specification/` only, so `Terminology/` changes nothing there. `Tooling/Guide.md` is a new page and appears with the next copy.

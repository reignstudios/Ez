---
title: Guide
description: ez guide prints where a term of Ez is explained and specified, and ez init tells an agent to use it.
nav_order: 9015
---

# Guide

`ez guide <term>` prints where a term is explained, where its rules are and where the compiler handles it. `ez init` writes an `AGENTS.md` that tells an agent to use it.

## Intent

The rules of Ez are spread over many files, and the section about one keyword is often a few lines of a long one. Someone who knows the word should not have to search for the place. This matters most to an agent: every search and every file it reads costs a turn and its context, and `ez guide` answers with the file and the lines in one step.

## Example

```
ez guide weak
```

```
[TypeMark]
Term = weak
Sign = T!
Desc = "A weak type: a reference that does not keep its target alive."
Docs = "D:/Ez/Ez.Design/Documentation/Ownership/Weak.md"
Spec = "D:/Ez/Ez.Design/Specification/TypeMarks.md#weak-t" (lines 74-83)
Spec = "D:/Ez/Ez.Design/Specification/Memory.md#heap-roots-and-headers" (lines 7-15)
Code = "D:/Ez/Ez.Compiler/Syntax/TypeName.cs"
See  = optional, ref, object, fallback
```

```
ez guide weak -text       # the same, and the text of those sections
ez guide                  # every term, with its kind and its sign
ez guide free scope       # words together are tried as one term
ez guide struct object    # otherwise each word is a term
ez guide -check           # checks every reference
ez init                   # writes AGENTS.md
```

## Limits at a glance

- A term is a plain word. A symbol has a word for a name: `weak` for `T!`, `optional` for `T?`, `handleFail` for `!?`, `autoCast` for `@autoCast`. A shell changes `@`, `*`, `?` and `!` before the driver sees them, so type the word.
- A word that is no term prints `Invalid Term` and the nearest names, and the command exits with 1.
- `-text` prints the sections themselves under the record, so the rules arrive in one step and no file is opened.
- The line numbers are read from the file each time. Nothing stores them.
- `Code` is printed only where the compiler's source is on the machine.
- `ez init` never changes an `AGENTS.md` that is already there. It prints the text to add.
- A compiler error that ends with `GUIDE: ez guide <term>` names the term whose rule was broken.
- The terms are found through `EZDESIGN`, then beside the folder `EZLIB` names, then above the compiler.

## Specification

- [C interop and toolchain: `ez guide` and `ez init`](../../Specification/CInterop.md#ez-guide-and-ez-init)

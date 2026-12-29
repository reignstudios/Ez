---
title: ISP
description: ez-isp is the server an editor starts to jump from a name to its definition and to see the error of a saved file.
nav_order: 9018
---

# ISP

`ez-isp` is the Ez server for editors. An editor starts it, asks where the name under the cursor is defined, and jumps there. When a file is saved, it checks the program and the editor underlines the error. It speaks the Language Server Protocol, so any editor that does can use it.

## Intent

The compiler already knows what every name means. The server adds no knowledge of its own: it passes each question to `ez define` and turns the records into the editor's form. That keeps it small, and keeps one answer for the editor, for a terminal and for any other tool.

It does two things today: the jump to a definition, and the error of the program on each save. Colors come from the grammar of the editor's extension and need no server.

## Example

An editor's extension starts the server with the options it wants, here with both switched on that help to see what the compiler itself resolves:

```
ez-isp -noSearchFallback -noBuildSteps
```

The same question from a terminal, without an editor:

```
ez define Main.z 24 18
```

```
Func    add    Main.Point    func    Int                D:/App/Main.z    8    10
```

## Limits at a glance

- It answers the jump to a definition and shows the error on a save. Nothing else, and nothing while a file is typed.
- One error at a time: the compiler stops at its first. `-noErrors` switches the check off.
- Saved files only: a jump is about the files as they are on disk.
- Each jump is one run of `ez`, which reads and resolves the whole program: about half a second.
- A name that did not resolve is looked up by its word, and the editor shows every definition of it. `-noSearchFallback` gives no answer there.
- `ExecBeforeBuild` of the program's folder runs before each jump. `-noBuildSteps` leaves it out.
- It needs `ez` on the `PATH` (or `-ez <path>`) and `EZLIB`, both from the editor that starts it.
- The log on standard error says, for each jump, which folder was the program's, how long it took and what the compiler stopped at.

## Specification

- [C interop and toolchain: the Ez ISP](../../Specification/CInterop.md#the-ez-isp)
- [C interop and toolchain: `define`](../../Specification/CInterop.md#define)
- [C interop and toolchain: errors as records](../../Specification/CInterop.md#errors-as-records--records-and-ez-errors)

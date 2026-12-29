# Plan: the Ez ISP and the VS Code extension

Status: **the shared pass and `ez describe` are built** (you agreed to those first, on 2026-12-29). **The server and the extension are still a proposal:** no `Ez.ISP` project exists and `D:\Projects\Ez-VSCode` is unchanged. Three decisions are yours, in [Decisions](#decisions). The earlier roadmap notes are in `PLAN_ALL.md`, "The language server"; this plan keeps what was decided there (a C# server, thin, in stages).

A word on names: "ISP" here is the Ez server in `Ez.ISP`. The protocol an editor speaks to such a server is the Language Server Protocol, written LSP below.

## What you asked for

- Its own C# project in `Ez.ISP`. A thin shell, the bare minimum.
- No highlighting: the grammar file does that.
- Features in this order: jump to definition, the dropdown on `.`, error underlining.
- **Jump to definition only at first**, for you to review and test. The others come later, one at a time.
- No refactoring tools. That is now a line in `TODO.md`.
- The extension stays as small as it can be.
- Nothing is installed or set up for you. Setup steps are listed in [What you do](#what-you-do).

## What is there today

**The extension** (`D:\Projects\Ez-VSCode\extensions\reign-studios.ez-0.0.1`) has no code. Its `package.json` declares the language `ez` for `.z` files, with two data files: `ez.config.json` (comments, brackets, folding) and `syntaxes/ez.tmLanguage.json` (the grammar). VS Code reads those and runs nothing.

**How it is connected on this machine.** `C:\Users\witte\.vscode\extensions\reign-studios.ez-0.0.1` is a symbolic link to that folder, and VS Code (1.151.1 here) loads every folder in `.vscode\extensions` when a window starts. So an edit in `D:\Projects\Ez-VSCode` is live after **Developer: Reload Window**. No packaging and no install step is involved, and none is needed for this plan.

**Two things I noticed and did not touch:**

- `package.json` has `"publisher": "Reign Studios"`, with a space. VS Code forms an extension's id as `publisher.name`, and `C:\Users\witte\.vscode\extensions\.obsolete` holds the entry `"reign studios.ez-0.0.1": true`, while `extensions.json` lists `reign-studios.ez`. If highlighting works for you today this has been harmless so far, but an extension with code is looked up by id more often (its settings, its output channel). I would change the publisher to `reign-studios` when the extension gets code. Say if the space is intended.
- The `INSTALL` scripts: as you said. The Windows one links a relative path that only holds when run from the repository root, and the README names files that are not there. Ignored here.

**The compiler** as a library for a server (from `PLAN_ALL.md`, still true):

- The first error throws `Compiler.Error` and ends the run. There is no second diagnostic.
- `Compiler` and `ModuleLoader` keep their state in static fields, so one process holds one compilation and cannot run a second.
- A check of a small program takes about 0.4 seconds, and of a Rain example (`Examples/Planets`) about 0.6 seconds, measured today with the debug build of the driver.

**`ez find`**, built today, gives the first shared piece: `Ez.Compiler/NameIndex.cs` parses one package and answers "where is this name defined" with file, line and column. It resolves nothing, so it also answers for a program that does not build.

## The extension: three ways, and what each costs

VS Code gives a language feature in one of two ways: an extension calls `vscode.languages.register...Provider` itself, or it starts a server that speaks LSP. Either way **the extension needs a little JavaScript**, since something must start the server. It does not need TypeScript: the documentation describes the client as "a normal VS Code extension written in JavaScript / TypeScript". It does not need Node installed either, because VS Code runs extension code in its own runtime.

| | A. Microsoft's client library | B. One file, no dependencies (recommended) | C. No server |
|---|---|---|---|
| What the extension holds | `extension.js` of about 20 lines, plus `node_modules` | `extension.js` of about 150 lines | `extension.js` of about 40 lines |
| Dependencies | `vscode-languageclient` 12.0.0, which brings `vscode-languageserver-protocol`, `vscode-jsonrpc`, `vscode-languageserver-types`, `vscode-languageserver-textdocument`, `semver`, `minimatch` and two more. About 2.5 MB in `node_modules`. | None | None |
| Needs on your machine | Node and `npm install` in the extension folder, once and after each update. Node is not on the PATH of this machine today. | Nothing | Nothing |
| Build step | None if `node_modules` is kept beside the code. The documentation recommends bundling into one file (esbuild), which is a build step. | None | None |
| The server speaks | LSP | LSP | Nothing: the extension runs `ez` for each question |
| Other editors can use the server | Yes | Yes | No |
| Adding a feature later | Server only. The library wires every LSP feature by itself. | Server, and about 20 lines of JavaScript for each feature | About 30 lines of JavaScript for each, and a new `ez` command |
| Risk | We follow a library that moves (9.0.1 in the documentation's sample, 12.0.0 on npm today, and it needs VS Code 1.91 or later) | We own 150 lines that frame messages and keep the server told about open files | Dead end for the dropdown on `.`, which must answer while a file is half typed |

**B in a paragraph.** The extension starts `Ez.ISP` as a child process and talks LSP to it over standard input and output. LSP's wire format is small: a `Content-Length` header, then JSON. The file does four things: start the process, send `initialize`, tell the server when a `.z` file is opened, changed or closed, and register one definition provider that sends `textDocument/definition` and turns the answer into a `vscode.Location`. It is plain JavaScript with `require('vscode')` and `require('child_process')`, both of which VS Code provides.

**Why B and not A.** The server is the same in both, so nothing is locked in: if the hand-written file ever becomes a burden, A replaces it without a change to `Ez.ISP`. Until then there is no Node, no `npm`, no `node_modules` and no build, which is what you asked to avoid. Three features need roughly 200 lines in total.

**What the extension gains under B**, all of it in `package.json` and one new file:

- `"main": "./extension.js"`.
- `"engines": { "vscode": "^1.74.0" }` in place of `^1.30.0`. From 1.74 an extension that contributes a language is started when a file of that language opens, so no `activationEvents` line is needed.
- One setting, `ez.isp.path`: where the server's executable is. Empty means `ez-isp` on the PATH.
- An output channel named `Ez`, where the extension writes what it started and any error of the server. This is how you see that the two are connected.

## The server: `Ez.ISP`

A C# console project beside `Ez.Driver`, added to `Ez.sln`, written in the plain style of the compiler (`AGENTS.md`, "C# Notes") so it ports to Ez with it. No NuGet package: JSON is read and written with `System.Text.Json` from the .NET library, through its reader and writer, which also work when the project is compiled ahead of time.

| File | Holds |
|---|---|
| `Ez.ISP.csproj` | A console program `ez-isp`, built to `Ez.ISP/bin` as the driver is to `Ez.Driver/bin` |
| `Program.cs` | The loop: read a message from standard input, answer on standard output, log to standard error |
| `Protocol.cs` | The `Content-Length` framing and the few JSON shapes of stage 1 |
| `Documents.cs` | The text of each open file, as the editor last sent it |
| `Definition.cs` | Stage 1: from a position in a file to the place of a definition |

**Messages of stage 1:** `initialize` (the answer says: definitions, whole-file sync), `initialized`, `textDocument/didOpen`, `didChange`, `didClose`, `textDocument/definition`, `shutdown`, `exit`. Everything else is answered with "method not found", which LSP allows.

**How it asks the compiler: one `ez` process for each question.** This is the thin shape `PLAN_ALL.md` settled on, and the reason is the static state above: a server that called the compiler in its own process could answer once. So `Ez.ISP` does not reference `Ez.Compiler` in stage 1. It runs `ez`, reads one record a line (see [One pass, many end points](#one-pass-many-end-points)), and translates them. The compiler becoming a library that can be asked twice is the later step that `TODO.md` already holds ("Step 6, tools"), and the server moves in-process then without a change to the extension.

## One pass, many end points

`ez find`, `ez search`, the ISP and the Rain editor (`PLAN_EDITOR.md`, E2) all ask the same thing of a program: read it to some depth, walk what was read, and give back records with a place. This section is how they share that. The rule: **one pass in `Ez.Compiler` that every command goes through, and each command differs only in what it asks for at the start and how it prints at the end.**

**The pass** is `Ez.Compiler/NameIndex.cs`, and it is built. It has three parts:

| Part | Is |
|---|---|
| Load | Reads the library, the working folder and every package its `.ini` files name, as `ez check` does, and resolves their structure. A module that does not parse is skipped and named; an error in the structure stops the load and what was read is still walked. |
| Walk | Visits the structure once and makes one record for each definition a user wrote: modules, types, nodes, type parameters, functions, parameters, fields, globals, path names, enum values. |
| Record | One definition: kind, name, owner, file, line, column, and what its declaration says (category, type, the category of that type, base, traits). |

**The end points** only choose which records they want and how to print them. All of them are in `Ez.Driver/Find.cs`:

| Command | Keeps | Prints | For | State |
|---|---|---|---|---|
| `ez find <name>..` | Records of that name in the files of the working folder | Blocks to read | You | Built |
| `ez search <name>..` | Records of that name in every package, parameters excepted, most used first | Blocks to read | You | Built |
| `ez describe <path>..` | The record of a module, type or node and of all it holds | One record a line, eleven fields with tabs between | The Rain editor (`PLAN_NODES.md`, section 8, step 1) | Built |
| `ez define <File> <line> <column>` | The record the name at that position resolved to | One record a line, the same fields | `Ez.ISP`, stage 1 | Planned |
| `ez check`, errors as data | No record: the error, with the same place fields | One error a line, fields | The Rain editor, and `Ez.ISP` stage 3 | Planned |

**What changed to get there.** `ez find` used to parse the working folder alone, with a collector of its own. It is now an end point of the same pass as the others. It gained nodes and structure as a build has it. It lost two things: it needs `EZLIB` now, and it no longer finds a local (a local is not structure; `ez define` will find one, since it resolves statements). You said `find` may change as needed; say if you want either back.

**What `ez describe` gives the Rain editor**, checked against `Rain/Examples/GUI/Panels`: for a host such as `Desk.Scene`, each node as a record at the field that declares it, with the path of fields above it as its owner (`Desk.Scene.tools.move`), the traits it takes (`Rain.GUI.Button`), its fields with their types and whether each type is an aspect, its functions, and the file and line of each. Whether a record is generated follows from its file name (`Desk-gen.z`). The format is in the specification (`ez guide describe -text`).

**Still to share, when they are built:**

- **Uses.** `ez define` needs the pass to go one depth further (statements) and to note each use of a name, so that the name at a position is found. That note is also what would let `ez search` order by real uses, and what a later "find all references" would print. It is built once, in the pass.
- **The fallback of `ez define` lives in the pass, not in the server.** When the statements do not resolve, `ez define` answers by name from the structure, as `ez find` does. `Ez.ISP` runs one command and reads one form.
- **Errors as data** use the place fields and the one-record-a-line form of `ez describe`, so `Ez.ISP` and the Rain editor read both with the same few lines of code. JSON appears only inside `Ez.ISP`, where the protocol requires it.

**What stays different, and where:** only at the two ends. `find` and `search` take names, `describe` takes a path, `define` takes a position, and none takes an option. The ISP adds the protocol, and the Rain editor adds its scene files. None of them reads the tree itself.

## Stage 1: jump to definition

**The answer comes from the compiler's own resolution, with a lookup by name as the fallback.**

A new driver command, `ez define <File> <line> <column>`, is one more end point of the pass above. It runs what `ez check` runs on the package that holds the file, silently, finds the name at that position and prints the record of what it resolved to. This is exact: a local, a field after a `.`, an overload, a name from the library.

When the program does not resolve (an error anywhere stops the compiler today), the same command answers by name from the structure, as `ez search` does: every definition of that name. VS Code shows a list to pick from when there is more than one. It is less exact and it always answers.

**Limits of stage 1, stated up front:**

- **Saved files only.** `ez` reads the disk, so a jump reflects the last save. With auto-save on this is invisible. Passing unsaved text to the compiler comes with stage 2, which cannot work without it.
- **About half a second for each jump** (a process and a full check). Fine for a jump; too slow for typing, which is again stage 2's problem.
- **One thing to verify first:** that after resolution every `Name` a user wrote holds its `define`, including the right side of a `.`, a call of an overload, and code inside a generic that is compiled more than once. I believe so from reading `Name.cs` and `Nodes.cs` and have not tested it. If some kinds do not, they get the answer by name until fixed.

**Order of work, each a commit you can review:**

0. **Done.** The pass: `ez find`, `ez search` and `ez describe` on one load, one walk and one record, with the tab-separated form.
1. `ez define` in the driver and the compiler, with a project test beside `Ez.Tests/Project/Find`, a section in the specification, a page and a term. Testable from a terminal with no editor.
2. `Ez.ISP`: the project, the loop, the eight messages. Testable by piping a recorded session into it, which is a test the suite can run.
3. The extension: `extension.js`, the three `package.json` lines. Then your steps below.

## Later stages, in your order

**Stage 2: the dropdown on `.`** The hard part is not the list, it is that the file is half typed when the list is wanted, and the parser stops at the first thing it cannot read. It needs: the unsaved text passed to the compiler; a parser that survives the statement being typed (or a server that cuts that statement out before parsing); the type of the expression left of the `.`; and an answer in well under half a second, which likely means the in-process compiler. This is the stage that drives the "compiler as a library" work. It gets its own plan section before it is built.

**Stage 3: error underlining.** The cheapest of the three: `ez check` reports its error as data (file, line, column, end, message), which is the same addition the Rain editor plans in `PLAN_EDITOR.md` E2 and is built once for both. `Ez.ISP` runs it on save and sends `textDocument/publishDiagnostics`. One underline at a time until the compiler can go on after an error. `PLAN_ALL.md` proposed doing this first for that reason; it is third here because that is your order, and it can move up at any time without changing the rest.

**Not planned:** highlighting (the grammar does it), refactoring tools (`TODO.md`).

## What you do

Nothing before stage 1 is built. When it is:

1. Build the server: `dotnet build Ez.ISP`. I can run this here; it writes only inside the repository.
2. Make sure VS Code can find three things. It reads the environment once, when it starts, so start it after they are set:
   - `ez` on the PATH (it is, here: `D:\Projects\Ez\Ez.Driver\bin`).
   - `EZLIB` and `EZLIBC`, as for a build.
   - The server: either `D:\Projects\Ez\Ez.ISP\bin` on the PATH, or the setting `ez.isp.path` with the full path of `ez-isp.exe`.
3. In VS Code: **Developer: Reload Window**. The link you made does the rest.
4. Open a `.z` file and look at **Output**, channel **Ez**: it says which server it started. Then F12 on a name.

Nothing here needs Node, `npm`, a packaged `.vsix`, or a change outside the two repositories and your VS Code settings.

## Decisions

1. **The extension: B (one file, no dependencies)?** Recommended. A is the fallback, and the server is the same either way.
2. **Stage 1 resolves through a new `ez define` command, with a lookup by name as the fallback?** Recommended. The alternative is the lookup by name alone: nothing new in the compiler, but every jump on a common name such as `update` shows a list.
3. **The publisher in `package.json`: change `Reign Studios` to `reign-studios`?** Recommended when the extension gets code.

## Sources

Checked on 2026-12-28:

- [Programmatic Language Features](https://code.visualstudio.com/api/language-extensions/programmatic-language-features): the two ways to give a feature, and the provider and LSP method of each.
- [Language Server Extension Guide](https://code.visualstudio.com/api/language-extensions/language-server-extension-guide): the client is JavaScript or TypeScript; a server can be any executable over standard input and output.
- [Activation Events](https://code.visualstudio.com/api/references/activation-events): no `onLanguage` line is needed from 1.74.
- [Extension Manifest](https://code.visualstudio.com/api/references/extension-manifest): `main`, and the id as `publisher.name`.
- [Bundling Extensions](https://code.visualstudio.com/api/working-with-extensions/bundling-extension): why bundling is recommended when there are dependencies.
- The npm registry, for `vscode-languageclient` 12.0.0 and what it depends on.

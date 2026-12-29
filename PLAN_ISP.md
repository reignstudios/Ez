# Plan: the Ez ISP and the VS Code extension

Status: **Waiting for Ez Compiler Port.** Jump to definition and the error underline on save are built and in use (2026-12-29). The rest, in [Waiting for the port](#waiting-for-the-port), comes back when the compiler is ported from C# to Ez. Your decisions are recorded in [Decisions](#decisions).

A word on names: "ISP" here is the Ez server in `Ez.ISP`. The protocol an editor speaks to such a server is the Language Server Protocol, written LSP below.

## What you asked for

- Its own C# project in `Ez.ISP`. A thin shell, the bare minimum.
- No highlighting: the grammar file does that.
- Features in this order: jump to definition, the dropdown on `.`, error underlining.
- **Jump to definition only at first**, for you to review and test. The others come later, one at a time.
- No refactoring tools. That is now a line in `TODO.md`.
- The extension stays as small as it can be.
- Nothing is installed or set up for you. Setup steps are listed in [What you do](#what-you-do).

## What was there before stage 1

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
- Two settings: `ez.isp.path`, where the server's executable is (empty means `ez-isp` on the PATH), and `ez.isp.arguments`, the options it is started with.
- An output channel named `Ez`, where the extension writes what it started and any error of the server. This is how you see that the two are connected.

## The server: `Ez.ISP`

A C# console project beside `Ez.Driver`, added to `Ez.sln`, written in the plain style of the compiler (`AGENTS.md`, "C# Notes") so it ports to Ez with it. No NuGet package: JSON is read and written with `System.Text.Json` from the .NET library, through its reader and writer, which also work when the project is compiled ahead of time.

| File | Holds |
|---|---|
| `Ez.ISP.csproj` | A console program `ez-isp`, built to `Ez.ISP/bin` as the driver is to `Ez.Driver/bin` |
| `Program.cs` | The loop: read a message from standard input, answer on standard output, log to standard error |
| `Protocol.cs` | The `Content-Length` framing and the few JSON shapes of stage 1 |
| `Definition.cs` | Stage 1: from a position in a file to the places of a definition, by running `ez define` |

**Messages of stage 1:** `initialize` (the answer says: definitions, and no text of open files), `textDocument/definition`, `shutdown`, `exit`. Any other request is answered with "method not found", which LSP allows, and any other notification is dropped. There is no `Documents.cs` as first planned: with saved files only, the server keeps no text.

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
| `ez define <File> <line> <column>` | The record the name at that position resolved to | One record a line, the same fields | `Ez.ISP`, stage 1 | Built |
| `ez check Main -records` (also `build`, `run`, `test`) | No definition: the error, as a record of the kind `Error` with its file, line and column | One record, the same fields | The Rain editor (`PLAN_EDITOR.md` E2), and `Ez.ISP` stage 3 | Built |

**What changed to get there.** `ez find` used to parse the working folder alone, with a collector of its own. It is now an end point of the same pass as the others. It gained nodes and structure as a build has it. It lost two things: it needs `EZLIB` now, and it no longer finds a local (a local is not structure; `ez define` will find one, since it resolves statements). You said `find` may change as needed; say if you want either back.

**What `ez describe` gives the Rain editor**, checked against `Rain/Examples/GUI/Panels`: for a host such as `Desk.Scene`, each node as a record at the field that declares it, with the path of fields above it as its owner (`Desk.Scene.tools.move`), the traits it takes (`Rain.GUI.Button`), its fields with their types and whether each type is an aspect, its functions, and the file and line of each. Whether a record is generated follows from its file name (`Desk-gen.z`). The format is in the specification (`ez guide describe -text`).

**Rules of the record form**, so that two readers can rely on it:

- Every end point a program reads prints the same eleven fields. `find` and `search` are the form for people.
- A new field goes after the eleventh, never between. `PLAN_NODES.md` wants the values of a node there later, and writes the same records into an editing build as a table.
- What is not a definition is a record too, with its own kind: `NotFound`, `Invalid`, `Skipped`, `Stopped`, `Fallback`, `Error`.
- A `step` is a record of the kind `Step`, held by its function: one where the function has it (`@required` or `@optional` as its type) and one where its body is written.

**How `ez define` uses the pass.** With statements resolved, the compiler notes every name and every call it makes. The name at the position gives its definition, and the record is the one the walk made, or one made on the spot for a local. Those notes are also what "find all references" and an order by real uses for `ez search` would read, when they are wanted.

**Still open in the pass:** the compiler stops at its first error, so everything after it answers by name; and a field a trait declares answers by name, since its code is resolved once for each type that takes the trait.

**What stays different, and where:** only at the two ends. `find` and `search` take names, `describe` takes a path, `define` takes a position, and none takes an option. The ISP adds the protocol, and the Rain editor adds its scene files. None of them reads the tree itself.

## Stage 1: jump to definition

**Built.** The answer comes from the compiler's own resolution, with a lookup by name as the fallback.

| Part | Where | Does |
|---|---|---|
| `ez define <File> <line> <column>` | `Ez.Driver/Find.cs`, `Ez.Compiler/NameIndex.cs` | Runs what `ez check` runs, silently, and prints the record of what the name at that position resolved to |
| `Ez.ISP` | `Program.cs` (the loop and the messages), `Protocol.cs` (framing and JSON), `Definition.cs` (runs `ez define`, reads the records) | Turns `textDocument/definition` into one run of `ez define` in the folder of the program |
| The extension | `extension.js`, about 150 lines, no dependencies | Starts `ez-isp`, sends the request, shows the server's log in the output channel **Ez** |

**Your two switches** are options of the server, set in VS Code under `ez.isp.arguments`:

| Option | Does | Use it to |
|---|---|---|
| `-noSearchFallback` | A name that did not resolve gets no answer | See what the compiler itself fails to resolve. I suggest starting with it on. |
| `-noBuildSteps` | `ExecBeforeBuild` is not run before a jump | Jump in a Rain example without running `Rain.exe gen` each time |

Without them a jump runs `ExecBeforeBuild` first (your answer 4), and falls back to every definition of the word.

**What was checked, and how:**

- `ez define` on locals, parameters, fields after a `.`, calls of an overload, types, modules, names inside a text, nodes and trait fields of the Panels example: `Ez.Tests/Project/Define`, and by hand in `Rain/Examples/GUI/Panels`.
- The server: a recorded session piped into `ez-isp` by hand. It is not a test of the suite yet, since a project test can run only `ez`.
- The extension: run against a stand-in for the `vscode` module, with the real server behind it. That shows the file is sound and the two talk; it does not show VS Code loading it.

**Limits of stage 1:**

- **Saved files only**, and that is the target for a good while (your answer 3): a jump reflects the last save, and nothing interrupts typing.
- **About half a second for each jump** (0.4 s in a small program, 0.7 s in the Panels example): one process and a full check.
- **After the first error, by name.** The compiler stops there, so later names answer with every definition of the word, or with nothing under `-noSearchFallback`. The log names the error.
- **A field a trait declares answers by name**, for the reason above.
- **A type called to make a value** (`List<Int>()`) jumps to the `init` that runs, not to the type.
- **A module that is a folder without a file of its own** (`Kit` in `Kit.Tools`) has no place to jump to.
- **The program's folder is found from the file:** the highest folder reached through folders that hold `.z` files. A program kept inside another program's folder would be read as part of the outer one.

## The error on save

**Built** on 2026-12-29, as the last piece before the wait. When a `.z` file is saved, the extension tells the server, the server runs `ez errors <File>` for the program the file belongs to, and VS Code underlines the error where it is, which may be another file. The next save takes it away or moves it. Nothing runs while you type.

- One error at a time, since the compiler stops at its first.
- It costs one run of `ez` for each save, in the background, about as long as a jump.
- `-noErrors` in `ez.isp.arguments` switches it off.
- Checked from a terminal and against the stand-in for VS Code, not in VS Code itself.

## Waiting for the port

You tried stage 1 and it does what you wanted; a jump takes 1 to 2 seconds for you. That is the cost of one process and a full read and resolve for each question, and it does not get much better in this shape. So the rest waits for the compiler's port from C# to Ez, after which the server can hold a compiler and answer from memory.

| Waits | Why it waits |
|---|---|
| The dropdown on `.` | Needs an answer in well under half a second while a file is half typed: unsaved text, a parser that survives the statement being typed, and a compiler held in memory |
| A faster jump | The same: a compiler that stays loaded between questions |
| Jumps that stay exact after an error | The compiler must go on after its first error. Until then names after it are answered by name, or not at all with `-noSearchFallback`. |
| More than one underline | The same |
| A jump from a field a trait declares | Its code is resolved once for each type that takes the trait, so the name in the trait itself resolves to nothing |
| A jump to a module that is a folder | It has no file of its own to jump to |
| Switching the fallback back on | You run with `-noSearchFallback` to see what fails to resolve, and report it. If nothing unexpected shows after some use, take the option out of `ez.isp.arguments`. |
| A suite test for the server | A project test can run only `ez` today |

**Not planned:** highlighting (the grammar does it), refactoring tools (`TODO.md`).

## What you do

I installed nothing and changed nothing outside the two repositories. To connect them:

1. **Build the server and the driver:** `dotnet build Ez.ISP` and `dotnet build Ez.Driver` (both are in `Ez.sln`). **Close VS Code first**: while it runs, it holds `ez-isp.exe` open and the build cannot replace it.
2. **Tell VS Code where the server is.** In its settings (JSON):
   ```
   "ez.isp.path": "D:\\Projects\\Ez\\Ez.ISP\\bin\\ez-isp.exe",
   "ez.isp.arguments": ["-noSearchFallback"]
   ```
   Or leave `ez.isp.path` out and put `D:\Projects\Ez\Ez.ISP\bin` on the PATH.
3. **Make sure VS Code sees `ez` and `EZLIB`.** It reads the environment when it starts: `ez` on the PATH (`D:\Projects\Ez\Ez.Driver\bin`), and `EZLIB` and `EZLIBC` as for a build. Start it after they are set.
4. **Developer: Reload Window.** The link you made does the rest.
5. **Open a `.z` file, then Output, channel Ez.** It says `Started the Ez ISP` and `ez-isp started`. Then F12 on a name: each jump adds a line with the program's folder, the time, and what the compiler stopped at.

**If the extension does not load:** `package.json` now says `"publisher": "reign-studios"`, so its id is `reign-studios.ez`, which is what `extensions.json` already lists. The file `C:\Users\witte\.vscode\extensions\.obsolete` has an old entry `reign studios.ez-0.0.1`; it should not matter now, and deleting that one entry is safe if VS Code ignores the folder.

Nothing here needs Node, `npm`, a packaged `.vsix`, or a change outside the two repositories and your VS Code settings.

## Decisions

Answered by you on 2026-12-29:

1. **The extension is one file with no dependencies.** No `npm install`.
2. **`ez define` resolves through the compiler, with the lookup by name as the fallback**, and the fallback can be switched off (`-noSearchFallback`) to see what fails to resolve.
3. **Saved files only**, as the target for a good while, not only for stage 1. Noted in `TODO.md`.
4. **A jump runs `ExecBeforeBuild` first**, and that can be switched off (`-noBuildSteps`).
5. **The publisher is `reign-studios`.**

And earlier the same day: the investigation commands (`find`, `search`, `describe`, `define`) are end points of one pass and may take whatever shape the tools need; `search` stays as a command for people.

## Sources

Checked on 2026-12-28:

- [Programmatic Language Features](https://code.visualstudio.com/api/language-extensions/programmatic-language-features): the two ways to give a feature, and the provider and LSP method of each.
- [Language Server Extension Guide](https://code.visualstudio.com/api/language-extensions/language-server-extension-guide): the client is JavaScript or TypeScript; a server can be any executable over standard input and output.
- [Activation Events](https://code.visualstudio.com/api/references/activation-events): no `onLanguage` line is needed from 1.74.
- [Extension Manifest](https://code.visualstudio.com/api/references/extension-manifest): `main`, and the id as `publisher.name`.
- [Bundling Extensions](https://code.visualstudio.com/api/working-with-extensions/bundling-extension): why bundling is recommended when there are dependencies.
- The npm registry, for `vscode-languageclient` 12.0.0 and what it depends on.

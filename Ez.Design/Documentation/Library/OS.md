---
title: OS
description: The arguments a program was started with, and running another program.
nav_order: 7114
---

# OS

The module `Ez.OS` gives a program what it was started with, and runs a command of the system.

## Intent

A tool is told what to do on its command line, and often does part of its work by starting another program. `OS.arguments()` gives the first as a list of texts, and `OS.run` does the second and gives back the exit code. The entry point stays as it is, `init main()` with no parameters, so a program that reads no arguments has nothing to declare.

## Example

```ez
init main()
{
	var arguments = OS.arguments()                      # Without the program's own name.
	if arguments.count == 0 {
		IO.print("Usage: `OS.programName()` <name>")
		return
	}
	for argument = arguments.each() { IO.print("Got `argument`") }

	var code = OS.run("echo started by the shell")
	if code != 0 { IO.print("The command gave `code`") }
}
```

## Functions

| Function | Does |
|---|---|
| `OS.arguments() out List<Text>` | What the program was started with, in order, without its own name |
| `OS.programName() out Text` | The name the program was started by, as the system gives it. It may be a path. |
| `OS.run(command Text) Int` | Runs a command line through the shell of the system and waits for it. Gives its exit code. |

`OS` is found without a `using`, like everything in the module `Ez`.

## Limits at a glance

- `OS.run` gives -1 when the command could not be started, or did not end by itself.
- The command line is read by the shell of the system (`cmd` on Windows, `sh` elsewhere), so quoting follows that shell.
- The output of the command goes where the program's own output goes. It is not given back as a text.
- There is no environment variable, no working folder and no exit with a code yet. The C functions are in `C.Lib`.

## Specification

- [Modules: Program entry point](../../Specification/Modules.md#program-entry-point)

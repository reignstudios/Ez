---
title: Files
description: Reading and writing a whole file as text, asking what is at a path, and listing a folder.
nav_order: 7112
---

# Files

The module `Ez.Files` reads and writes a file as one text, says what is at a path, and lists a folder.

## Intent

Most programs that touch a file want all of it: a configuration to read, a result to write. `Files` does that in one call and hands back a `Text`, with nothing to open or close. What can go wrong with a file (it is not there, it cannot be written) is a `fail`, so the call says with `!?` what happens then.

A path is a text as the system takes it. `/` between folders works on every system.

## Example

```ez
init main()
{
	Files.write("notes.txt", "one, two\n") !? { IO.print("Cannot write notes.txt")  return }

	var text = Files.read("notes.txt") !? { IO.print("Cannot read notes.txt")  return }
	IO.write(text)

	var path = "notes.txt"
	if Files.exists(path) and !Files.isFolder(path) { IO.print("`path` is a file") }

	var names = Files.list(".") !? { return }           # The names in the working folder.
	for name = names.each() { IO.print(name) }
}
```

## Functions

| Function | Does |
|---|---|
| `Files.read(path Text) out Text` | The whole file as a text. Fails when the file cannot be opened or read. |
| `Files.write(path Text, text Text)` | Writes the text as the whole file, in place of what was there. Fails when the file cannot be opened or written. |
| `Files.exists(path Text) Bool` | Whether there is a file or a folder at the path |
| `Files.isFolder(path Text) Bool` | Whether there is a folder at the path |
| `Files.list(path Text) out List<Text>` | The names of the files and folders in a folder. Fails when the folder cannot be opened. |

`Files` is found without a `using`, like everything in the module `Ez`.

## Limits at a glance

- A file is read and written whole. There is no stream, no appending and no reading by line: split the text ([Text](Text.md), `split`).
- The bytes are taken as they are: no line end is changed and no encoding is checked. A text ends at the first NUL byte of a file that has one.
- `Files.list` gives names, not paths, without `.` and `..`, in the order the system gives them. It does not look into the folders it finds.
- Nothing creates, removes or renames a file or a folder yet. The C functions are in `C.IO`.
- On Windows a path is read in the code page of the system, so a name with characters outside it is not found.

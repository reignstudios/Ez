# What to run on Linux (and macOS) after the commits of 2026-12-30

Written for the session that pulls these commits on a Linux machine. None of this has run on macOS. Delete the file when the checks have passed there too.

**Linux x64, 2026-12-30 (Fedora 45, GCC 16.2.1): all seven passed.** The suite is 789 of 789. The three `Check` runs print `Unchanged <Resource>-gen.z` and change no file, `Rain set` leaves `Title.ini` as it was, `Rain` alone prints its three lines, and the line printed before a `fatal` is in `out.txt`.

Build the compiler first (`dotnet build Ez.Driver -c Release`), then:

1. **The whole suite**: `ez suite`. It was 784 of 784 on Windows. The tests below are the ones with a half that is written for Linux and macOS only, so look at them first when something fails.
2. **`ez suite FilesAndOS`**. `Files.list` uses `opendir` and `readdir` there (`Ez_files_open`, `Ez_files_next`, `Ez_files_close` in `Ez.Library.C/Ez.h`), and `Files.isFolder` uses `stat`. `OS.run` gives the exit code through `WEXITSTATUS`. Check: the names `list` gives have no `.` and `..`, a folder that is not there fails, and `OS.run("exit 3")` gives 3.
3. **`ez suite ExecBuild`**. The command of `ExecBeforeBuild` goes to `/bin/sh -c`. New: a command that starts with a path (`../Tools/bin/Gen Main`) is checked to be there before the shell is asked, and is given to the shell in quotes. The `Missing` folder of the test covers the message.
4. **The editor tool and its scenes**, which is the part that only ran with `.exe` until now:
	- In `Ez.Projects/Rain/Editor`: `ez build Editor`. It writes `bin/Rain` (no ending).
	- In `Ez.Projects/Rain/Examples/GUI/Title`, `Panels` and `Model`: `ez run Check`. Each has `ExecBeforeBuild = ../../../Editor/bin/Rain gen <Resource>` under `[Ez]`, so the first line of the build shows the tool running, and it prints `Unchanged <Resource>-gen.z`. A changed `-gen.z` file after this is a finding (line ends are the likely cause).
	- In `GUI/Title`: `../../../Editor/bin/Rain set Title panel.start Size "120, 40"`, then `git diff Title.ini`. Nothing changes: the comment above `[Ez]` stays, and the file ends as it did.
	- `../../../Editor/bin/Rain` with no arguments prints its three usage lines: `OS.arguments()` is empty, and the name of the program is not one of them.
5. **A `fatal` after a print**: `ez run` any program that prints a line and then stops with `fatal`, with its output sent to a file (`> out.txt 2> err.txt`). The printed line is in `out.txt`. `fflush(stdout)` before `abort()` is new.
6. **`ez suite UnhandledFault`**: a fault that reaches `main` prints the `message` of its error. `Ez__fault_report` in `Ez.h` reads it through an offset the compiler writes with `offsetof`.
7. **`ez suite FreeModule NodeErrors Color EnumJoin`**: compile time only, so they should not differ, but they are new.

Report what failed with the command and its output. A failure in 2 or 3 is most likely in `Ez.h` or `Ez.Driver/BuildCommands.cs`.

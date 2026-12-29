# Ez.Tests

The tests run with the compiler itself, the same way on every system:

```
ez suite                    # every test
ez suite Lists              # one test, by name
ez suite Lifetime Project   # a group of pass tests, or a kind: Pass, Fail, Project
ez suite Pass -Clang        # other options go to `ez test` of the pass tests
ez suite -help
```

It runs from any folder, on the `Ez.Tests` of the repository the compiler was built in. It uses `EZLIB` and `EZLIBC` when they are set, and the library of the repository otherwise. It prints the tests that fail and a summary, and exits with 0 when all passed.

| Kind | Where | Passes when |
|---|---|---|
| Pass | `Pass/<Group>/<Name>.z` | `ez test <Name>` succeeds |
| Fail | `Fail/<Name>/<Name>.z` | `ez check <Name>` fails |
| Project | `Project/<Name>/Test.txt` | every step holds |

`Pass/Shaders` holds programs with a shader module. Building one runs `glslangValidator`, so these tests need it on the machine (`Ez.Design/Specification/Shaders.md`, "What a build writes"). The fail tests and `Project/Shader` do not.

## Project tests

These cover what the driver does around a program: which modules it loads, and what it writes to `bin`. The test works on a copy of its folder in `Ez.Tests/bin`, which stays there when the test fails.

`Test.txt` has one step on each line. A line that starts with `#` is a comment. Paths are written with `/`, and hold no spaces.

| Step | Meaning |
|---|---|
| `in Folder` | The next steps work in this folder of the test |
| `pass build Main -rebuild` | Runs `ez` with these arguments and expects success |
| `fail check Main` | The same, and expects failure |
| `output TEXT`, `no-output TEXT` | The last `ez` printed the text, or did not. `\t` is a tab. |
| `loaded A B`, `no-loaded A B` | The last `ez` loaded all of these modules, or none of them |
| `file PATH`, `no-file PATH` | The file or folder is there, or is not |
| `text FOLDER TEXT`, `no-text FOLDER TEXT` | A file in the folder or below it holds the text, or none does |
| `snapshot FOLDER`, then `unchanged` | No file of the folder was written, added or removed since |
| `keep FILE`, then `same FILE` | The file has the text it had |
| `on Linux STEP`, `on Linux.X64 STEP` | Does the step only on this system, or system and architecture |

Steps that edit the copy:

| Step | Meaning |
|---|---|
| `create FILE TEXT`, `append FILE TEXT` | Writes a file, or adds a line to it. `\n` is a line end. |
| `replace FILE OLD => NEW` | Replaces a text in a file |
| `delete FILE` | Removes a file |
| `swap FILE TEXT` | Gives the file another text, with the same time and size |
| `age FILE` | Makes the file one day older |

Steps about `bin/cache/tree.ini`:

| Step | Meaning |
|---|---|
| `record FILE LINE`, `no-record FILE` | The source file has a record that holds the line, or has no record |
| `tree`, then `tree-changed file A.z, folder .` | Exactly these sections changed since |

## A machine without an Ez compiler

`ez suite -emit FOLDER -target Linux.X64` writes the C of the pass tests, the probe and `run.sh`. Copy the folder to the machine and run `sh run.sh`: it needs a C compiler and a shell.

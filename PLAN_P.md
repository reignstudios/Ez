# PLAN_P (work in progress)

Step P of `PLAN_ALL.md`: platforms and targets. Nothing here is built. Paragraphs marked **Decided** were settled with Philip (2026-12-24 and 2026-12-26); the rest is proposed, with questions at the end.

The step has two halves. The first is what a program needs to differ per platform: options, configuration sections, claimed files and `$Name`. The second is what the compiler needs to know about a platform: a target profile, a probe that measures it, and a way to run the tests there.

## What the compiler assumes today (checked 2026-12-26)

- **Sizes are constants of the compiler.** `RamLayout.cs` holds `addressSize = 8`, `long` as 4 bytes, `wchar_t` as 2, `long double` as 16 (8 under MSVC), and injects them into `Ez.RAM` as `def` constants (`Ez.RAM.longSize`). `C.z` builds its types from those (`struct Long @extern("long", Ez.RAM.longSize, ...)`). On Linux `long` is 8 and `wchar_t` is 4, so these are wrong there.
- **Layout queries refuse every other platform.** `MemoryLayout.resolve` throws "Memory layout queries currently require the Windows x64 target" unless the *host* is Windows x64. The register rule calls it for every function that returns a `struct` or `union`, so such a program does not compile on another host at all.
- **The register rule is written into the lowering.** `Lowering.cs`: a struct is returned by value when its size is exactly 1, 2, 4 or 8 bytes, and a result with a status when the value is 4 bytes or less.
- **Host and target are one thing.** `OperatingSystem.IsWindows()` decides the `.exe` suffix and the Clang arguments. Nothing names a target.
- **`Ez.h`** already has both paths for what it needs from the system (`VirtualAlloc` and `mmap`), behind `#if defined(_WIN32)`.
- **Tests** ran from Windows batch files (`ez suite` since 2026-12-26).
- **Configuration** has `[Ez]` and `[C]` sections with no platform part.

## 1. Options

**Decided: one vocabulary.** An option is a name that is on or off for a build. Everything in this plan that differs per platform is keyed by options.

- **Platform options** are turned on by the target: one system (`Windows`, `Linux`, `MacOS`) and one architecture (`X64`, `X86`, `ARM64`, `ARM32`, `RV64`, `RV32`). The list grows with the targets we verify, and a name outside it is an error and not a silent "off".
- **User options** belong to the program: `Editor`, `Demo`. **Built:** `Options = Editor, Demo` in `[Ez]` of a configuration file *declares* them, and `-with Editor` on the command line turns one on. Declaring is what lets a misspelled option in a section header be an error: a name that is neither built in nor declared is refused. (The first proposal had `Options` turn them on; a default-on option can be added when one is wanted.) A user option that has the name of a platform option is an error.
- **An option is an UpperCase word**, and is matched exactly. (Keys stay case-insensitive as today; section names with options are new, so they can be strict from the start.)
- **Built:** the C compiler is an option too (`GCC`, `Clang`, `MSVC`), turned on by the driver's choice. `[C.MSVC]` is then the place for the options only that compiler takes.

## 2. Configuration sections with options

**Decided** (2026-12-24): a section header may carry options after its name, and applies when all of them are on.

```ini
[C]                # Every build.
LibraryNames = SDL3

[C.Linux]          # Linux, any architecture.
IncludePaths = "/usr/include/SDL3/"

[C.Linux.X64]      # Linux on x86_64.
LibraryPaths = "/usr/lib64/"

[C.Windows]
LibraryExtras = -mwindows, -mconsole
```

- **Decided: a key given twice is a compile error.** The same key in two sections that both apply collides, and the error names both sections. Nothing is merged or overridden.
- This holds for every section: `[Ez.Linux]`, `[Defs.Windows]`.
- **Built:** the options of a header may be written in any order (`[C.X64.Linux]` is `[C.Linux.X64]`), since "all of them are on" has no order.
- **Built 2026-12-26** (`Target.cs`, `Parsing/Config.cs`; rules in `Modules.md`, "Options and targets"; test `Project/ConfigOptions`). A key twice in one section is an error as well. With `-target` for another machine the driver writes the C and stops before the C compiler.
- **A consequence to know:** a list cannot be split between `[C]` and `[C.Windows]`. An example whose `IncludePaths` holds one Windows path and one path inside the repository gives the whole key per system. The `.ini` files of the examples are not converted yet: they wait for the Linux values (question 4).
- This is also where the uncommitted Linux changes on Philip's machine go: they become `[C.Linux]` sections in the `.ini` files of the library and the examples.

## 3. Claimed files

**Decided: the `.ini` chooses files, and the language gains nothing.** Every `Name-Anything.z` belongs to module `Name` today and is always loaded. One added rule: a file that a section with options *claims* is loaded only when a section that claims it applies.

```ini
# Window.ini, beside Window.z
[Ez.Linux]
Claims = Window-Linux.z

[Ez.Windows]
Claims = Window-Win32.z

[Ez.Editor]
Claims = Window-Gizmos.z
```

- **Key name: `Claims`**, and "claim" is the word used in the compiler and the documentation. (Philip's suggestion; `Exclusives` was the other candidate.)
- A file that nothing claims is always loaded, as now.
- A file may be claimed by several sections (`[Ez.Linux]` and `[Ez.MacOS]` for one POSIX file). It is loaded when at least one of them applies. This is the one place where the same value under two applying sections is not a collision.
- `Claims` in a section without options is an error: it would claim nothing.
- A claim names a file of the module the `.ini` belongs to, by its file name. A name that matches no file is an error, on every platform, so a renamed file is caught where it is renamed.
- Every file still parses as a whole. A claimed file that is not loaded is not read at all, so an error in `Window-Linux.z` is found on Linux, or by `ez check -target Linux.X64` from Windows (section 6).
- This is what `Ez.RAM` does today by injection: platform values supplied from outside the source. After this step those can be an ordinary claimed file or `[Defs]` values.

## 4. `$`: looked up outside the source

**Decided: what follows the `$` chooses the table.**

| Written | Looked up in | Built in |
|---|---|---|
| `$Name` (an UpperCase word) | `[Defs]` sections | this step |
| `$"ABC123"` (a text) | `[IDs]` sections | the Rain steps (`PLAN_ALL.md`, "Rain: `$ID`, script files, and the compiler as a library", which writes it `$ID"..."`; this form replaces it) |
| `$if`, `$else`, `$end` (lowerCase) | options | not built: section 5 |

### `$Name`

```ini
# Thing.ini
[Defs]
MaxPlayers = 8

[Defs.Linux]
ConfigThing = Int8

[Defs.Windows]
ConfigThing = Int16
```

```ez
struct Thing = $ConfigThing
var players Array<Player, $MaxPlayers>
```

- `$Name` stands where a literal or a name stands, and is replaced by the value before the parser sees it. After that it is ordinary source: the name is looked up by the ordinary rules, from where the `$Name` is written.
- **The value is one literal** (a number, a text, `true`, `false`) **or one name**, which may be a path (`Ez.Math.Vec3D`). Nothing longer: no expressions, no generic arguments, no marks. A value that is longer is an error in the `.ini`.
- A `$Name` with no value for the target is an error that says which sections were looked at. There is no "empty" default.
- Collisions follow section 2.
- Proposed lookup: the `.ini` of the module the source file belongs to, then the target profile (section 6), which is where the compiler's own values live. An entry module that overrides a library's value is a real use (a game sets a library's limit), and is left open: question 2.
- **Cache.** The value is part of the parsed text, so the cache of a build is per set of options and `[Defs]` values. Today it is per entry module.

## 5. The preprocessor (outline only, not built)

**Decided: reserved now, built only when a roadblock needs it**, that is, when the alternative is a hacky workaround. `$if`, `$else` and `$end` are reserved so nothing else takes the names.

```ez
$if Windows
init main()
$else
func entryPoint() C.Int
$end
{
	...
}
```

- The condition is one option, or `!Option`. No expressions, no `$define`, no values, no `$elif`.
- Each of the three stands alone on its line.
- It works on lines before the lexer: skipped lines are not read, so they are outside every scope by construction. That is the property claimed files have for a whole file, here for a chunk.
- It reads the options of section 1. It adds no vocabulary.
- The cost: a skipped chunk is invisible to the compiler and to tools, so it is checked only where it is taken.
- Open when it is built: whether it nests.

## 6. The target profile

A target is a system and an architecture: `Windows.X64`, `Linux.ARM64`. The profile is everything the compiler knows about one.

- **Host and target are separate.** `ez build Game -target Linux.X64` on Windows writes the C for Linux and stops before the C compiler, unless a cross compiler is configured. Without `-target` the target is the host. This matters more than it looks: .NET does not run on every machine we want to reach (32-bit RISC-V), so for some targets the only way is to write the C here and compile it there.
- **The profile is an `.ini` file**, one per target, in the library package (proposed: `Ez.Library/Targets/Linux.X64.ini`). It is the "platform `.ini`" Philip described: `[Defs]` values the compiler and the library read.
- **What is in it:**
	- Sizes and alignments of the C types: `char`, `short`, `int`, `long`, `long long`, `float`, `double`, `long double`, a pointer, `size_t`, `wchar_t`. These replace the constants in `RamLayout.cs`, and `Ez.RAM.longSize` and the others get their values from it.
	- Whether `char` is signed, and the byte order.
	- The alignment of 8-byte numbers inside a struct, which is not always 8 (it is 4 on 32-bit x86 Linux). `MemoryLayout` assumes natural alignment today.
	- The register rule, by family (below).
	- The executable suffix, and the C compiler's default name and link arguments.
- **`MemoryLayout`** loses its Windows-only guard and computes from the profile. 32-bit targets then show the places that assume an 8-byte pointer (`Count` is `C.Size`, `genID` is pointer-sized, the header layouts): expect a pass of plain bugs there.
- **The generated C checks the compiler's layouts.** For every type whose size the compiler computed and used (`T.memSize`, an allocation, the register rule), the C gets a compile-time assert that `sizeof` and the alignment agree. A wrong profile then fails at C compile time with the type's name, on every platform, and not as memory corruption at run time. This is the main safety net of the step, and it is cheap.

### The register rule is a speed choice, not a correctness one

This changes what we need to measure. Ez chooses between returning a struct by value and passing a destination pointer. Both are correct C on every platform; the C compiler does the right thing either way. A wrong rule costs a copy, and never a wrong result. So:

- The rule comes from the platform's documented convention, by family. There are few: Windows x64 (1, 2, 4 or 8 bytes), System V x64 and the two ARM64 conventions (up to 16 bytes, with field classes), RISC-V (up to two registers), and the 32-bit ones (mostly "nothing but primitives").
- A target whose family is unknown uses "primitives only", which is always correct.
- The benchmark of `TODO.md` ("Phase 6 tuning") says whether a rule is worth refining. That is optional work per target, not a gate.

An earlier note in `PLAN_ALL.md` wanted the probe to measure how each struct shape is returned. That cannot be asked of a C compiler from inside a C program in a portable way; it means reading assembly per architecture. Given the paragraph above it is not needed.

## 7. The probe

**Asked for by Philip: one small C program that gives a snapshot of a platform in one run, as a step before any Ez-made C is built there.** Proposed place: `Ez.Utils/Probe/Probe.c`, one file, C90 with a few guarded extras, no dependencies.

- **It prints a target profile.** The output is the `.ini` of section 6, ready to save as `Targets/<System>.<Arch>.ini`. Measuring a new platform and adding it are the same act, and running it on a known platform and comparing with the stored file is the regression test.
- **What it measures:**
	- Every size and alignment listed in section 6, the signedness of `char`, the byte order.
	- The padding of a handful of struct shapes (a byte then an 8-byte number, a byte then a pointer, an 8-byte number in a union, a flexible array at the end), which is what tells us the in-struct alignments.
	- What the compiler calls itself and which C standard it runs as.
	- Whether the pieces `Ez.h` needs are there: `mmap` or `VirtualAlloc` and the page size, a thread-local keyword (for step 5), 64-bit integers, `atexit`.
- **For step 5** (built 2026-12-27; `Threads.md`, "State for each thread"). Checks 40 to 44 and the `[Probe]` lines `Threads`, `StaticLock`, `Cores` and `ThreadLocalCost`. On Windows x64 with GCC 16.2 (MinGW-w64, MSYS2) the cost is about 1.2 times a plain read, at `-O0` and `-O2`: this GCC does not emulate thread-local storage with a call. On Linux x64 (Fedora 45, glibc 2.44, 8 cores, 2026-12-27) the pthread half passes with GCC 16.2.1 and Clang 23.1.8, at `-O0` and `-O2`, linked with `-pthread` and without it (this glibc holds the threads itself): `Threads = pthread`, `StaticLock = PTHREAD_MUTEX_INITIALIZER` of 40 bytes, and a cost of 0.93 to 1.00 times a plain read (1.2 to 1.9 nanoseconds for either). A build with `-DPROBE_NO_THREADS` passes too, and the emitted `run.sh` passes its 168 tests with both compilers. Beside the thread-local keyword, the probe reports:
	- what one read of a thread-local variable costs next to a plain global (a timed loop, printed as a ratio), since MinGW emulates thread-local storage with a call;
	- that a lock with a constant initial value exists and works (`SRWLOCK_INIT`, `PTHREAD_MUTEX_INITIALIZER`), which `@shared` relies on;
	- that a thread can be started and waited for, and what is needed to link it (`-pthread`);
	- the number of cores.
- **It is also the smoke test.** It allocates and frees through the same calls `Ez.h` uses, returns a few structs by value and through a pointer and checks the contents, and exits with 0 or with a number that names the check that failed. If the probe fails on a machine, nothing of Ez is tried there until it passes.
- **First check here:** on Windows x64 its output must give exactly the constants in `RamLayout.cs` today.

## 8. What we test for on each platform

Not every edge case. Three things, in this order, and each stops the next if it fails:

1. **The probe passes and its profile is stored.** This answers "is the C environment what we think it is".
2. **The pass suite builds and runs.** The tests check themselves and report by exit code, so "run" needs nothing clever. The layout asserts of section 6 are checked by the C compiler along the way. This answers "does Ez-made C behave the same there".
3. **One real program**: an example from `Ez.Examples` everywhere, and a Rain example where the machine has a screen and SDL3 with a GPU.

What we do not run per platform: the fail suite and the project tests. They test the compiler, which runs on the host, and give the same answer everywhere.

What we look for beyond "it builds and runs":

- A size or alignment that differs from the profile (caught by 1 and by the asserts).
- 32-bit: values that were quietly 64-bit (`Count`, IDs, indexes).
- A different C compiler or standard library complaining about C that GCC on Windows accepts.
- Byte order, if we reach a big-endian machine; nothing is known to depend on it, and nothing has checked.

**Running the suite where .NET is not available.** **Built** as `ez suite -emit Folder -target X`: it writes the C of every pass test and one small shell script that compiles and runs them and prints the failures. The folder is copied to the machine. Where .NET runs, `ez suite` runs the tests directly.

## The first pass on the AgentSSH machines (Philip, 2026-12-27)

Kept small on purpose, so that dependencies do not stall it as Box3D and Assimp did on the Linux laptop:

- **Run**: the probe (with the thread items of section 7), the test suite, and the `Ez.Examples` builds. That is the data the C optimisation work and step 5 need.
- **Skip**: the Rain examples that need other libraries, `Animation`, `Astroids` and `Physics`, on every new platform. On macOS, every Rain example, until there is a shader backend SDL3 can use there (Metal).
- **A second pass, later**: the HLSL backend, which can be tested on Windows here, and the Metal one, grouped into one task that uses AgentSSH again.
- Step 5 waits for this pass: 5a needs to know which thread-local form each target has.

## Order of work

1. **Options and sections** (built 2026-12-25, except converting the examples' `.ini` files): the target as a name, `-target`, `-with`, `[Section.Option]`, the collision error. The Linux configuration changes go in here.
2. **The target profile** (built 2026-12-25): `Ez.Library/targets/<System>.<Arch>.ini`, `Ez.RAM` and `MemoryLayout` reading it, host and target separated, the register rule by family (`Returns = Windows64`, `Registers16` or `Primitives`), the layout asserts in the C (`EZ_LAYOUT` in `Ez.h`). The folder is lowerCase so it is never searched for modules. Windows x64 is the measured profile; Linux x64 and ARM64, macOS x64 and ARM64 and Windows ARM64 are written from the documented conventions and wait for the probe. The suite passes under all three return rules on Windows (`EZ_RETURNS` forces one, for compiler development). The asserts found two wrong layouts in the compiler on their first run: a weak item behind a pointer (`Item[]` with `Thing!`) was counted as a weak reference, and a trait binding in a field was counted as one pointer.
3. **The probe** (built 2026-12-25: `Ez.Utils/Probe/Probe.c`, with `Ez.Utils/README.md`). On Windows x64 with GCC its output gives exactly the stored profile, and it builds without warnings as C90 and as C23. Not yet run anywhere else.
4. **Claimed files** (built 2026-12-25: `ConfigFile.collectClaims`, `ModuleLoader.applyClaims`, test `Project/ClaimedFiles`).
5. **`$Name`** (built 2026-12-25: `Parser.readDef`, `Parsing/Defs.cs`, test `Project/Defs`). Lookup is the module's own `.ini` and then the target profile; the entry module overriding a library's value stays open (question 2). No profile holds a `[Defs]` value yet, so that half of the lookup is not exercised by a test.
6. **One test runner everywhere** (built 2026-12-26: `ez suite`, in `Ez.Driver/Suite.cs`, `ProjectTest.cs` and `SuiteEmit.cs`; described in `Ez.Tests/README.md`). It replaces the batch, PowerShell and shell runners, and `-emit` writes the C of the pass tests for a machine without .NET. The project tests are lists of steps (`Test.txt`) and run on Linux too. Not yet run on Windows.
7. **The first other platform**, most likely Linux x64, through the three checks of section 8. Then ARM64 and macOS, then a 32-bit one.
8. Specification and documentation with each item: `Modules.md` ("Configuration files"), `CallingConventions.md`, `CInterop.md`, and the Tooling pages.

Items 1 to 6 need no other machine. Item 7 needs AgentSSH or a run by Philip.

## Picking up on Linux (written 2026-12-26)

**Done on Linux x64 (Fedora 45, 2026-12-26):** steps 1 to 4. The probe passes with GCC 16.2.1 and Clang 23.1.8 and gives exactly the stored profile, which is now marked as measured. The compiler builds and `Hello` runs. The suite (`ez suite`): 601 of 601 with GCC, project tests included, and 158 of 158 pass tests with Clang and from the emitted C. One bug was found: a module that only declares C (`C.Math`) did not have its `LibraryNames` linked, which Windows hid because its C runtime holds the math functions. Step 5: the Rain examples Hello, Planets, Fleet and Shapes run.

**Struct returns measured on Linux x64 (2026-12-26, GCC 16.2.1 and Clang 23.1.8 at `-O2`, which agree on every shape).** 36 shapes, read from the assembly (a function without parameters that reads `%rdi` was handed a destination) and from Clang's IR (`sret`). Every struct or union of 16 bytes or less comes back in registers, whatever its fields: bytes, integers, floats, doubles, mixed, nested, a union, a lone `long double`. Everything of 17 bytes or more goes through a destination. So `Registers16` is exact for whether a destination is needed; the field classes only choose which registers. The script is `Ez.Utils/Probe/Returns.sh`. Two cases the compiler did not use were built the same day: a value with its status (`[Result]`) is returned by value whenever the pair is 16 bytes or less, which includes a 12-byte value such as three `Float32`, and a weak reference is returned by value under `Registers16` (test `Types/ReturnRegisters`). Windows x64 is unchanged.

For the session that continues this on a Linux machine. Items 1 to 6 above are built and were only ever run on Windows x64 with GCC. Nothing below has been tried.

**What the machine needs:** `gcc` or `clang`, and the .NET 11 SDK to build the compiler (`Ez.Driver` targets `net11.0`).

**In this order; each stops the next if it fails (section 8):**

1. **The probe.** `cc -pthread Ez.Utils/Probe/Probe.c -o probe && ./probe`. It must exit with 0 and end in `Checks = passed`. Compare what it prints with `Ez.Library/targets/Linux.X64.ini`, which was written from the documented convention and not measured. Where they differ the probe is right: replace the file with the probe's output and change its header line to say it was measured.
2. **Build the compiler.** `dotnet build Ez.Driver/Ez.Driver.csproj -c Release`. The program is `Ez.Driver/bin/ez`. Set `EZLIB` to the `Ez.Library` folder and `EZLIBC` to `Ez.Library.C`.
3. **One program.** A folder `Hello` with `Hello.z` holding `init main() { IO.print("hello") }`, then `ez run Hello` in it. Expect trouble here first: the driver has only ever started a C compiler on Windows (`Ez.Compiler/Building/Builder_C_CC.cs`), and `Ez.h` has a Linux branch for its page allocator that has never been compiled.
4. **The suite.** `ez suite` runs every test.
5. **A real program**: one from `Ez.Examples`, then a Rain example (`Ez.Projects/Rain/Examples/Hello`) if SDL3 with a GPU is there. The examples' `.ini` files give Windows paths in `[C]`: move those to `[C.Windows]` and add `[C.Linux]`. Shaders are built with `scons` in the example folder; without them a Rain example stops with "Unhandled fault: Problem".

**Without .NET on the machine:** on another machine, `ez suite -emit Folder -target Linux.X64` writes the C of all pass tests with a `run.sh`; copy the folder over and run `sh run.sh`. That covers steps 1 and 4 and not the compiler itself.

**What to send back:** the output of the probe, the first error of each step that fails with the command that gave it, and the summary line of the suite.

**Things a new session would otherwise have to find out:**

- `AGENTS.md` holds the rules of the repository: the specification first and each rule once, C# in the plain style that ports to Ez, the tests to run.
- Philip pushes. Commit locally and do not push or open a pull request unless he asks.
- Ignore `Ez.Examples/_test`.
- `ez test`, `ez check` and `ez parse` read every file of the folder; `ez build`, `ez run` and `ez write` read only what the program reaches.
- `EZ_RETURNS=Primitives` (or `Windows64`, `Registers16`) forces the rule for returning a struct, to tell a wrong profile from a wrong compiler.
- A layout the compiler computed wrongly shows as a failed `EZ_LAYOUT` line when the C is compiled, with the name of the type. That is the check working: fix `Ez.Compiler/Syntax/MemoryLayout.cs` or the profile, not the assert.
- Known and in `TODO.md`: the fixed-size numbers declare their alignment as their size, which is wrong inside a struct on 32-bit x86; `Registers16` ignores field classes.

## Questions

1. **User options**: both `-with Editor` and `[Ez] Options = ...` in the entry `.ini`, as proposed?
2. **`[Defs]` lookup**: only the module's own `.ini` and the target profile, or may the entry module's `.ini` override a library's value?
3. **The C compiler as an option** (`[C.MSVC]`): yes?
4. **The uncommitted Linux changes**: can they be committed as they are, so item 1 starts from them?
5. **Remote machines**: what may be installed and what may be left behind on the machines AgentSSH reaches? The probe and the emitted tests need only a C compiler and a shell.

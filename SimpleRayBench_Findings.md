# SimpleRayBench: Ez against Rust, findings so far

Written 2026-12-27 from one machine. Every run and number behind this page is in `SimpleRayBench_Result.txt`. This page is the summary, and the list of what to repeat on other machines.

## Where it stands

- **On whole cores Ez (GCC) and Rust are equal.** One CPU: Ez 79.39 s, Rust 79.59 s. Two separate cores: 40.17 s and 40.33 s.
- **On threads that share a core Rust is 3.5% faster.** Both threads of one core: Ez 74.49 s, Rust 71.92 s. On all 8 threads: Ez 19.68 s, Rust 19.07 s (3.2%).
- **The cause is memory traffic, not cycles.** For the same picture and the same cycle count (343.3 billion each on two cores), the Ez build runs 8% more instructions, 44% more loads, 2.2 times the stores, and 7 times the store-to-load forwards. That is free while a thread has a core to itself. Two threads on one core divide its load and store capacity.
- **The extra traffic comes from how GCC lays out the arithmetic, as far as it was traced.** In the hottest loop (the sphere test of the fog and shadow loops):
	- Rust (LLVM) loads `x` and `y` of a vector with one instruction and computes them together (`movsd`, `subps`, `mulps`). GCC loads and computes each float alone.
	- Rust keeps the fog brightness sum in a register. GCC keeps it on the stack and loads and stores it on every step.
	- Nothing in that loop is overhead of the generated C: no copies of structs, no calls, no checks.

## Machine

AMD Ryzen 5 7520U (Zen 2, 4 cores, 8 threads; CPUs 0-1, 2-3, 4-5, 6-7 are pairs on one core), Fedora Silverblue 45, GCC 16.2.1, Clang 23.1.8 (linked by `ld.bfd` with the LLVMgold plugin), rustc 1.100.1. Ez at `758dd404`, SimpleRayBench at `798a6dc` with `[C] Standard = C11` added to `Ez/Benchmark.ini`.

## Tried, with no gain

Each was measured, most on the generated C by hand, so none needed a compiler change to find out.

| Tried | Result |
|---|---|
| `restrict` on every pointer parameter of the module (49 functions) | GCC 20.01 s without, 20.06 s with. Clang 22.04 s and 21.99 s. |
| Small struct receivers by value (80 methods of the vector, normal and colour types) | Instructions, loads, stores and cycles the same to 4 digits. GCC sees through the pointer once the method is inlined. |
| `-fno-math-errno` on every module and the link | 19.74 s without, 19.77 s with. |
| `InlineLimit = 4000` | GCC: the same time. Clang: the same binary, byte for byte. |
| Less inlining (`noinline` on `isInShadow`, on `blocksLight`, or on `gatherFog` and `gatherLight`) | Worse each time: 345 to 381 billion cycles against 343. |
| `tuple Path` against three `ref` parameters | The same within 0.3%. |
| Frames allocated inside the timed part (Rust allocates before its timer) | The add loop takes 0.0014 to 0.0035 s. |

What did help: `Tasks.await()` running tasks while it waits (commit `758dd404`). Before it, Ez rendered on 7 of 8 threads and was 5.3% behind.

## Under Clang: Ez's C against the hand-written C

Second session, 2026-12-27. Both built with Clang 23 at `-O3`, same movie, two separate cores (`taskset -c 0,2`), billions.

| Build | Cycles | Instructions | All 8 threads |
|---|---|---|---|
| Ez's C | 380 | 976 | 21.8 s |
| Ez's C, `-fno-math-errno` on every module and the link | 367 | 913 | 20.9 s |
| Ez's C, `-fno-math-errno -fno-slp-vectorize` | 359 | 929 | 20.35 s |
| Hand-written C | 353 | 977 | 20.5 s |
| Hand-written C, `-fno-math-errno` | 348 | 946 | 20.1 s |
| For comparison, first session: Ez's C under GCC, and Rust | 343 | 918 and 852 | 19.7 s and 19.1 s |

- **`-fno-math-errno` is worth 3.5% to 4% under Clang** (it gave nothing under GCC). With `errno`, Clang keeps a call to `sqrtf` for a negative argument inside the fog loop, and around it spills the fog sum and the fog position to the stack on every step. Without it the loop holds no call and no store, and the sum is in a register.
- **Clang's pairing of `x` and `y` (SLP) costs 2% on this processor** once `errno` is off (0.6% with it on). GCC pairs nothing and is the fastest on Ez's C. Not tried on another processor.
- **What is left to the hand-written C is 1% to 3%**, and by samples it is in the sphere test, where the two loops differ by two instructions. Not explained further.
- **Tried, and no difference:** objects padded to 64 bytes and aligned (Ez's build does 4.4 billion loads that cross a cache line, the hand-written C 30 million: in 175 of 200 frames the object list starts on a line and the centre of the second object lies across two; removing them all changes the cycles by 0.3%); `-falign-loops=32`; `-mtune=znver2` (0.6% to 0.9%); `-O2`; denormals as zero.
- **The three programs time the same work.** C: starting 7 threads, the render, joining them. Rust: the same. Ez: creating the 200 frame tasks (0.003 s) and the render, with its worker threads already running. All three allocate the movie outside or nearly outside the timer, print one line for each frame inside it, and save the file after it. Ez reads the wall clock (`timespec_get`), the other two a monotonic clock.

## Final tests (2026-12-28)

- **`restrict` and receivers by value together change nothing under GCC**, as each alone. Four builds of the generated C (unchanged, `restrict` on the pointer parameters of 217 functions of `Benchmark.c` and `Ez_Math.c`, receivers by value on 80 methods, both), two cores: 343.2, 344.9, 343.1 and 343.6 billion cycles, loads 168.2 to 168.7, stores 11.9 to 12.2, the same movie.
- **Why GCC keeps the fog sum on the stack: it has no register left.** GCC holds each float of each vector in a register of its own, and its fog loop uses all 16 `xmm` registers. The sum is read and written once for each fog step, where the others are used for each object, so it is the one to go to the stack. Clang holds `x` and `y` in one register and has room. No statement about aliasing changes this.
- **The sphere test, Clang on Ez's C against Clang on the hand-written C.** The arithmetic is the same. Ez's multiplies the pair `x`, `y` and then takes `y` out of the product, twice (`mulps`, `shufps`, for the two dot products); the hand-written one takes `y` out of the difference once and multiplies singly: two instructions less for each sphere. Ez's walks its objects in one block of memory and tests one kind; the hand-written one loads a pointer for each object and tests two kinds.
- **The two extra instructions were the library's, and are fixed.** `dot()` of `V3D` and `V4D` was written `return me.dot(me)`, which passes the vector to itself by value; Clang then builds `x` and `y` of that copy as a pair, multiplies the pair and takes `y` out of the product. Written out like `V2D` already was (`(me.x * me.x) + ...`), Clang's sphere test is the one of the hand-written C. Two cores, Clang: 368.7 billion cycles before and 346.4 after, instructions 912.8 and 882.1. Through `ez build -O3`, all 8 threads: Clang 20.96 s before and 19.8 after, GCC 19.87 and 19.75 (the hand-written C: 20.5, Rust 19.0). Receivers by value did not do it (373.9 billion cycles).
- **For this processor (`-march=native`), all 8 threads:** GCC 19.9 s against 19.7 without, the same movie. Clang 18.3 to 18.4 s against 20.8 to 20.9, and another movie (`462bb06ac530`): with FMA instructions at hand Clang joins a multiplication and an addition into one, which rounds once and not twice. Rust without it: 19.0.

## Open

1. **Answered 2026-12-28: the 6% on the Windows PC is not the same effect.** There Rust leads on whole cores too ("On the Windows PC" below). What differs between the two machines is not found.
2. **Why Clang builds Ez's C slower than GCC:** mostly answered above (`errno` 3.5%, pairing 2%). The driver now passes `-fno-math-errno` to every module and the link under GCC and Clang (Clang through `ez build -O3`: 21.6 to 21.8 s before, 20.7 to 20.9 after; GCC 19.8 as before). On Windows: GCC unchanged (3.75 s both), Clang 4.32 s before and 4.09 to 4.27 after.
3. **Can GCC be brought to pack the vector arithmetic?** Not tried: `-march=x86-64-v3`, `-ftree-slp-vectorize` cost model options, or vector types in the C that Ez writes for its math types.
4. **Settled: the hand-written C does the same work.** Its movie differed in 92 bytes of 157 million, each by 1, from one rounding: the fog line multiplied `fogBrightness * volumeFogStep * .1f` first and the colour by the product, where Rust and Ez multiply the colour by each in turn. With that line of `C/Common/Benchmark.h` written in Rust's order (SimpleRayBench commit `a515993`; rebuilt on Windows with clang-cl, the movie matches there too) the movie is the one of Ez and Rust under Clang and GCC, and the times do not move (Clang 20.24 s, GCC 23.36 s). So it is a fair point of comparison. Still not looked at: why it is the slowest build under GCC.

## On the Windows PC

2026-12-28, measured again after `dot()` of `V3D` and `V4D` was written out (Ez at `cdccb05`). Ryzen 9 3950X (16 cores, 32 threads; CPUs 0-1, 2-3, ... are pairs), Windows 11, MSYS2 GCC 16.2, Clang 22 and MSVC 14.52 of Visual Studio. Ez built with `ez build Benchmark -O3 -use Tuple`. Pinned with `start /affinity`. Every movie is the same one.

All 32 threads, best of five in one session:

| Build | Time |
|---|---|
| Rust | 3.25 s |
| Ez, Clang, `InlineLimit = 4000` | 3.50 s |
| Ez, GCC, `InlineLimit = 4000` | 3.53 s |
| Ez, GCC (`-use Params`: 3.54) | 3.55 s |
| Hand-written C, clang-cl | 3.72 s |
| Ez, Clang | 4.06 s |
| Ez, MSVC | 5.50 s |

Pinned:

| Run | Ez (GCC) | Ez (Clang, limit) | Rust | Rust ahead of Ez (GCC) by |
|---|---|---|---|---|
| One CPU (mask `4`), two runs | 53.76 and 54.46 s | 52.84 and 53.44 s | 50.96 and 51.27 s | 5.5% |
| Eight separate cores (mask `5555`), best of three | 7.09 s | 6.98 s | 6.68 s | 6.1% |
| Eight cores, both threads of each (mask `FFFF`) | 6.53 s | 6.41 s | 6.03 s | 8.3% |
| One thread for each of the 16 cores (mask `55555555`), best of four | 3.78 s | 3.73 s | 3.50 s | 8.0% |

- **The `dot()` fix changes nothing here.** GCC 3.56 s before and 3.55 after, Clang 4.05 and 4.06, in one session. On the Linux machine it gave Clang 5%.
- **Rust is ahead on one CPU here**, where the two were equal on the Linux machine. So on this PC the difference is in the code the C compilers make for Windows, before any sharing of cores, and it is there under GCC and under Clang.
- **The second thread of a core gives almost nothing here**: 16 threads on 16 cores take 3.78 s, all 32 take 3.55.
- **`InlineLimit = 4000` is what Clang needs here** (4.06 to 3.50 s), and did nothing on Linux. Under GCC it gave 0.5% in this session and 2% to 5% in earlier ones, so it is not shown to help there.
- **The machine has two speeds**: the same binaries ran 5% slower two hours earlier (Rust 3.40 s, Ez under GCC 3.75). Compare inside one session only.
- Not done: a Linux build of the same commit on this processor, which would say whether it is the compiler build or the system.

## How to repeat it on another machine

Build, from `SimpleRayBench/Ez` and `SimpleRayBench/Rust`:

```
ez build Benchmark -O3 -use Params            # or -use Tuple, and -Clang
cargo build --release                         # or, without cargo:
rustc --edition 2021 -C opt-level=3 -C lto=fat -C codegen-units=1 -C panic=abort src/main.rs -o Benchmark
```

Find which CPUs share a core with `lscpu -e=CPU,CORE`. Then, for each program (Linux):

```
taskset -c 0   ./Benchmark        # one CPU: the speed of the code alone
taskset -c 0,2 ./Benchmark        # two separate cores
taskset -c 0,1 ./Benchmark        # both threads of one core
./Benchmark                       # everything
```

Rust starts one thread for each CPU it is given. Ez starts its usual number and they share the CPUs, which costs nothing measurable. Compare "Render Time" within one session only: the same binary moved by 0.8% between sessions here. Run each three times, in turns.

On Windows, `start /affinity <mask> Benchmark.exe` does what `taskset` does. With CPUs 0 and 1 on one core, mask `1` is one CPU, `5` two separate cores, `3` both threads of one core.

Counters (Linux, AMD names; `perf` is in the toolbox container `perf-tools` on the first machine):

```
perf stat -e instructions:u,cycles:u,ls_dispatch.ld_dispatch:u,ls_dispatch.store_dispatch:u,ls_stlf:u -- taskset -c 0,2 ./Benchmark
```

Numbers to compare against (two separate cores, billions):

| | Ez GCC | Rust |
|---|---|---|
| Cycles | 343.3 | 343.3 |
| Instructions | 917.5 | 852.0 |
| Loads | 168.2 | 116.8 |
| Stores | 11.9 | 5.3 |
| Store-to-load forwards | 17.7 | 2.4 |

To look at the hot loop, build the generated C (`bin/cache/Benchmark/C/src/*.c`) by hand with `-g` and without `-s`, then `perf record` and `perf annotate`. The commands the driver uses are in `bin/cache/Benchmark/build.ini`.

## How the hand tests were made

All on a copy of `bin/cache/Benchmark/C/src`, compiled with the flags from `build.ini` (`-std=c11 -flto -O3 -D_DEFAULT_SOURCE -I Ez.Library.C`, linked with `-lm -lpthread`), next to an unchanged copy built the same way.

- `restrict`: added after the `*` of every pointer parameter in the function definitions of `Benchmark.c`.
- Receivers by value: in every non-`void` method of `EzMathV?D_CFloat`, `EzMathN?D_CFloat` and `BenchmarkColor`, `struct T* me` became `struct T me`, `me->` became `me.`, `(*me)` became `me`, and each call lost the `&` of its first argument (or gained a `*`).
- Less inlining: `static inline` replaced by `__attribute__((noinline)) static` on the named functions.

The movie (`md5sum image.ppm`) stayed the same in every test, which is the check that an edit did not change what is computed.

## Appendix: the script of the receivers-by-value test

Run as `python3 byvalue.py <copy of bin/cache/Benchmark/C/src>`. It rewrites the `.c` files in place. For this experiment only: it knows the type names of this benchmark.

```python
# Experiment only: rewrites generated C so the receiver of small struct methods is passed by value.
import re, sys, glob, os
d = sys.argv[1]
files = sorted(glob.glob(os.path.join(d, '*.c')))
src = {f: open(f).read() for f in files}
TYPES = r'(?:EzMath[VN][234]D_CFloat|BenchmarkColor)'
defre = re.compile(r'^((?:EZ_INLINE_\w+ |static inline )?(?!void)[\w ]+?\**\s*)(' + TYPES + r'_me_\w+)\((struct ' + TYPES + r')\* me([,)])', re.M)
# 1. pick functions: non-void methods of the small types; a non-operator must not write `me`.
names = set()
skipped = set()
for f, s in src.items():
    for m in defre.finditer(s):
        name = m.group(2)
        end = s.find('\n', m.end())
        line = s[m.start():end]
        if line.rstrip().endswith('{'):
            body = s[end:s.find('\n}\n', end)]
            isOperator = '_me__' in name
            if not isOperator and re.search(r'me->\w+\s*(=[^=]|[-+*/]=)|\(\*me\)\s*=[^=]', body):
                skipped.add(name); continue
            names.add(name)
names -= skipped
callre = re.compile(r'\b(' + '|'.join(sorted(map(re.escape, names), key=len, reverse=True)) + r')\(')
out = {}
for f, s in src.items():
    res = []; pos = 0; inside = False
    lines = s.split('\n')
    new = []
    for line in lines:
        m = defre.match(line)
        isDef = False
        if m and m.group(2) in names:
            line = line[:m.start(3)] + m.group(3) + ' me' + line[m.end(3) + len('* me'):]
            isDef = True
            if line.rstrip().endswith('{'): inside = True
        elif inside and line == '}':
            inside = False
        if inside and not isDef:
            line = line.replace('(*me)', 'me').replace('me->', 'me.')
        # calls
        def fix(mm, line=line):
            return mm.group(0)
        i = 0; buf = ''
        start = len(m.group(1)) + len(m.group(2)) + 1 if isDef else 0
        buf = line[:start]; i = start
        while True:
            mm = callre.search(line, i)
            if not mm: buf += line[i:]; break
            buf += line[i:mm.end()]
            j = mm.end()
            if line.startswith('&', j): j += 1
            elif inside and re.match(r'me\s*[,)]', line[j:]): pass
            else: buf += '*'
            i = j
        new.append(buf)
    out[f] = '\n'.join(new)
for f, s in out.items(): open(f, 'w').write(s)
print(len(names), 'functions by value;', len(skipped), 'left:', sorted(skipped))
```

## Where to pick up

Nothing in the compiler, the library or the specification was changed for any of this; every test was made on copies of the generated C. The three open questions above are the next steps, in that order of cost: 1 needs only the Windows PC and `start /affinity`, 2 needs `perf` on the Clang build, 3 is an experiment on the generated C like the ones here.

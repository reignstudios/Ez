# Ez.Utils

Small tools that are not part of the compiler.

## Probe

`Probe/Probe.c` is one C file with no dependencies. Build it with the C compiler Ez will use on a machine and run it there:

```
cc -pthread Probe.c -o probe && ./probe > Linux.X64.ini
```

- It prints the **target profile** the compiler reads: the sizes and alignments of the C types, and how a struct is returned. Save the output as `Ez.Library/targets/<System>.<Architecture>.ini`. On a machine that already has a profile, the output should match it.
- It is a **smoke test** of what the Ez runtime (`Ez.h`) needs from the system: struct returns, 64-bit numbers, page and heap allocation, `atexit`, a thread-local variable, a lock that needs no setup, and threads that start and can be waited for. It exits with 0 when every check passed, and otherwise with the number of the first check that failed.
- Its `[Probe]` section holds what step 5 (threading) needs to know: the thread-local keyword, the kind of lock, the number of cores, and what a read of a thread-local variable costs beside a read of a plain global (`ThreadLocalCost`, a ratio; the three timed lines differ from run to run). Where a system has no threads, build with `-DPROBE_NO_THREADS`.

`Probe/run.sh` is the script that `ez suite -emit FOLDER` places beside the C of the pass tests: it runs the probe, then compiles and runs the tests.

`Probe/Returns.sh` measures how the C compilers of a machine return a struct: it compiles a list of shapes with `gcc` and `clang` and prints, for each, whether it comes back in registers or through a destination. The answer is what `Returns` in the target profile should agree with. It reads Clang's IR on every architecture, and the assembly on x86_64 with the System V convention; other architectures are to be added as they are measured.

Run the probe on a new machine before anything of Ez is tried there. See `PLAN_P.md`, sections 7 and 8.

## RayBench

`RayBench/README.md` is the record of Ez measured against Rust, C and C# on the SimpleRayBench ray tracer: the numbers on two machines, what was tried on the generated C and gave nothing, and the commands to measure it again. Read it before an optimisation of the generated C is tried. It is run by hand.

/* The Ez probe: one C file that describes the machine and C compiler it is built with.

   Build it with the C compiler Ez will use there, and run it:

       cc -pthread Probe.c -o probe && ./probe > Linux.X64.ini
       cl Probe.c && Probe.exe > Windows.X64.ini

   What it prints is the target profile the Ez compiler reads (Ez.Library/targets/<System>.<Architecture>.ini):
   the sizes and alignments of the C types, and how a struct is returned. The `[Probe]` section holds what else was
   seen; the compiler does not read it.

   It is also a smoke test of what the Ez runtime (Ez.h) needs from the system. It exits with 0 when every check
   passed, and otherwise with the number of the first check that failed, which the profile names as well.
   Nothing of Ez should be tried on a machine until this passes there. */

#include <stdio.h>
#include <stddef.h>
#include <stdlib.h>
#include <string.h>
#include <time.h>

#if defined(_WIN32)
	#include <windows.h>
#else
	#include <sys/mman.h>
	#include <unistd.h>
	#if !defined(PROBE_NO_THREADS)
		#include <pthread.h>
	#endif
#endif

/* --- What the machine is --- */

#if defined(_WIN32)
	#define PROBE_SYSTEM "Windows"
	#define PROBE_SUFFIX ".exe"
#elif defined(__APPLE__)
	#define PROBE_SYSTEM "MacOS"
	#define PROBE_SUFFIX ""
#elif defined(__linux__)
	#define PROBE_SYSTEM "Linux"
	#define PROBE_SUFFIX ""
#else
	#define PROBE_SYSTEM "Unknown"
	#define PROBE_SUFFIX ""
#endif

#if defined(__x86_64__) || defined(_M_X64)
	#define PROBE_ARCH "X64"
#elif defined(__aarch64__) || defined(_M_ARM64)
	#define PROBE_ARCH "ARM64"
#elif defined(__i386__) || defined(_M_IX86)
	#define PROBE_ARCH "X86"
#elif defined(__arm__) || defined(_M_ARM)
	#define PROBE_ARCH "ARM32"
#elif defined(__riscv) && (__riscv_xlen == 64)
	#define PROBE_ARCH "RV64"
#elif defined(__riscv) && (__riscv_xlen == 32)
	#define PROBE_ARCH "RV32"
#else
	#define PROBE_ARCH "Unknown"
#endif

#if defined(__clang__)
	#define PROBE_COMPILER "Clang"
	#define PROBE_VERSION __clang_version__
#elif defined(__GNUC__)
	#define PROBE_COMPILER "GCC"
	#define PROBE_VERSION __VERSION__
#elif defined(_MSC_VER)
	#define PROBE_COMPILER "MSVC"
	#define PROBE_VERSION "see MscVersion"
#else
	#define PROBE_COMPILER "Unknown"
	#define PROBE_VERSION "unknown"
#endif

/* A thread-local variable, as step 5 (threading) will need one. */
#if defined(__STDC_VERSION__) && __STDC_VERSION__ >= 201112L && !defined(__STDC_NO_THREADS__)
	#define PROBE_THREAD_LOCAL _Thread_local
	#define PROBE_THREAD_LOCAL_NAME "_Thread_local"
#elif defined(_MSC_VER)
	#define PROBE_THREAD_LOCAL __declspec(thread)
	#define PROBE_THREAD_LOCAL_NAME "__declspec(thread)"
#elif defined(__GNUC__) || defined(__clang__)
	#define PROBE_THREAD_LOCAL __thread
	#define PROBE_THREAD_LOCAL_NAME "__thread"
#else
	#define PROBE_THREAD_LOCAL
	#define PROBE_THREAD_LOCAL_NAME "none"
#endif

/* --- Measuring --- */

/* The alignment of a type as a field of a struct, which is what a layout needs. On some 32-bit targets this is
   smaller than what the compiler prefers for a variable. */
#define ALIGN_OF(type) ((int)offsetof(struct { char c; type value; }, value))
#define SIZE_OF(type) ((int)sizeof(type))

static void layout(const char *name, int size, int alignment)
{
	printf("%sSize = %d\n", name, size);
	printf("%sAlignment = %d\n", name, alignment);
}

/* --- Checks --- */

static int failed = 0;

static void check(int number, int passed)
{
	if (!passed && failed == 0) failed = number;
}

struct S1 { char a; };
struct S4 { int a; };
struct S8 { double a; };
struct S12 { int a; int b; int c; };
struct S16 { double a; long long b; };
struct S24 { double a; double b; double c; };
struct Mixed { char a; double b; char c; };

static struct S1 make1(void) { struct S1 s; s.a = 7; return s; }
static struct S4 make4(void) { struct S4 s; s.a = 1234567; return s; }
static struct S8 make8(void) { struct S8 s; s.a = 2.5; return s; }
static struct S12 make12(void) { struct S12 s; s.a = 1; s.b = 2; s.c = 3; return s; }
static struct S16 make16(void) { struct S16 s; s.a = 1.5; s.b = 99; return s; }
static struct S24 make24(void) { struct S24 s; s.a = 1.0; s.b = 2.0; s.c = 3.0; return s; }
static void fill24(struct S24 *s) { s->a = 4.0; s->b = 5.0; s->c = 6.0; }

static PROBE_THREAD_LOCAL int perThread = 5;
static int exitCalls = 0;
static void atExit1(void) { exitCalls += 1; }

static long pageSize(void)
{
#if defined(_WIN32)
	SYSTEM_INFO info;
	GetSystemInfo(&info);
	return (long)info.dwPageSize;
#else
	return (long)sysconf(_SC_PAGESIZE);
#endif
}

/* The page calls of the fixed allocator in Ez.h. */
static void *pageAlloc(size_t size)
{
#if defined(_WIN32)
	return VirtualAlloc(NULL, size, MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE);
#else
	void *page = mmap(NULL, size, PROT_READ | PROT_WRITE, MAP_PRIVATE | MAP_ANONYMOUS, -1, 0);
	return page == MAP_FAILED ? NULL : page;
#endif
}

static void pageFree(void *page, size_t size)
{
#if defined(_WIN32)
	(void)size;
	VirtualFree(page, 0, MEM_RELEASE);
#else
	munmap(page, size);
#endif
}

/* --- Threads, as step 5 (threading) will use them. Build with -DPROBE_NO_THREADS where there are none. --- */

#define PROBE_WORKERS 4
#define PROBE_STEPS 20000

/* A lock that needs no setup: `@shared` keeps one beside a variable, as a constant in the program's data. */
#if defined(PROBE_NO_THREADS)
	#define PROBE_THREADS_NAME "none"
#elif defined(_WIN32)
	#define PROBE_THREADS_NAME "Windows"
	#define PROBE_LOCK_NAME "SRWLOCK_INIT"
	static SRWLOCK sharedLock = SRWLOCK_INIT;
	static void lockShared(void) { AcquireSRWLockExclusive(&sharedLock); }
	static void unlockShared(void) { ReleaseSRWLockExclusive(&sharedLock); }
#else
	#define PROBE_THREADS_NAME "pthread"
	#define PROBE_LOCK_NAME "PTHREAD_MUTEX_INITIALIZER"
	static pthread_mutex_t sharedLock = PTHREAD_MUTEX_INITIALIZER;
	static void lockShared(void) { pthread_mutex_lock(&sharedLock); }
	static void unlockShared(void) { pthread_mutex_unlock(&sharedLock); }
#endif

static int coreCount(void)
{
#if defined(_WIN32)
	SYSTEM_INFO info;
	GetSystemInfo(&info);
	return (int)info.dwNumberOfProcessors;
#elif defined(_SC_NPROCESSORS_ONLN)
	return (int)sysconf(_SC_NPROCESSORS_ONLN);
#else
	return 0;
#endif
}

#if !defined(PROBE_NO_THREADS)
static long sharedCount = 0;
static int workersWrong = 0;

/* Each worker has its own `perThread`, which starts at 5 whatever the main thread did to its own. */
static void work(void)
{
	int i;
	int wrong = perThread != 5;
	for (i = 0; i < PROBE_STEPS; ++i)
	{
		perThread += 1;
		lockShared();
		sharedCount += 1;
		unlockShared();
	}
	if (perThread != 5 + PROBE_STEPS) wrong = 1;
	if (wrong)
	{
		lockShared();
		workersWrong += 1;
		unlockShared();
	}
}

#if defined(_WIN32)
static DWORD WINAPI workEntry(LPVOID unused) { (void)unused; work(); return 0; }
#else
static void *workEntry(void *unused) { (void)unused; work(); return NULL; }
#endif

static void runThreadChecks(void)
{
	int i;
	int started = 0;
	int joined = 0;
	int before = perThread;
#if defined(_WIN32)
	HANDLE workers[PROBE_WORKERS];
	for (i = 0; i < PROBE_WORKERS; ++i)
	{
		workers[i] = CreateThread(NULL, 0, workEntry, NULL, 0, NULL);
		if (workers[i] != NULL) started += 1;
	}
	for (i = 0; i < PROBE_WORKERS; ++i)
	{
		if (workers[i] != NULL && WaitForSingleObject(workers[i], INFINITE) == WAIT_OBJECT_0) joined += 1;
		if (workers[i] != NULL) CloseHandle(workers[i]);
	}
#else
	pthread_t workers[PROBE_WORKERS];
	int made[PROBE_WORKERS];
	for (i = 0; i < PROBE_WORKERS; ++i)
	{
		made[i] = pthread_create(&workers[i], NULL, workEntry, NULL) == 0;
		if (made[i]) started += 1;
	}
	for (i = 0; i < PROBE_WORKERS; ++i)
	{
		if (made[i] && pthread_join(workers[i], NULL) == 0) joined += 1;
	}
#endif
	check(40, started == PROBE_WORKERS);
	check(41, joined == PROBE_WORKERS);
	check(42, sharedCount == (long)PROBE_WORKERS * PROBE_STEPS); /* The lock held. */
	check(43, workersWrong == 0);                                /* Each thread had its own variable. */
	check(44, perThread == before);                              /* And left the main thread's alone. */
}
#endif

/* What one read of a thread-local variable costs beside one of a plain global. Each read is made by a function
   called through a pointer the C compiler cannot see through, so the address is found again for every read, as it
   is in a generated function that touches the runtime's state once. */
static int plainValue = 5;
static int readPlain(void) { return plainValue; }
static int readPerThread(void) { return perThread; }
static int (*volatile readPlainCall)(void) = readPlain;
static int (*volatile readPerThreadCall)(void) = readPerThread;

#define PROBE_READS 20000000L

static double timeReads(int (*volatile *call)(void))
{
	long i;
	long sum = 0;
	clock_t start = clock();
	for (i = 0; i < PROBE_READS; ++i) sum += (*call)();
	if (sum == 0) return 0.0;
	return (double)(clock() - start) * 1000000000.0 / CLOCKS_PER_SEC / (double)PROBE_READS;
}

static void runChecks(void)
{
	struct S24 big;
	unsigned char *page;
	unsigned char *block;
	size_t pageBytes = 64 * 1024;
	size_t i;
	int sum = 0;
	long long wide = 1;
	unsigned long long wrapped = 0;

	/* 1 to 9: structs of each size come back whole, by value and through a pointer. */
	check(1, make1().a == 7);
	check(2, make4().a == 1234567);
	check(3, make8().a == 2.5);
	check(4, make12().a == 1 && make12().b == 2 && make12().c == 3);
	check(5, make16().a == 1.5 && make16().b == 99);
	big = make24();
	check(6, big.a == 1.0 && big.b == 2.0 && big.c == 3.0);
	fill24(&big);
	check(7, big.a == 4.0 && big.b == 5.0 && big.c == 6.0);

	/* 10 to 19: numbers. */
	wide = wide << 40;
	check(10, wide == 1099511627776LL);
	wrapped = wrapped - 1;
	check(11, wrapped == 18446744073709551615ULL);
	check(12, sizeof(size_t) == sizeof(void *));
	check(13, sizeof(ptrdiff_t) == sizeof(void *));

	/* 20 to 29: memory, as Ez.h takes it. */
	page = (unsigned char *)pageAlloc(pageBytes);
	check(20, page != NULL);
	if (page != NULL)
	{
		for (i = 0; i < pageBytes; ++i) sum += page[i];
		check(21, sum == 0); /* Fresh pages are zeroed. */
		memset(page, 0xAB, pageBytes);
		check(22, page[0] == 0xAB && page[pageBytes - 1] == 0xAB);
		check(23, ((size_t)page % 16) == 0);
		pageFree(page, pageBytes);
	}

	block = (unsigned char *)malloc(100);
	check(24, block != NULL);
	if (block != NULL)
	{
		memset(block, 1, 100);
		block = (unsigned char *)realloc(block, 10000);
		check(25, block != NULL && block[0] == 1 && block[99] == 1);
		free(block);
	}
	block = (unsigned char *)calloc(16, 16);
	check(26, block != NULL && block[0] == 0 && block[255] == 0);
	free(block);
	check(27, pageSize() > 0);

	/* 30 to 39: the rest of what the runtime uses. */
	check(30, atexit(atExit1) == 0);
	perThread += 1;
	check(31, perThread == 6);

	/* 40 to 49: threads. */
#if !defined(PROBE_NO_THREADS)
	runThreadChecks();
#endif
}

int main(void)
{
	unsigned int one = 1;
	int littleEndian = *(unsigned char *)&one == 1;
	int charSigned = ((char)-1) < 0;
	const char *returns = "Primitives";
	double plainRead;
	double perThreadRead;

	runChecks();
	timeReads(&readPlainCall); /* Once unmeasured, to warm up. */
	plainRead = timeReads(&readPlainCall);
	perThreadRead = timeReads(&readPerThreadCall);

	/* How a struct is returned is a speed choice of the Ez compiler, taken from the platform's documented
	   convention; it is not measured here, and `Primitives` is always correct. */
	if (strcmp(PROBE_ARCH, "X64") == 0) returns = strcmp(PROBE_SYSTEM, "Windows") == 0 ? "Windows64" : "Registers16";
	if (strcmp(PROBE_ARCH, "ARM64") == 0 || strcmp(PROBE_ARCH, "RV64") == 0) returns = "Registers16";

	printf("# Target profile: %s on %s.\n", PROBE_SYSTEM, PROBE_ARCH);
	printf("# The sizes and alignments of the C types on this target, and how the compiler chooses to return a struct.\n");
	printf("# Measured by Ez.Utils/Probe/Probe.c, built with %s (%s).\n", PROBE_COMPILER, PROBE_VERSION);
	printf("# Save as Ez.Library/targets/%s.%s.ini\n", PROBE_SYSTEM, PROBE_ARCH);
	printf("\n[Layout]\n");
	layout("Address", SIZE_OF(void *), ALIGN_OF(void *));
	layout("Short", SIZE_OF(short), ALIGN_OF(short));
	layout("Int", SIZE_OF(int), ALIGN_OF(int));
	layout("Long", SIZE_OF(long), ALIGN_OF(long));
	layout("LongLong", SIZE_OF(long long), ALIGN_OF(long long));
	layout("Float", SIZE_OF(float), ALIGN_OF(float));
	layout("Double", SIZE_OF(double), ALIGN_OF(double));
	layout("WideChar", SIZE_OF(wchar_t), ALIGN_OF(wchar_t));
	printf("# `long double` differs between C compilers on some systems. This is %s; where another compiler\n", PROBE_COMPILER);
	printf("# gives other numbers, move these two lines to [Layout.%s] and add a section for the other.\n", PROBE_COMPILER);
	layout("LongDouble", SIZE_OF(long double), ALIGN_OF(long double));

	printf("\n[ABI]\n");
	printf("# How a struct is returned by value: Windows64 (1, 2, 4 or 8 bytes), Registers16 (up to 16 bytes), or Primitives (never).\n");
	printf("# A speed choice only: a struct that is not returned by value is written through a pointer, which is correct everywhere.\n");
	printf("Returns = %s\n", returns);

	printf("\n[Build]\n");
	printf("ExecutableSuffix = %s\n", PROBE_SUFFIX);

	printf("\n# What else the probe saw. The compiler does not read this section.\n");
	printf("[Probe]\n");
	printf("Compiler = %s\n", PROBE_COMPILER);
#if defined(_MSC_VER)
	printf("MscVersion = %d\n", _MSC_VER);
#endif
#if defined(__STDC_VERSION__)
	printf("CStandard = %ld\n", (long)__STDC_VERSION__);
#else
	printf("CStandard = C90\n");
#endif
	printf("LittleEndian = %s\n", littleEndian ? "true" : "false");
	printf("CharSigned = %s\n", charSigned ? "true" : "false");
	printf("CharBits = %d\n", (int)(sizeof(char) * 8));
	printf("SizeSize = %d\n", SIZE_OF(size_t));
	printf("EnumSize = %d\n", SIZE_OF(enum { probeEnumValue }));
	printf("BoolSize = %d\n", SIZE_OF(char));
	printf("FunctionPointerSize = %d\n", (int)sizeof(void (*)(void)));
	printf("MaxAlignment = %d\n", ALIGN_OF(long double) > ALIGN_OF(long long) ? ALIGN_OF(long double) : ALIGN_OF(long long));
	printf("PageSize = %ld\n", pageSize());
	printf("ThreadLocal = %s\n", PROBE_THREAD_LOCAL_NAME);
	printf("Threads = %s\n", PROBE_THREADS_NAME);
#if !defined(PROBE_NO_THREADS)
	printf("StaticLock = %s\n", PROBE_LOCK_NAME);
	printf("StaticLockSize = %d\n", SIZE_OF(sharedLock));
#endif
	printf("Cores = %d\n", coreCount());
	/* Timed, so these three differ from run to run. A call that reads a plain global, and one that reads a
	   thread-local variable, in nanoseconds; then the second over the first. */
	printf("PlainReadNanoseconds = %.2f\n", plainRead);
	printf("ThreadLocalReadNanoseconds = %.2f\n", perThreadRead);
	printf("ThreadLocalCost = %.2f\n", plainRead > 0.0 ? perThreadRead / plainRead : 0.0);
	/* Padding: a byte, an 8-byte number, a byte. 24 where an 8-byte number is aligned to 8; 16 where it is 4. */
	printf("MixedStructSize = %d\n", SIZE_OF(struct Mixed));
	printf("Struct12Size = %d\n", SIZE_OF(struct S12));
	printf("Struct16Size = %d\n", SIZE_OF(struct S16));
	if (failed == 0) printf("Checks = passed\n");
	else printf("Checks = failed at check %d\n", failed);

	return failed;
}

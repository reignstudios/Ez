#ifndef EZ_RUNTIME_H
#define EZ_RUNTIME_H

#include <stdint.h>
#include <stddef.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

/* --- Layout checks --- */

/* The compiler computes the size and alignment of each type from the target profile, and the C it writes asks the
   C compiler to confirm them. A failure here means the profile does not describe this machine or this C compiler:
   run the probe (Ez.Utils/Probe) and compare. */
#if defined(__STDC_VERSION__) && __STDC_VERSION__ >= 201112L
	#define EZ_LAYOUT(type, name, size, alignment) \
		_Static_assert(sizeof(type) == (size), "Ez computed another size for " #name ": check the target profile"); \
		_Static_assert(_Alignof(type) == (alignment), "Ez computed another alignment for " #name ": check the target profile")
#else
	#define EZ_LAYOUT(type, name, size, alignment) \
		typedef char name##__size_is_not_what_Ez_computed[(sizeof(type) == (size)) ? 1 : -1]
#endif

/* --- Inlining --- */

/* What the compiler writes before a function marked `@inline`: every call of it is to be replaced by its body.
   LOCAL is for a function of one file. SHARED is for one that other files call: it is written on the definition,
   where C99's `extern inline` keeps the symbol of the function, and `-flto` inlines it into the other files.
   MSVC has no such form for a function with a symbol, so there the linker decides (`/GL` and `/LTCG`). */
#if (defined(__GNUC__) || defined(__clang__)) && defined(__STDC_VERSION__) && __STDC_VERSION__ >= 199901L
	#define EZ_INLINE_LOCAL static inline __attribute__((always_inline))
	#define EZ_INLINE_SHARED extern inline __attribute__((always_inline))
#elif defined(_MSC_VER)
	#define EZ_INLINE_LOCAL static __forceinline
	#define EZ_INLINE_SHARED
#else
	#define EZ_INLINE_LOCAL static inline
	#define EZ_INLINE_SHARED
#endif

/* --- Threads --- */

/* The state that each thread has for itself: its heap of fixed blocks, each type's lists of freed and lost
   instances, its open `free` scopes and its raised errors. The compiler defines EZ_THREADS at the top of every file
   of a program that has `Ez.Threads` in it; a program that does not pays nothing. */
#if !defined(EZ_THREADS)
	#define EZ_THREAD
#elif defined(__STDC_VERSION__) && __STDC_VERSION__ >= 201112L && !defined(__STDC_NO_THREADS__)
	#define EZ_THREAD _Thread_local
#elif defined(_MSC_VER)
	#define EZ_THREAD __declspec(thread)
#else
	#define EZ_THREAD __thread
#endif

/* --- Locks (`@shared` and `lock`) --- */

/* The lock the compiler keeps beside a `@shared` variable. It is a constant in the program's data, so it exists
   before the entry point runs. In a program without threads it is one byte and locking does nothing. */
#if !defined(EZ_THREADS)
struct EzLock { char unused; };
#define EZ_LOCK_INIT { 0 }
#define Ez_lock(lock) ((void)(lock))
#define Ez_unlock(lock) ((void)(lock))
#elif defined(_WIN32)
#include <windows.h>
struct EzLock { SRWLOCK lock; };
#define EZ_LOCK_INIT { SRWLOCK_INIT }
#define Ez_lock(shared) AcquireSRWLockExclusive(&(shared)->lock)
#define Ez_unlock(shared) ReleaseSRWLockExclusive(&(shared)->lock)
#else
#include <pthread.h>
struct EzLock { pthread_mutex_t lock; };
#define EZ_LOCK_INIT { PTHREAD_MUTEX_INITIALIZER }
#define Ez_lock(shared) pthread_mutex_lock(&(shared)->lock)
#define Ez_unlock(shared) pthread_mutex_unlock(&(shared)->lock)
#endif

/* --- EzWeak --- */

struct EzWeak
{
	void *ptr;
	uintptr_t genID;
};

static inline struct EzWeak EzWeak(void *ptr)
{
	struct EzWeak ref = {
		ptr,
		ptr ? *(const uintptr_t*)ptr : 0 /* Do we need this comparison at all? The assumption it MIGHT be null here is valid? */
	};
	return ref;
}

static inline int EzWeak_isValid(struct EzWeak ref)
{
	return ref.ptr && ref.genID == *(const uintptr_t*)ref.ptr;
}

static inline int EzWeak_isEqual(struct EzWeak a, struct EzWeak b)
{
	return a.ptr == b.ptr && a.genID == b.genID;
}

/* --- EzTrait --- */

/* A function of a table is stored under this type and called as the function it is. */
typedef void EzTraitFunction(void);

/* A reference to an instance of any type that implements a trait: the instance, and the functions of its type.
   Entry 0 of a table destroys the instance. */
struct EzTrait
{
	void *ptr;
	EzTraitFunction* const* table;
};

static inline struct EzTrait EzTrait(void *ptr, EzTraitFunction* const* table)
{
	struct EzTrait ref = { ptr, ptr ? table : 0 };
	return ref;
}

/* A weak reference to an instance of any type that implements a trait. */
struct EzTraitWeak
{
	void *ptr;
	uintptr_t genID;
	EzTraitFunction* const* table;
};

static inline struct EzTraitWeak EzTraitWeak(struct EzTrait trait)
{
	struct EzTraitWeak ref = { trait.ptr, trait.ptr ? *(const uintptr_t*)trait.ptr : 0, trait.table };
	return ref;
}

/* From a weak reference of the implementing type: its generation is kept. */
static inline struct EzTraitWeak EzTraitWeak_from(struct EzWeak weak, EzTraitFunction* const* table)
{
	struct EzTraitWeak ref = { weak.ptr, weak.genID, table };
	return ref;
}

static inline int EzTraitWeak_isValid(struct EzTraitWeak ref)
{
	return ref.ptr && ref.genID == *(const uintptr_t*)ref.ptr;
}

static inline int EzTraitWeak_isEqual(struct EzTraitWeak a, struct EzTraitWeak b)
{
	return a.ptr == b.ptr && a.genID == b.genID;
}

static inline struct EzTrait EzTraitWeak_get(struct EzTraitWeak ref)
{
	struct EzTrait trait = { ref.ptr, ref.table };
	return trait;
}

/* --- EzFixedAlloc --- */

#if defined(_WIN32)
#include <malloc.h>
#include <windows.h>
#else
#include <sys/mman.h>
#endif

struct EzFixedAllocPage
{
	struct EzFixedAllocPage *prev;
};

/* Fixed mapping quantum; it may span multiple OS pages. */
enum { EzFixedAlloc_pageSize = 4 * 1024 };

struct EzFixedAlloc
{
	struct EzFixedAllocPage *page;
	unsigned char *next;
	size_t remaining;
};

static inline void* EzFixedAlloc_mapPage(void)
{
	#if defined(_WIN32)
	void* page = VirtualAlloc(NULL, EzFixedAlloc_pageSize, MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE);
	//if (!page) abort();
	#else
	void* page = mmap(NULL, EzFixedAlloc_pageSize, PROT_READ | PROT_WRITE, MAP_PRIVATE | MAP_ANONYMOUS, -1, 0);
	//if (page == MAP_FAILED) abort();
	#endif
	return page;
}

static inline void* EzFixedAlloc_alloc(struct EzFixedAlloc *heap, size_t size, size_t alignment)
{
	//if (alignment == 0 || (alignment & (alignment - 1)) != 0) abort();
	//if (size == 0) size = 1;
	
	//size_t capacity = EzFixedAlloc_pageSize - sizeof(struct EzFixedAllocPage);
	//if (size > capacity || alignment - 1 > capacity - size) abort();

	size_t padding = (-(uintptr_t)heap->next) & (alignment - 1);
	
	if (padding > heap->remaining || size > heap->remaining - padding)
	{
		struct EzFixedAllocPage* page = (struct EzFixedAllocPage*)EzFixedAlloc_mapPage();
		
		page->prev = heap->page;
		heap->page = page;
		heap->next = (unsigned char*)(page + 1);
		heap->remaining = EzFixedAlloc_pageSize - sizeof(struct EzFixedAllocPage);
		
		padding = (-(uintptr_t)heap->next) & (alignment - 1);
	}
	
	unsigned char *result = heap->next + padding;
	heap->next = result + size;
	heap->remaining -= padding + size;
	
	return result;
}

static inline void EzFixedAlloc_free(struct EzFixedAlloc *heap)
{
	while (heap->page)
	{
		struct EzFixedAllocPage* page = heap->page;
		heap->page = page->prev;
		
		#if defined(_WIN32)
		VirtualFree(page, 0, MEM_RELEASE);
		#else
		munmap(page, EzFixedAlloc_pageSize);
		#endif
	}
	
	heap->next = NULL;
	heap->remaining = 0;
}

/* --- EzAlloc --- */

#define Ez_flex_alloc(size) malloc(size)
#define Ez_flex_calloc(size) calloc(1, size)
#define Ez_flex_realloc(ptr, size) realloc(ptr, size)
#define Ez_flex_free(ptr) free(ptr)
#define Ez_flex_move(items, itemSize, to, from, count) memmove((char*)(items) + (itemSize) * (to), (char*)(items) + (itemSize) * (from), (itemSize) * (count))

#if defined(_MSC_VER)
#define Ez_alignof(type) __alignof(type)
#else
#define Ez_alignof(type) __alignof__(type)
#endif

/* --- Text --- */

/* In front of the characters of every text buffer. `refs` is negative for a literal, which is never counted or freed. */
struct Ez_text_header { uint32_t capacity; int32_t refs; };

/* A text literal: read-only characters with the header in place, and the record that refers to them.
   `type` is the generated struct of `Ez.Text`: a pointer to the characters, then their count. */
#define EZTEXT(type, name, literal) \
	static const struct { struct Ez_text_header header; char string[sizeof(literal)]; } \
		name##_data = { { 0, -1 }, literal }; \
	static type name = { name##_data.string, sizeof(literal) - 1 }

/* The constant contents of a literal's record, for the initializer of a global. */
#define EZTEXT_INIT(name) { name##_data.string, sizeof(name##_data.string) - 1 }

/* The characters of the empty text, and the contents of a record that refers to them. */
static const struct { struct Ez_text_header header; char string[1]; } Ez_text_empty_data = { { 0, -1 }, "" };
#define EZTEXT_EMPTY_INIT { Ez_text_empty_data.string, 0 }

static inline const char* Ez_text_empty(void)
{
	return Ez_text_empty_data.string;
}

/* Outcome of a call that may fail: 0 success, 1 fail, 2 fault. */
typedef unsigned char EzStatus;

/* Its address is the failure value of a pointer result that may be null. The entry module defines it. */
#ifdef EZ_DEFINE_FIXED_ALLOC_HEAP
char Ez__failed = 0;
char Ez__faulted = 0;
#else
extern char Ez__failed;
extern char Ez__faulted;
#endif

/* --- The program's arguments (Ez.OS) --- */

/* What `main` was given. The entry module defines them, and `main` stores them before anything else runs. */
#ifdef EZ_DEFINE_FIXED_ALLOC_HEAP
int Ez__argc = 0;
char **Ez__argv = 0;
#else
extern int Ez__argc;
extern char **Ez__argv;
#endif

static inline int Ez_os_argument_count(void) { return Ez__argc; }
static inline const char *Ez_os_argument(int index) { return index >= 0 && index < Ez__argc ? Ez__argv[index] : ""; }

#if !defined(_WIN32)
#include <sys/wait.h>
#endif

/* Runs a command line through the shell of the system and waits for it. Gives its exit code, or -1 when it
   could not be started or did not end by itself. */
static inline int Ez_os_run(const char *command)
{
	int status = system(command);
#if defined(_WIN32)
	return status;
#else
	if (status == -1) return -1;
	if (WIFEXITED(status)) return WEXITSTATUS(status);
	return -1;
#endif
}

/* --- Time (Ez.Timer) --- */

#if defined(_WIN32)
#include <windows.h>
#else
#include <time.h>
#endif

/* The billionths of a second since a moment that stays the same while the program runs, on a clock that only
   goes forward: setting the clock of the system does not move it. */
static inline int64_t Ez_time_nanoseconds(void)
{
#if defined(_WIN32)
	LARGE_INTEGER count, each;
	QueryPerformanceCounter(&count);
	QueryPerformanceFrequency(&each);
	/* Whole seconds and the rest apart, so nothing grows past 64 bits. */
	return (int64_t)(count.QuadPart / each.QuadPart) * 1000000000 + (int64_t)(count.QuadPart % each.QuadPart) * 1000000000 / each.QuadPart;
#else
	struct timespec now;
	clock_gettime(CLOCK_MONOTONIC, &now);
	return (int64_t)now.tv_sec * 1000000000 + (int64_t)now.tv_nsec;
#endif
}

/* --- Files and folders (Ez.Files) --- */

#if !defined(_WIN32)
#include <dirent.h>
#include <sys/stat.h>
#endif

/* What is at a path: 0 nothing, 1 a file, 2 a folder. */
static inline int Ez_files_kind(const char *path)
{
#if defined(_WIN32)
	DWORD attributes = GetFileAttributesA(path);
	if (attributes == INVALID_FILE_ATTRIBUTES) return 0;
	return (attributes & FILE_ATTRIBUTE_DIRECTORY) ? 2 : 1;
#else
	struct stat info;
	if (stat(path, &info) != 0) return 0;
	return S_ISDIR(info.st_mode) ? 2 : 1;
#endif
}

/* The whole file, with a NUL after it, in memory of `malloc` that the caller frees. Null when the file cannot
   be opened or read. */
static inline char *Ez_files_read(const char *path)
{
	FILE *stream = fopen(path, "rb");
	char *buffer = 0;
	size_t capacity = 4096, used = 0;
	if (stream == 0) return 0;
	buffer = (char*)malloc(capacity + 1);
	while (buffer != 0)
	{
		size_t got = fread(buffer + used, 1, capacity - used, stream);
		used += got;
		if (used < capacity) break;
		capacity *= 2;
		{
			char *grown = (char*)realloc(buffer, capacity + 1);
			if (grown == 0) { free(buffer); buffer = 0; }
			else buffer = grown;
		}
	}
	if (buffer != 0 && ferror(stream)) { free(buffer); buffer = 0; }
	fclose(stream);
	if (buffer != 0) buffer[used] = 0;
	return buffer;
}

/* A folder that is being listed. */
struct EzFolder
{
#if defined(_WIN32)
	HANDLE handle;
	WIN32_FIND_DATAA data;
	int isFirst;
#else
	DIR *handle;
#endif
};

/* Null when the folder cannot be opened. */
static inline void *Ez_files_open(const char *path)
{
	struct EzFolder *folder = (struct EzFolder*)malloc(sizeof(struct EzFolder));
	if (folder == 0) return 0;
#if defined(_WIN32)
	{
		size_t length = strlen(path);
		char *pattern = (char*)malloc(length + 3);
		if (pattern == 0) { free(folder); return 0; }
		memcpy(pattern, path, length);
		if (length > 0 && pattern[length - 1] != '/' && pattern[length - 1] != '\\') pattern[length++] = '/';
		pattern[length++] = '*';
		pattern[length] = 0;
		folder->handle = FindFirstFileA(pattern, &folder->data);
		folder->isFirst = 1;
		free(pattern);
		if (folder->handle == INVALID_HANDLE_VALUE) { free(folder); return 0; }
	}
#else
	folder->handle = opendir(path);
	if (folder->handle == 0) { free(folder); return 0; }
#endif
	return folder;
}

/* The next name in the folder, without `.` and `..`, or null after the last. The name is good until the next call. */
static inline const char *Ez_files_next(void *opened)
{
	struct EzFolder *folder = (struct EzFolder*)opened;
	for (;;)
	{
		const char *name;
#if defined(_WIN32)
		if (folder->isFirst) folder->isFirst = 0;
		else if (!FindNextFileA(folder->handle, &folder->data)) return 0;
		name = folder->data.cFileName;
#else
		struct dirent *entry = readdir(folder->handle);
		if (entry == 0) return 0;
		name = entry->d_name;
#endif
		if (name[0] == '.' && (name[1] == 0 || (name[1] == '.' && name[2] == 0))) continue;
		return name;
	}
}

static inline void Ez_files_close(void *opened)
{
	struct EzFolder *folder = (struct EzFolder*)opened;
#if defined(_WIN32)
	FindClose(folder->handle);
#else
	closedir(folder->handle);
#endif
	free(folder);
}


/* --- Faults --- */

/* One per `error` type. A handler compares addresses; `free` destroys an error of unknown type. */
struct EzErrorKind
{
	const char *name;
	void (*free)(void *error);
	size_t message; /* Where the `Text` field `message` is in the error, for the report below. 0: it has none. */
};

/* The header every `error` instance starts with (`Ez.Error`). */
struct EzErrorHeader
{
	const struct EzErrorKind *kind;
	void *next;
};

/* Raised errors that no handler has taken yet, newest first. */
#ifdef EZ_DEFINE_FIXED_ALLOC_HEAP
EZ_THREAD struct EzErrorHeader *Ez__fault = NULL;
#else
extern EZ_THREAD struct EzErrorHeader *Ez__fault;
#endif

static inline void Ez__fault_raise(void *error)
{
	struct EzErrorHeader *header = (struct EzErrorHeader*)error;
	header->next = Ez__fault;
	Ez__fault = header;
}

static inline int Ez__fault_is(const struct EzErrorKind *kind)
{
	return Ez__fault->kind == kind;
}

/* The caller now owns the error. */
static inline void *Ez__fault_take(void)
{
	struct EzErrorHeader *header = Ez__fault;
	Ez__fault = (struct EzErrorHeader*)header->next;
	return header;
}

static inline void Ez__fault_free(void *error)
{
	struct EzErrorHeader *header = (struct EzErrorHeader*)error;
	header->kind->free(header);
}

static inline void Ez__fault_discard(void)
{
	Ez__fault_free(Ez__fault_take());
}

/* For a fault that left the entry point. Returns the process exit code. */
static inline int Ez__fault_report(void)
{
	const struct EzErrorKind *kind = Ez__fault->kind;
	/* A text starts with the pointer to its characters, which end in a NUL. */
	const char *message = kind->message ? *(const char *const *)((const char *)Ez__fault + kind->message) : NULL;
	if (message && message[0]) fprintf(stderr, "Unhandled fault: %s: %s\n", kind->name, message);
	else fprintf(stderr, "Unhandled fault: %s\n", kind->name);
	Ez__fault_discard();
	return 1;
}

#ifdef EZ_FIXED_USE_MALLOC

#define Ez_fixed_alloc(size, alignment) malloc(size)
#define Ez_fixed_calloc(size, alignment) calloc(1, size)

#else

/* The generated entry module owns the heap; all modules share it. Each thread has its own: an instance made on
   one thread may be freed on another, and then joins the freed list of the thread that freed it. */
#ifdef EZ_DEFINE_FIXED_ALLOC_HEAP
EZ_THREAD struct EzFixedAlloc EzFixedAlloc_heap = {0};
#else
extern EZ_THREAD struct EzFixedAlloc EzFixedAlloc_heap;
#endif

static inline void *Ez_fixed_alloc(size_t size, size_t alignment)
{
	return EzFixedAlloc_alloc(&EzFixedAlloc_heap, size, alignment);
}

static inline void *Ez_fixed_calloc(size_t size, size_t alignment)
{
	void *ptr = Ez_fixed_alloc(size, alignment);
	if (ptr != NULL) memset(ptr, 0, size);
	return ptr;
}

#endif

/* --- Free scopes --- */

/* A heap type registered with a `free` scope: the scope's exit destroys what the type lost above `marker`. */
struct EzLostEntry
{
	struct EzLostEntry *next;
	void **lost;            /* The type's lost-list head. */
	size_t *depth;          /* The type's registered depth. */
	void (*kill)(void*);
	size_t link;            /* Offset of the list link in an instance. */
	void *marker;           /* The lost-list head at registration. */
	size_t outerDepth;      /* The type's registered depth before this entry. */
};

/* The number of active `free` scopes, the registrations of all of them (innermost first), and spare entries. */
#ifdef EZ_DEFINE_FIXED_ALLOC_HEAP
EZ_THREAD size_t Ez__free_depth = 0;
EZ_THREAD struct EzLostEntry *Ez__lost_chain = NULL;
EZ_THREAD struct EzLostEntry *Ez__lost_pool = NULL;
#else
extern EZ_THREAD size_t Ez__free_depth;
extern EZ_THREAD struct EzLostEntry *Ez__lost_chain;
extern EZ_THREAD struct EzLostEntry *Ez__lost_pool;
#endif

/* --- Modes (`@mode`) --- */

/* A host whose mode was changed inside a `free` scope: its row moves when the outermost scope ends. */
#if defined(EZ_MODES)
struct EzModeHeld
{
	void (*move)(void*);    /* The `_mode` of the host's type. */
	void *item;
};

#ifdef EZ_DEFINE_FIXED_ALLOC_HEAP
EZ_THREAD struct EzModeHeld *Ez__mode_list = NULL;
EZ_THREAD size_t Ez__mode_count = 0;
EZ_THREAD size_t Ez__mode_capacity = 0;
#else
extern EZ_THREAD struct EzModeHeld *Ez__mode_list;
extern EZ_THREAD size_t Ez__mode_count;
extern EZ_THREAD size_t Ez__mode_capacity;
#endif

static inline void Ez__mode_hold(void (*move)(void*), void *item)
{
	if (Ez__mode_count == Ez__mode_capacity)
	{
		Ez__mode_capacity = Ez__mode_capacity ? Ez__mode_capacity * 2 : 16;
		Ez__mode_list = (struct EzModeHeld*)Ez_flex_realloc(Ez__mode_list, Ez__mode_capacity * sizeof(struct EzModeHeld));
	}
	Ez__mode_list[Ez__mode_count].move = move;
	Ez__mode_list[Ez__mode_count].item = item;
	++Ez__mode_count;
}

/* A host that waits is removed: it is not moved. */
static inline void Ez__mode_drop(void *item)
{
	for (size_t i = 0; i < Ez__mode_count; ++i)
	{
		if (Ez__mode_list[i].item != item) continue;
		Ez__mode_list[i] = Ez__mode_list[--Ez__mode_count];
		return;
	}
}

static inline void Ez__mode_drain(void)
{
	while (Ez__mode_count != 0)
	{
		struct EzModeHeld held = Ez__mode_list[--Ez__mode_count];
		held.move(held.item);
	}
}
#endif

/* Called by a type's `_free` the first time it loses an instance in the innermost scope. */
static inline void Ez__lost_register(void **lost, size_t *depth, void (*kill)(void*), size_t link)
{
	struct EzLostEntry *entry = Ez__lost_pool;
	if (entry) Ez__lost_pool = entry->next;
	else entry = (struct EzLostEntry*)Ez_fixed_alloc(sizeof(struct EzLostEntry), Ez_alignof(struct EzLostEntry));

	entry->lost = lost;
	entry->depth = depth;
	entry->kill = kill;
	entry->link = link;
	entry->marker = *lost;
	entry->outerDepth = *depth;
	*depth = Ez__free_depth;

	entry->next = Ez__lost_chain;
	Ez__lost_chain = entry;
}

/* Leaves a `free` scope. `mark` is the chain head from when it was entered. The depth drops last, so
   whatever a destructor loses meanwhile is deferred and destroyed here too. */
static inline void Ez__lost_drain(struct EzLostEntry *mark)
{
	while (Ez__lost_chain != mark)
	{
		struct EzLostEntry *entry = Ez__lost_chain;
		while (*entry->lost != entry->marker)
		{
			void *item = *entry->lost;
			*entry->lost = *(void**)((char*)item + entry->link);
			entry->kill(item);
		}

		/* A destructor may have registered more types above this entry; those go first. */
		if (Ez__lost_chain != entry) continue;

		*entry->depth = entry->outerDepth;
		Ez__lost_chain = entry->next;
		entry->next = Ez__lost_pool;
		Ez__lost_pool = entry;
	}

	--Ez__free_depth;
#if defined(EZ_MODES)
	if (Ez__free_depth == 0 && Ez__mode_count != 0) Ez__mode_drain();
#endif
}

/* --- Threads (Ez.Threads) --- */

#if defined(EZ_THREADS)

#if !defined(_WIN32)
#include <pthread.h>
#include <unistd.h>
#endif

/* The number of threads the machine runs at once. */
static inline size_t Ez_thread_cores(void)
{
#if defined(_WIN32)
	SYSTEM_INFO info;
	GetSystemInfo(&info);
	return info.dwNumberOfProcessors > 0 ? (size_t)info.dwNumberOfProcessors : 1;
#elif defined(_SC_NPROCESSORS_ONLN)
	long count = sysconf(_SC_NPROCESSORS_ONLN);
	return count > 0 ? (size_t)count : 1;
#else
	return 1;
#endif
}

/* A started thread and the task it runs. `task` is a reference of the trait `Ez.Threads.Task`: its table
   starts with the two destructors of the type, and entry 2 is `run`, the first function of the trait. */
struct EzThread
{
	struct EzTrait task;
	int waited;
#if defined(_WIN32)
	HANDLE handle;
#else
	pthread_t handle;
#endif
};

#if defined(_WIN32)
static DWORD WINAPI Ez_thread_entry(LPVOID argument)
#else
static void *Ez_thread_entry(void *argument)
#endif
{
	struct EzThread *thread = (struct EzThread*)argument;
	((void (*)(void*))thread->task.table[2])(thread->task.ptr);
	return 0;
}

/* Starts a thread that runs the task. Returns NULL when the system gives no thread. */
static inline void *Ez_thread_start(struct EzTrait task)
{
	struct EzThread *thread = (struct EzThread*)malloc(sizeof(struct EzThread));
	if (thread == NULL) return NULL;
	thread->task = task;
	thread->waited = 0;
#if defined(_WIN32)
	thread->handle = CreateThread(NULL, 0, Ez_thread_entry, thread, 0, NULL);
	if (thread->handle == NULL) { free(thread); return NULL; }
#else
	if (pthread_create(&thread->handle, NULL, Ez_thread_entry, thread) != 0) { free(thread); return NULL; }
#endif
	return thread;
}

/* Returns once the thread has ended. May be called again. */
static inline void Ez_thread_await(void *started)
{
	struct EzThread *thread = (struct EzThread*)started;
	if (thread == NULL || thread->waited) return;
	thread->waited = 1;
#if defined(_WIN32)
	WaitForSingleObject(thread->handle, INFINITE);
	CloseHandle(thread->handle);
#else
	pthread_join(thread->handle, NULL);
#endif
}

static inline void Ez_thread_close(void *started)
{
	Ez_thread_await(started);
	free(started);
}

/* --- Workers (Ez.Threads.Tasks) --- */

/* One set of worker threads for the program, one for each core but the main one, started when the first task is
   added. Every `Tasks` hands its work to them. One lock guards the queue and every group's count. */

struct EzTaskGroup { size_t pending; };

/* The body of an `all ... by` loop: it runs the rows that belong to `slice` of `slices`. */
typedef void EzAllBody(void **context, size_t slice, size_t slices);

struct EzQueuedTask
{
	struct EzQueuedTask *next;
	struct EzTrait task;
	struct EzTaskGroup *group;
	EzAllBody *body; /* Not NULL: one slice of a loop, in place of a task. */
	void **context;
	size_t slice;
	size_t slices;
};

struct EzWorkers
{
#if defined(_WIN32)
	SRWLOCK lock;
	CONDITION_VARIABLE hasWork;
	CONDITION_VARIABLE groupDone;
#else
	pthread_mutex_t lock;
	pthread_cond_t hasWork;
	pthread_cond_t groupDone;
#endif
	struct EzQueuedTask *first;
	struct EzQueuedTask *last;
	size_t count; /* Zero until the workers are started. */
};

#ifdef EZ_DEFINE_FIXED_ALLOC_HEAP
#if defined(_WIN32)
struct EzWorkers Ez__workers = { SRWLOCK_INIT, CONDITION_VARIABLE_INIT, CONDITION_VARIABLE_INIT, NULL, NULL, 0 };
#else
struct EzWorkers Ez__workers = { PTHREAD_MUTEX_INITIALIZER, PTHREAD_COND_INITIALIZER, PTHREAD_COND_INITIALIZER, NULL, NULL, 0 };
#endif
#else
extern struct EzWorkers Ez__workers;
#endif

#if defined(_WIN32)
#define Ez__workers_lock() AcquireSRWLockExclusive(&Ez__workers.lock)
#define Ez__workers_unlock() ReleaseSRWLockExclusive(&Ez__workers.lock)
#define Ez__workers_wait(condition) SleepConditionVariableSRW(&Ez__workers.condition, &Ez__workers.lock, INFINITE, 0)
#define Ez__workers_wake(condition) WakeConditionVariable(&Ez__workers.condition)
#define Ez__workers_wakeAll(condition) WakeAllConditionVariable(&Ez__workers.condition)
#else
#define Ez__workers_lock() pthread_mutex_lock(&Ez__workers.lock)
#define Ez__workers_unlock() pthread_mutex_unlock(&Ez__workers.lock)
#define Ez__workers_wait(condition) pthread_cond_wait(&Ez__workers.condition, &Ez__workers.lock)
#define Ez__workers_wake(condition) pthread_cond_signal(&Ez__workers.condition)
#define Ez__workers_wakeAll(condition) pthread_cond_broadcast(&Ez__workers.condition)
#endif

#if defined(_WIN32)
static DWORD WINAPI Ez__worker_entry(LPVOID unused)
#else
static void *Ez__worker_entry(void *unused)
#endif
{
	(void)unused;
	Ez__workers_lock();
	for (;;)
	{
		struct EzQueuedTask *queued;
		while (Ez__workers.first == NULL) Ez__workers_wait(hasWork);
		queued = Ez__workers.first;
		Ez__workers.first = queued->next;
		if (Ez__workers.first == NULL) Ez__workers.last = NULL;
		Ez__workers_unlock();

		if (queued->body != NULL) queued->body(queued->context, queued->slice, queued->slices);
		else ((void (*)(void*))queued->task.table[2])(queued->task.ptr);

		Ez__workers_lock();
		if (--queued->group->pending == 0) Ez__workers_wakeAll(groupDone);
		free(queued);
	}
	return 0;
}

/* The number of workers. They are not started by asking. */
static inline size_t Ez_tasks_workers(void)
{
	size_t cores = Ez_thread_cores();
	return cores > 1 ? cores - 1 : 1;
}

/* With the lock held. */
static inline void Ez__workers_start(void)
{
	size_t wanted = Ez_tasks_workers();
	size_t i;
	for (i = 0; i < wanted; ++i)
	{
#if defined(_WIN32)
		HANDLE handle = CreateThread(NULL, 0, Ez__worker_entry, NULL, 0, NULL);
		if (handle == NULL) break;
		CloseHandle(handle);
#else
		pthread_t handle;
		if (pthread_create(&handle, NULL, Ez__worker_entry, NULL) != 0) break;
		pthread_detach(handle);
#endif
		Ez__workers.count += 1;
	}
	if (Ez__workers.count == 0)
	{
		fprintf(stderr, "The system gave no thread.\n");
		abort();
	}
}

static inline void *Ez_tasks_open(void)
{
	struct EzTaskGroup *group = (struct EzTaskGroup*)malloc(sizeof(struct EzTaskGroup));
	if (group == NULL) abort();
	group->pending = 0;
	return group;
}

/* Queues the task for the workers. */
static inline void Ez_tasks_add(void *opened, struct EzTrait task)
{
	struct EzQueuedTask *queued = (struct EzQueuedTask*)malloc(sizeof(struct EzQueuedTask));
	if (queued == NULL) abort();
	queued->next = NULL;
	queued->task = task;
	queued->group = (struct EzTaskGroup*)opened;
	queued->body = NULL;

	Ez__workers_lock();
	if (Ez__workers.count == 0) Ez__workers_start();
	queued->group->pending += 1;
	if (Ez__workers.last != NULL) Ez__workers.last->next = queued;
	else Ez__workers.first = queued;
	Ez__workers.last = queued;
	Ez__workers_wake(hasWork);
	Ez__workers_unlock();
}

/* Returns once every task of the group has run. The calling thread does not only wait: it runs the tasks of the
   group that no worker has started yet, so a machine with four cores runs four tasks at once and not three.
   It takes no task of another group, which could keep it long after its own group has ended. */
static inline void Ez_tasks_await(void *opened)
{
	struct EzTaskGroup *group = (struct EzTaskGroup*)opened;
	Ez__workers_lock();
	while (group->pending != 0)
	{
		struct EzQueuedTask *before = NULL;
		struct EzQueuedTask *queued = Ez__workers.first;
		while (queued != NULL && (queued->group != group || queued->body != NULL))
		{
			before = queued;
			queued = queued->next;
		}
		if (queued == NULL)
		{
			Ez__workers_wait(groupDone);
			continue;
		}
		if (before != NULL) before->next = queued->next;
		else Ez__workers.first = queued->next;
		if (Ez__workers.last == queued) Ez__workers.last = before;
		Ez__workers_unlock();

		((void (*)(void*))queued->task.table[2])(queued->task.ptr);

		Ez__workers_lock();
		group->pending -= 1;
		free(queued);
	}
	Ez__workers_unlock();
}

/* --- `all ... by` --- */

/* Where the loop keeps the address of each local its body reads. */
static inline void **Ez_all_context(size_t count)
{
	void **context = (void**)malloc(sizeof(void*) * (count != 0 ? count : 1));
	if (context == NULL) abort();
	return context;
}

/* `by 64`: the size written in the header, kept to what a row index can hold. */
static inline size_t Ez_all_given(size_t piece)
{
	if (piece == 0) return 1;
	return piece < 0x40000000u ? piece : 0x40000000u;
}

/* `by *`: the rows of one entity type in a piece. Four pieces for each slice evens out rows of unequal cost. */
static inline size_t Ez_all_piece(size_t rows, size_t slices)
{
	size_t piece = rows / (slices * 4);
	return piece != 0 ? piece : 1;
}

/* Runs the loop on the workers and on the calling thread, and returns when every slice has ended. */
static inline void Ez_all_run(EzAllBody *body, void **context)
{
	struct EzTaskGroup group;
	struct EzQueuedTask *queued;
	size_t slices, i;

	Ez__workers_lock();
	if (Ez__workers.count == 0) Ez__workers_start();
	slices = Ez__workers.count + 1;
	group.pending = 0;
	for (i = 1; i < slices; ++i)
	{
		queued = (struct EzQueuedTask*)malloc(sizeof(struct EzQueuedTask));
		if (queued == NULL) abort();
		queued->next = NULL;
		queued->group = &group;
		queued->body = body;
		queued->context = context;
		queued->slice = i;
		queued->slices = slices;
		group.pending += 1;
		if (Ez__workers.last != NULL) Ez__workers.last->next = queued;
		else Ez__workers.first = queued;
		Ez__workers.last = queued;
	}
	Ez__workers_wakeAll(hasWork);
	Ez__workers_unlock();

	body(context, 0, slices);

	Ez__workers_lock();
	while (group.pending != 0) Ez__workers_wait(groupDone);
	Ez__workers_unlock();
	free(context);
}

static inline void Ez_tasks_close(void *opened)
{
	Ez_tasks_await(opened);
	free(opened);
}

#endif
#endif

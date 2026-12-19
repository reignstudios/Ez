#ifndef EZ_RUNTIME_H
#define EZ_RUNTIME_H

#include <stdint.h>
#include <stddef.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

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

#if defined(_MSC_VER)
#define Ez_alignof(type) __alignof(type)
#else
#define Ez_alignof(type) __alignof__(type)
#endif

/* Outcome of a call that may fail: 0 success, 1 fail, 2 fault. */
typedef unsigned char EzStatus;

/* Sentinel addresses, never dereferenced. `Ez__failed` is the failure value of a pointer result that may be null,
   and also ends the lost list of an outermost `free` scope so an active list is never null. The entry module defines them. */
#ifdef EZ_DEFINE_FIXED_ALLOC_HEAP
char Ez__failed = 0;
char Ez__faulted = 0;
#else
extern char Ez__failed;
extern char Ez__faulted;
#endif


/* --- Faults --- */

/* One per `error` type. A handler compares addresses; `free` destroys an error of unknown type. */
struct EzErrorKind
{
	const char *name;
	void (*free)(void *error);
};

/* The header every `error` instance starts with (`Ez.Error`). */
struct EzErrorHeader
{
	const struct EzErrorKind *kind;
	void *next;
};

/* Raised errors that no handler has taken yet, newest first. */
#ifdef EZ_DEFINE_FIXED_ALLOC_HEAP
struct EzErrorHeader *Ez__fault = NULL;
#else
extern struct EzErrorHeader *Ez__fault;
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
	fprintf(stderr, "Unhandled fault: %s\n", Ez__fault->kind->name);
	Ez__fault_discard();
	return 1;
}

#ifdef EZ_FIXED_USE_MALLOC

#define Ez_fixed_alloc(size, alignment) malloc(size)
#define Ez_fixed_calloc(size, alignment) calloc(1, size)

#else

/* The generated entry module owns the heap; all modules share it. */
#ifdef EZ_DEFINE_FIXED_ALLOC_HEAP
struct EzFixedAlloc EzFixedAlloc_heap = {0};
#else
extern struct EzFixedAlloc EzFixedAlloc_heap;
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
#endif

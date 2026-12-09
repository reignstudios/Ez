#ifndef EZ_RUNTIME_H
#define EZ_RUNTIME_H

#include <stdint.h>
#include <stddef.h>
#include <stdlib.h>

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
	size_t size;
};

struct EzFixedAlloc
{
	struct EzFixedAllocPage *page;
	unsigned char *next;
	size_t remaining;
};

static inline void *EzFixedAlloc_new(struct EzFixedAlloc *heap, size_t size, size_t alignment)
{
	size_t padding = (-(uintptr_t)heap->next) & (alignment - 1);
	
	if (padding > heap->remaining || size > heap->remaining - padding)
	{
		size_t pageSize = sizeof(struct EzFixedAllocPage) + alignment - 1 + size;
		if (pageSize < 64 * 1024) pageSize = 64 * 1024;
		
		struct EzFixedAllocPage *page;
		#if defined(_WIN32)
		page = (struct EzFixedAllocPage*)VirtualAlloc(NULL, pageSize, MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE);
		if (!page) abort();
		#else
		page = mmap(NULL, pageSize, PROT_READ | PROT_WRITE, MAP_PRIVATE | MAP_ANONYMOUS, -1, 0);
		if (page == MAP_FAILED) abort();
		#endif
		
		page->prev = heap->page;
		page->size = pageSize;
		heap->page = page;
		heap->next = (unsigned char *)(page + 1);
		heap->remaining = pageSize - sizeof(*page);
		
		padding = (-(uintptr_t)heap->next) & (alignment - 1);
	}
	
	unsigned char *result = heap->next + padding;
	heap->next = result + size;
	heap->remaining -= padding + size;
	
	return result;
}

static inline void EzFixedAlloc_reset(struct EzFixedAlloc *heap)
{
	while (heap->page)
	{
		struct EzFixedAllocPage *page = heap->page;
		heap->page = page->prev;
		
		#if defined(_WIN32)
		VirtualFree(page, 0, MEM_RELEASE);
		#else
		munmap(page, page->size);
		#endif
	}
	
	heap->next = NULL;
	heap->remaining = 0;
}

static inline void EzFixedAlloc_destroy(struct EzFixedAlloc *heap)
{
	EzFixedAlloc_reset(heap);
}

/* --- EzAlloc --- */

#ifdef EZ_FIXED_USE_MALLOC

#if defined(_WIN32)
#define Ez_flex_alloc(size) malloc(size)
#define Ez_fixed_alloc(size, alignment) _aligned_malloc(size, alignment)
#else
#define Ez_flex_alloc(size) malloc(size)
#define Ez_fixed_alloc(size, alignment) aligned_alloc(alignment, size)
#endif

#else

static struct EzFixedAlloc EzFixedAlloc_heap; /* NOTE: Single global heap atm -- will be thread-local heaps in future. */

#define Ez_flex_alloc(size) malloc(size)
#define Ez_fixed_alloc(size, alignment) EzFixedAlloc_new(&EzFixedAlloc_heap, size, alignment)

#endif
#endif

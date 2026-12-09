#ifndef EZ_RUNTIME_H
#define EZ_RUNTIME_H

//#include <stdint.h>
//#include <stddef.h>
#include <stdlib.h>

struct EzWeak
{
	void *ptr;
	uintptr_t genID;
};

static inline uintptr_t EzWeak_genID(const void *ptr)
{
	return *(const uintptr_t *)ptr;
}

static inline struct EzWeak EzWeak(void *ptr)
{
	struct EzWeak ref = { ptr, ptr ? EzWeak_genID(ptr) : 0 };
	return ref;
}

static inline int EzWeak_isValid(struct EzWeak ref)
{
	return ref.ptr && EzWeak_genID(ref.ptr) == ref.genID;
}

static inline int EzWeak_isEqual(struct EzWeak a, struct EzWeak b)
{
	return a.ptr == b.ptr && a.genID == b.genID;
}

#ifdef EZ_FIXED_USE_MALLOC
#define Ez_flex_alloc(size) malloc(size)
#define Ez_fixed_alloc(size) malloc(size)
#else
#define Ez_flex_alloc(size) malloc(size)

struct EzFixedAlloc
{
	unsigned char *next;
	size_t remaining;
};

static inline void *Ez_fixed_alloc(size_t size)
{
	static struct EzFixedAlloc heap;
	const size_t pageSize = 64 * 1024;

	#if defined(__STDC_VERSION__) && __STDC_VERSION__ >= 201112L
	const size_t alignment = _Alignof(max_align_t);
	#else
	const size_t alignment = __alignof__(union {
		long double real;
		long long integer;
		void *pointer;
	});
	#endif

	unsigned char *result;

	if (size == 0) size = 1;
	if (size > pageSize / 2) {
		result = (unsigned char*)malloc(size);
		//if (!result) abort();
		return result;
	}

	size = ((size + alignment - 1) / alignment) * alignment;
	if (size > heap.remaining) {
		/* Fixed-size instances recycle through Ez's freelists. Keep the pages alive. */
		heap.next = (unsigned char*)malloc(pageSize);
		//if (!heap.next) abort();
		heap.remaining = pageSize;
	}

	result = heap.next;
	heap.next += size;
	heap.remaining -= size;

	return result;
}
#endif
#endif

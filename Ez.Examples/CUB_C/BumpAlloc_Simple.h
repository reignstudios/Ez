//#include <stdio.h>
#include <stdlib.h>
#include "BumpAlloc.h"

struct BumpAlloc
{
    void* start;
    void* bump;
    void* end;
};

struct BumpAlloc BumpAlloc(size_t total_pages)
{
    struct BumpAlloc me;
    
    size_t total_size = total_pages * BumpAlloc_page_size;
    //printf("BumpAlloc_Simple - Pages: %zu, Bytes: %zu\n", total_pages, total_size);
    
    #if defined(_WIN32)
    me.start = VirtualAlloc(NULL, total_size, MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE);
    #else
    me.start = mmap(NULL, total_size, PROT_READ | PROT_WRITE, MAP_PRIVATE | MAP_ANONYMOUS, -1, 0);
    #endif
    
    //if (me->start == MAP_FAILED) {
    if (me.start == NULL) {
        me.start = NULL;
        me.bump = NULL;
        me.end = NULL;
        return me;
    }
    
    me.bump = me.start;
    me.end  = (char*)me.start + total_size;
    
    return me;
}

void* BumpAlloc_alloc(struct BumpAlloc* me, size_t size)
{
    size = (size + 7) & ~7ULL; // Align to 8 bytes (adjust as needed).
    
    if ((char*)me->bump + size > (char*)me->end) {
        //puts("Alloc FAILURE");
        return NULL;
    }
    
    void* p = me->bump;
    me->bump = (char*)me->bump + size;
    
    return p;
}

void BumpAlloc_reset(struct BumpAlloc* me)
{
    me->bump = me->start;
}

void BumpAlloc_destroy(struct BumpAlloc* me)
{
    if (me->start) {
        #if defined(_WIN32)
        VirtualFree(me->start, 0, MEM_RELEASE);
        #else
        munmap(me->start, (char*)me->end - (char*)me->start);
        #endif
    }
}
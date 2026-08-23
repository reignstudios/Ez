//#include <stdio.h>
#include <stdlib.h>
//#include <stdint.h>
#include "BumpAlloc.h"

struct BumpPage
{
    struct BumpPage* prev;
};

struct BumpAlloc
{
    struct BumpPage* page;
    void* bump;
    void* end;
};

struct BumpPage* alloc_page(struct BumpPage* prev)
{
    struct BumpPage* page;
        
    #if defined(_WIN32)
    page = (struct BumpPage*)VirtualAlloc(NULL, BumpAlloc_page_size, MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE);
    //if (page == NULL) return NULL;
    #else
    page = (struct BumpPage*)mmap(NULL, BumpAlloc_page_size, PROT_READ | PROT_WRITE, MAP_PRIVATE | MAP_ANONYMOUS, -1, 0);
    //if (page == MAP_FAILED) return null;
    #endif
    
    page->prev = prev;
    return page;
}

void BumpAlloc_add_page(struct BumpAlloc* me)
{
    struct BumpPage* new_page = alloc_page(me->page);
    //if (!new_page) return NULL;

    me->page = new_page;
    me->bump = (char*)new_page + sizeof(struct BumpPage); // Start after page info.
    me->end  = (char*)new_page + BumpAlloc_page_size;
}

struct BumpAlloc BumpAlloc(size_t init_pages) // NOTE: Ignore `init_pages` this is just to match simple BumpAlloc constructor.
{
    //printf("BumpAlloc_Dynamic\n");
    
    struct BumpAlloc me;
    BumpAlloc_add_page(&me);
    //me.root = NULL;
    //me.bump = NULL;
    //me.end = NULL;
    return me;
}

void* BumpAlloc_alloc(struct BumpAlloc* me, size_t size)
{
    //if (size == 0) return NULL;

    size = (size + 7) & ~7ULL; // Align to 8 bytes (adjust as needed).
    
    if (!me->bump || (char*)me->bump + size > (char*)me->end)
    {
        BumpAlloc_add_page(me);
    }

    void* ptr = me->bump;
    me->bump = (char*)me->bump + size;
    
    return ptr;
}

void BumpAlloc_reset(struct BumpAlloc* me)
{
    struct BumpPage* page = me->page;
    
    while (page)
    {
        struct BumpPage* prev = page->prev;
        
        #if defined(_WIN32)
        VirtualFree(page, 0, MEM_RELEASE);
        #else
        munmap(page, BumpAlloc_page_size);
        #endif
        
        page = prev;
    }
    
    me->page = NULL;
    me->bump = NULL;
    me->end = NULL;
}

void BumpAlloc_destroy(struct BumpAlloc* me)
{
    BumpAlloc_reset(me);
}
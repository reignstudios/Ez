#if defined(_WIN32)
#include <windows.h>
#else
#include <unistd.h> // For `sysconf`
#include <sys/mman.h>
#endif

size_t BumpAlloc_page_size;

void BumpAlloc_setup()
{
	#if defined(_WIN32)
	SYSTEM_INFO si;
	GetSystemInfo(&si);
	//DWORD page_size = si.dwPageSize; // Usually 4096
	//DWORD large_page_size = si.dwAllocationGranularity;
	BumpAlloc_page_size = (size_t)si.dwPageSize;
	#else
	BumpAlloc_page_size = (size_t)sysconf(_SC_PAGESIZE); // Usually 4096
	#endif
}
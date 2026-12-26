#define EZ_DEFINE_FIXED_ALLOC_HEAP
#include "stddef.h"
#include "stdalign.h"
#include "stdio.h"
#include <Ez.h>
/* Used Types */
struct EzText;
struct EzText {
	const char* _string;
	size_t _count;
};

/* Text Literals */
EZTEXT(struct EzText, ez_text_0, "ok");
/* Used Functions */
void EzIO_print_EzText(struct EzText* _message);
/* Local Globals */
static void Main(void) {
	EzIO_print_EzText(&ez_text_0);
}
/* Program Entry */
int main(void) {
	Main();
	return 0;
}

#include "stddef.h"
#include "stdalign.h"
#include "stdint.h"
#include "stdio.h"
#include <Ez.h>
/* Used Types */
struct EzText;
struct EzText {
	const char* _string;
	size_t _count;
};

/* Local Globals */

static void EzIO_write_EzText(struct EzText* _message) {
	printf("%.*s", ((int32_t)_message->_count), _message->_string);
}
static void EzIO_write_qconst_qptr_CChar(const char* _message) {
	printf("%s", _message);
}
void EzIO_print_EzText(struct EzText* _message) {
	printf("%.*s\n", ((int32_t)_message->_count), _message->_string);
}

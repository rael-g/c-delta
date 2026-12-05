#include "tally.h"

void tally_add(tally *into, const unsigned char *bytes, size_t length)
{
    for (size_t i = 0; i < length; i++) {
        into->total += bytes[i];
        into->count++;
    }
}

#ifndef TALLY_H
#define TALLY_H

#include <stddef.h>

typedef struct tally {
    long total;
    size_t count;
} tally;

void tally_add(tally *into, const unsigned char *bytes, size_t length);

#endif

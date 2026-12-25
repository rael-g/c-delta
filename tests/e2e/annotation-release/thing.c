#include <stdlib.h>

#include "thing.h"

struct thing {
    int unused;
};

thing *thing_make(void) { return calloc(1, sizeof(thing)); }

void thing_drop(thing *held) { free(held); }

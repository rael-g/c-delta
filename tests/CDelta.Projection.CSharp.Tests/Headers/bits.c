#include "bits.h"
#include <stddef.h>
#include <string.h>

#define EXPORT __attribute__((visibility("default")))

EXPORT int size_of_holder(void) { return (int)sizeof(struct holder); }

EXPORT void fill(struct holder* holder)
{
    memset(holder, 0, sizeof *holder);
    holder->mark = 1;
    holder->sizes.tag = 5;
    holder->sizes.wide = 21;
    holder->sizes.half = 301;
    holder->sizes.last = 0x123456789ULL;
    holder->after.lead = 2;
    holder->after.rest = -7;
    holder->before.head = -12345;
    holder->before.tail = 3;
    holder->tones.tone = TONE_HIGH;
    holder->tones.set = true;
    holder->tones.level = 1234;
    holder->crowded.low = 19;
    holder->crowded.high = 0xABCDEF012345678ULL;
    holder->small.value = 0xABCDE;
    holder->gaps.first = 6;
    holder->gaps.second = 7;
    holder->gaps.low = 2;
    holder->gaps.high = 3;
    holder->spaced.first = 8;
    holder->spaced.second = 9;
    holder->signs.below = -3;
    holder->signs.above = 30;
    holder->unsigns.above = 12;
    holder->unsigns.below = -2;
    holder->end = 4;
}

EXPORT int matches(const struct holder* holder)
{
    struct holder expected;
    fill(&expected);
    return memcmp(holder, &expected, sizeof expected) == 0;
}

EXPORT struct holder echo(struct holder holder) { return holder; }

EXPORT struct sizes same_sizes(struct sizes sizes) { return sizes; }

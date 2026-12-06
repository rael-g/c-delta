#ifndef SLOTS_H
#define SLOTS_H

#include <stdint.h>

typedef struct slot_table
{
    int (*length)(struct slot_table *self, const char *text);
    int (*first)(struct slot_table *self, const unsigned char *bytes);
    uint64_t (*widen)(uint64_t value);
} slot_table;

typedef struct slot_wide
{
    uint64_t value;
} slot_wide;

static inline uint64_t slot_widen(slot_table *table, uint64_t value)
{
    return table->widen(value);
}

static inline int slot_call_length(slot_table *table, const char *text)
{
    return table->length(table, text);
}

static inline int slot_call_first(slot_table *table, const unsigned char *bytes)
{
    return table->first(table, bytes);
}

#endif

#ifndef RETURNS_H
#define RETURNS_H

#include <stddef.h>

typedef struct rt_part
{
    int id;
} rt_part;

static const rt_part rt_table[2] = { { 3 }, { 7 } };

static inline const rt_part *rt_parts(size_t *count)
{
    *count = 2;
    return rt_table;
}

#endif

#ifndef EXTRA_H
#define EXTRA_H

#include "probe.h"

typedef struct ex_pair {
    pr_vec first;
    pr_vec second;
} ex_pair;

static inline float ex_norm(const pr_vec* vec)
{
    return vec->x * vec->x + vec->y * vec->y;
}

static inline void ex_swap(ex_pair* pair)
{
    pr_vec held = pair->first;
    pair->first = pair->second;
    pair->second = held;
}

#endif

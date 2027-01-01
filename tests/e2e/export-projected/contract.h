#pragma once

#include <stddef.h>

typedef enum pj_status {
    PJ_OK,
    PJ_EMPTY
} pj_status;

/**
 * @ann items: sequence(count: count)
 * @ann largest: out
 * @ann status(type: pj_status, success: PJ_OK)
 */
pj_status pj_largest(const int *items, size_t count, int *largest);

/**
 * @ann user: context(callback: visit, index: 1, scope: call)
 */
void pj_each(void (*visit)(int value, void *user), void *user);

const char *pj_name(void);

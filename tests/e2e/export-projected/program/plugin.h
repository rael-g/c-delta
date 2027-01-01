#pragma once

#include <stddef.h>

typedef enum pl_status {
    PL_OK,
    PL_BAD
} pl_status;

typedef struct pl_thing pl_thing;

/**
 * @ann owned(release: pl_thing_free)
 */
pl_thing *pl_thing_make(int value);
void pl_thing_free(pl_thing *thing);
/**
 * @ann thing: optional
 */
int pl_thing_value(pl_thing *thing);

/**
 * @ann items: sequence(count: count)
 * @ann total: out
 * @ann status(type: pl_status, success: PL_OK)
 */
pl_status pl_sum(const int *items, size_t count, int *total);

/**
 * @ann user: context(callback: changed, index: 0, scope: owner)
 */
void pl_watch(void (*changed)(void *user, int value), void *user);

/**
 * @ann user: context(callback: visit, index: 1, scope: call)
 */
void pl_walk(int (*visit)(int value, void *user), void *user);

/**
 * @ann user: context(callback: failed, index: 0, scope: replaced)
 */
void pl_on_failure(void (*failed)(void *user, int code), void *user);

/**
 * @ann user: context(callback: done, index: 0, scope: once)
 */
void pl_load(void (*done)(void *user, int value), void *user);

/**
 * @ann message: text
 */
int pl_log(const char *message);

/**
 * @ann value: typed
 */
int pl_first_byte(const void *value);

/**
 * @ann thing: out
 * @ann thing: owned(release: pl_thing_free)
 * @ann status(type: pl_status, success: PL_OK)
 */
pl_status pl_thing_open(int value, pl_thing **thing);

struct pl_tally {
    int sum;
};

static inline void pl_record(void *user, int value)
{
    struct pl_tally *tally = user;
    tally->sum += value;
}

static inline int pl_add(int value, void *user)
{
    pl_record(user, value);
    return 0;
}

static inline int pl_drive(void)
{
    const int items[3] = {1, 2, 3};
    struct pl_tally changed = {0};
    struct pl_tally walked = {0};
    int total = 0;
    pl_thing *thing = pl_thing_make(41);
    int value = pl_thing_value(thing);
    int absent = pl_thing_value(NULL);
    pl_thing_free(thing);
    pl_status summed = pl_sum(items, 3, &total);
    int none = 1;
    pl_status empty = pl_sum(items, 0, &none);
    pl_watch(pl_record, &changed);
    pl_walk(pl_add, &walked);
    pl_on_failure(pl_record, &changed);
    pl_on_failure(NULL, NULL);
    struct pl_tally loaded = {0};
    pl_load(pl_record, &loaded);
    int logged = pl_log("hey");
    int wide = 0x07;
    int first = pl_first_byte(&wide);
    pl_thing *opened = NULL;
    pl_status opening = pl_thing_open(41, &opened);
    int reopened = pl_thing_value(opened);
    pl_thing_free(opened);
    return loaded.sum == 11 && logged == 3 && first == 7 && opening == PL_OK && reopened == 42 && value == 42 && absent == 0 && summed == PL_OK && empty == PL_BAD && total == 6 && none == 0 && changed.sum == 16 && walked.sum == 5;
}

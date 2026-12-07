#ifndef CONSTANTS_H
#define CONSTANTS_H

typedef struct cn_entry
{
    int id;
} cn_entry;

static const int cn_retries = 3;
static const double cn_scale = 0.5;
static const cn_entry cn_first = { 7 };
static const int other_limit = 9;

#endif

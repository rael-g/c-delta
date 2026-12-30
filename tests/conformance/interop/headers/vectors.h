#pragma once

typedef struct vectors_item {
    float x[4];
    int n;
} vectors_item;

typedef struct vectors_list {
    /** @ann sequence(count: count) */
    const vectors_item *items;
    int count;
} vectors_list;

static inline int vectors_total(const vectors_list *list)
{
    int total = 0;
    for (int i = 0; i < list->count; i++) {
        total += list->items[i].n + (int)list->items[i].x[3];
    }
    return total;
}

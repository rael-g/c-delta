#ifndef BAG_H
#define BAG_H

#include <stddef.h>

typedef struct bag_table {
    int (*sum)(struct bag_table* self, const int* items, size_t count);
    int (*mode)(struct bag_table* self, int level);
    int (*label)(struct bag_table* self, const char* text, const char* extra);
} bag_table;

bag_table* bag_native(void);
int bag_drive(bag_table* bag);

#endif

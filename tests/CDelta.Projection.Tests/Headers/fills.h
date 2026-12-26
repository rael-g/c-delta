#include <stddef.h>

typedef struct fills_table {
    void (*drain)(struct fills_table* self, int* items, size_t capacity, size_t* written);
} fills_table;

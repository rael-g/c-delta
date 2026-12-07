#include <stddef.h>

typedef struct counter_table {
    int (*get)(struct counter_table* self);
    void (*add)(struct counter_table* self, int amount);
    int (*weigh)(struct counter_table* self, int amount);
    size_t size;
} counter_table;

static inline int counter_bump(counter_table* table, int amount)
{
    table->add(table, amount);
    return table->get(table);
}

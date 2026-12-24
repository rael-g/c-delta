#ifndef CONTRACT_H
#define CONTRACT_H

#include <stdint.h>

typedef struct plugin_point {
    int32_t x;
    int32_t y;
} plugin_point;

typedef enum plugin_mode {
    PLUGIN_SUM = 1,
    PLUGIN_PRODUCT = 2
} plugin_mode;

typedef struct plugin_host plugin_host;

typedef struct plugin_table {
    int (*scale)(const plugin_point* point, int factor);
} plugin_table;

int plugin_combine(const plugin_point* point, plugin_mode mode);

plugin_point plugin_swap(plugin_point point);

unsigned long plugin_length(const char* name);

void plugin_table_init(plugin_table* table);

int plugin_host_id(const plugin_host* host);

#endif

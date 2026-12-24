#include <stddef.h>

#include "plugin.h"
#include "contract.h"

int main(void)
{
    plugin_point point = { 2, 3 };
    plugin_table table;
    plugin_table_init(&table);
    plugin_point swapped = plugin_swap(point);
    plugin_point first = plugin_first(&point);
    int total = plugin_combine(&point, PLUGIN_SUM)
        + plugin_combine(&point, PLUGIN_PRODUCT)
        + (int)plugin_length("four")
        + table.scale(&point, 2)
        + swapped.x * 10 + swapped.y
        + first.x
        + plugin_host_id(NULL);
    return total == 5 + 6 + 4 + 10 + 32 + 2 + 0 ? 0 : 1;
}

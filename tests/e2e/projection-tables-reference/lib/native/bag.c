#include "bag.h"

static int native_sum(bag_table* self, const int* items, size_t count)
{
    (void)self;
    int total = 0;
    for (size_t i = 0; i < count; i++)
    {
        total += items[i];
    }

    return total;
}

static int native_mode(bag_table* self, int level)
{
    (void)self;
    return level * 10;
}

static bag_table native_bag = { native_sum, native_mode, NULL };

bag_table* bag_native(void)
{
    return &native_bag;
}

int bag_drive(bag_table* bag)
{
    int items[3] = { 1, 2, 3 };
    int label = bag->label != NULL ? bag->label(bag, "Q", "A") : 0;
    return bag->sum(bag, items, 3) + bag->mode(bag, 4) * 10 + label * 1000;
}

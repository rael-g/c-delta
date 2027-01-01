#include "contract.h"
#include "parts/parts.h"

static void add(int value, void *user)
{
    *(int *)user += value;
}

int main(void)
{
    const int items[3] = {4, 9, 2};
    int largest = 1;
    int sum = 0;
    if (pj_largest(items, 3, &largest) != PJ_OK || largest != 9) {
        return 1;
    }
    if (pj_largest(items, 0, &largest) != PJ_EMPTY || largest != 0) {
        return 2;
    }
    pj_each(add, &sum);
    if (sum != 3) {
        return 3;
    }
    return part_total(items, 3) == 15 ? 0 : 4;
}

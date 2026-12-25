#include "slots.h"

static int tell(sl_teller* self, int (*listen)(int value, void* user), void* user)
{
    (void)self;
    return listen(41, user) + 1;
}

static sl_teller teller = { tell };

sl_teller* sl_teller_native(void)
{
    return &teller;
}

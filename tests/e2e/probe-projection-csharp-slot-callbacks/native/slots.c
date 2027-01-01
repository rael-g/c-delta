#include "slots.h"

static int tell(sl_teller* self, int (*listen)(int value, void* user), void* user)
{
    (void)self;
    return listen(41, user) + 1;
}

static int (*held)(int value, void* user);
static void* held_user;

static void hold(sl_teller* self, int (*listen)(int value, void* user), void* user)
{
    (void)self;
    held = listen;
    held_user = user;
}

static int fire(sl_teller* self, int value)
{
    (void)self;
    return held(value, held_user);
}

static sl_teller teller = { tell, hold, fire };

sl_teller* sl_teller_native(void)
{
    return &teller;
}

static int add(int value, void* user)
{
    return value + *(int*)user;
}

int sl_teller_drive(sl_teller* self)
{
    int offset = 1;
    return self->tell(self, add, &offset);
}

int sl_teller_keep_drive(sl_teller* self)
{
    static int offset = 2;
    self->hold(self, add, &offset);
    return self->fire(self, 40);
}

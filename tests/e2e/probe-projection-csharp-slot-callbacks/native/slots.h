typedef struct sl_teller sl_teller;

struct sl_teller {
    int (*tell)(sl_teller* self, int (*listen)(int value, void* user), void* user);
};

sl_teller* sl_teller_native(void);
int sl_teller_drive(sl_teller* self);

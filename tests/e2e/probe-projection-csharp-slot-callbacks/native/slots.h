typedef struct sl_teller sl_teller;

struct sl_teller {
    int (*tell)(sl_teller* self, int (*listen)(int value, void* user), void* user);
    void (*hold)(sl_teller* self, int (*listen)(int value, void* user), void* user);
    int (*fire)(sl_teller* self, int value);
};

sl_teller* sl_teller_native(void);
int sl_teller_drive(sl_teller* self);
int sl_teller_keep_drive(sl_teller* self);

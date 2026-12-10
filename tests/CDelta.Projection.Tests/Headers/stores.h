enum store_status { STORE_OK = 0, STORE_FAIL = 1, STORE_FULL = 2 };

typedef struct store store;

typedef struct store_handle {
    store* ref;
    void (*destroy)(store* self);
} store_handle;

enum store_status store_create(store_handle* out_store);

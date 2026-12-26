typedef int (*names_visit)(int item_value, void* data);

void names_each(names_visit visit, void* data);
void names_inline(int (*report)(int code, int, void* data), void* data);
void names_listen(void (*note)(int self, int params, void* data), void* data);

typedef struct names_desc {
    void (*run)(void* user, int (*step)(int amount, void* data), void* data);
    void* user;
} names_desc;

typedef struct names_table {
    void (*tick)(struct names_table* self, void (*log)(const char* message, void* data), void* data);
} names_table;

void names_start(const names_desc* desc);
void names_use(names_table* table);

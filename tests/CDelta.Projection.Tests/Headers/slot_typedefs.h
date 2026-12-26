typedef int (*slots_walk_visitor)(int value, void* data);
typedef int (*slots_drain_visitor)(int value, void* data);
typedef int (*slots_tick_visitor)(int value, void* data);
typedef void (*slots_each_fn)(void* user, int (*visit)(int value, void* data), void* data);

typedef struct slots_desc {
    void (*walk)(void* user, slots_walk_visitor visit, void* data);
    slots_each_fn each;
    void* user;
} slots_desc;

typedef struct slots_pump {
    int size;
    void (*drain)(struct slots_pump* self, slots_drain_visitor visit, void* data);
} slots_pump;

typedef struct slots_table {
    void (*tick)(struct slots_table* self, slots_tick_visitor visit, void* data);
} slots_table;

void slots_run(const slots_desc* desc);
void slots_start(slots_pump* pump);
void slots_use(slots_table* table);

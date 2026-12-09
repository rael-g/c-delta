#include <stddef.h>

enum slot_status { SLOT_OK = 0, SLOT_FAIL = 1, SLOT_BUSY = 2 };

typedef struct meter_table {
    int (*count)(struct meter_table* self);
    enum slot_status (*reset)(struct meter_table* self, int* previous);
    void (*label)(struct meter_table* self, const char* text);
    void (*tick)(struct meter_table* self, int amount);
    size_t size;
    void* internal;
} meter_table;

typedef struct emitter_table {
    void (*emit)(void* context, int value, int urgent);
} emitter_table;

typedef struct source_table {
    int (*read)(void* object);
    int (*seek)(void* object, int position);
} source_table;

typedef struct source_object {
    const source_table* table;
} source_object;

typedef struct data_table {
    int (*get)(struct data_table* self);
    int cached;
} data_table;

typedef struct stray_table {
    int (*run)(int value);
} stray_table;

int meter_use(meter_table* meter);
meter_table* meter_default(void);
void meter_make(meter_table** result);
void emitter_run(const emitter_table* table, void* context, int count);
int source_total(source_object* source, int count);

typedef struct logger_table {
    void* ctx;
    void (*log)(void* ctx, int level);
    int (*flush)(void* ctx);
} logger_table;

typedef struct meter_holder {
    meter_table* meter;
    source_object* source;
    int tag;
} meter_holder;

void holder_fill(meter_holder* made);

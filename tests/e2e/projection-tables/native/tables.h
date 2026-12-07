#ifndef TABLES_H
#define TABLES_H

#include <stddef.h>

enum job_status { JOB_OK = 0, JOB_FAILED = 1, JOB_BUSY = 2 };

typedef struct counter_table {
    int (*get)(struct counter_table* self);
    enum job_status (*add)(struct counter_table* self, int amount, int* total);
    int (*describe)(struct counter_table* self, const char* label);
    size_t size;
} counter_table;

typedef struct sink_table {
    void (*put)(void* context, int value, int urgent);
    int (*flush)(void* context);
} sink_table;

typedef struct source_table {
    int (*read)(void* object);
    int (*remaining)(void* object);
    int (*rewind)(void* object);
} source_table;

typedef struct source_object {
    const source_table* table;
} source_object;

counter_table* counter_native(void);
counter_table* counter_old(void);
int counter_drive(counter_table* counter);

const sink_table* sink_native_table(void);
void* sink_native_context(void);
int sink_native_sum(void);
int sink_native_urgent(void);
int sink_run(const sink_table* table, void* context, int count);

source_object* source_open(void);
int source_drain(source_object* reader);

#endif

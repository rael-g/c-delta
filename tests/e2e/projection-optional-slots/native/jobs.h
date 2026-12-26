#ifndef JOBS_H
#define JOBS_H

#include <stddef.h>

typedef struct job_table {
    int (*weigh)(struct job_table* self, int value);
    void (*each)(struct job_table* self, int (*visit)(int value, void* user), void* user);
    void (*names)(struct job_table* self, char** names, size_t count);
    void (*tags)(struct job_table* self, const char* const* tags, size_t count);
    void (*drain)(struct job_table* self, int* items, size_t capacity, size_t* written);
    const char* (*label)(struct job_table* self);
    int (*last)(struct job_table* self, int value);
} job_table;

typedef struct job_hooks {
    int (*run)(void* user, int value);
    const char* (*label)(void* user);
    void (*each)(void* user, int (*visit)(int value, void* data), void* data);
    void* user;
} job_hooks;

int job_drive(job_table* table);
int job_run(const job_hooks* hooks);

#endif

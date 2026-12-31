#ifndef TABLES_H
#define TABLES_H

#include <stddef.h>

enum job_status { JOB_OK = 0, JOB_FAILED = 1, JOB_BUSY = 2 };

typedef struct counter_table {
    int (*get)(struct counter_table* self);
    /** @param[out] total */
    enum job_status (*add)(struct counter_table* self, int amount, int* total);
    /** @ann label: text */
    int (*describe)(struct counter_table* self, const char* label);
    size_t size;
} counter_table;

typedef struct sink_table {
    /** @ann 2: bool */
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

enum bag_mode { BAG_PLAIN = 0, BAG_FAST = 1 };

struct token { int value; };
struct token* token_make(int value);
void token_release(struct token* token);
int token_value(const struct token* token);

typedef struct bag_table {
    /** @ann items: sequence(count: count) */
    int (*sum)(struct bag_table* self, const int* items, size_t count);
    struct token* (*wrap)(struct bag_table* self, int value);
    int (*peek)(struct bag_table* self, const struct token* token);
    /**
     * @param[out] made
     * @ann made: owned(release: token_release)
     */
    enum job_status (*mint)(struct bag_table* self, struct token** made);
    /** @ann mode: enum(type: bag_mode) */
    int (*mode)(struct bag_table* self, enum bag_mode mode, int level);
    /**
     * @ann text: text
     * @ann 2: text
     * @ann extra: optional
     */
    int (*label)(struct bag_table* self, const char* text, const char* extra);
} bag_table;

bag_table* bag_native(void);
int bag_drive(bag_table* bag);

typedef struct log_table {
    void* ctx;
    void (*write)(void* ctx, int value);
    int (*flush)(void* ctx);
} log_table;

log_table* log_native(void);
int log_native_sum(void);
int log_drive(log_table* log);

typedef struct bag_holder {
    bag_table* bag;
    int tag;
} bag_holder;

void holder_make(bag_holder* made);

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

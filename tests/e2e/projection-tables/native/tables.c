#include "tables.h"

#include <stdlib.h>

struct token* token_make(int value)
{
    struct token* token = malloc(sizeof(struct token));
    token->value = value;
    return token;
}

void token_release(struct token* token)
{
    free(token);
}

int token_value(const struct token* token)
{
    return token->value;
}

static int bag_sum(bag_table* self, const int* items, size_t count)
{
    (void)self;
    int total = 0;
    for (size_t i = 0; i < count; i++)
    {
        total += items[i];
    }

    return total;
}

static struct token* bag_wrap(bag_table* self, int value)
{
    (void)self;
    return token_make(value * 2);
}

static int bag_peek(bag_table* self, const struct token* token)
{
    (void)self;
    return token->value;
}

static enum job_status bag_mint(bag_table* self, struct token** made)
{
    (void)self;
    *made = token_make(3);
    return JOB_OK;
}

static int bag_mode(bag_table* self, enum bag_mode mode, int level)
{
    (void)self;
    return (int)mode * 10 + level;
}

static int bag_label(bag_table* self, const char* text, const char* extra)
{
    (void)self;
    return text[0] + (extra != NULL ? extra[0] : 0);
}

static bag_table native_bag = { bag_sum, bag_wrap, bag_peek, bag_mint, bag_mode, bag_label };

bag_table* bag_native(void)
{
    return &native_bag;
}

int bag_drive(bag_table* bag)
{
    int items[3] = { 1, 2, 3 };
    int total = bag->sum(bag, items, 3);
    struct token* wrapped = bag->wrap(bag, 10);
    int peeked = bag->peek(bag, wrapped);
    token_release(wrapped);
    struct token* made = NULL;
    bag->mint(bag, &made);
    int minted = made == NULL ? -1 : made->value;
    token_release(made);
    int mode = bag->mode(bag, BAG_FAST, 4);
    int label = bag->label(bag, "Q", NULL);
    return total + peeked * 10 + minted * 1000 + mode * 10000 + label * 1000000;
}

static int native_total;

static int native_get(counter_table* self)
{
    (void)self;
    return native_total;
}

static enum job_status native_add(counter_table* self, int amount, int* total)
{
    (void)self;
    native_total += amount;
    *total = native_total;
    return native_total > 100 ? JOB_FAILED : JOB_OK;
}

static int native_describe(counter_table* self, const char* label)
{
    (void)self;
    return label[0];
}

static counter_table native_counter = { native_get, native_add, native_describe, sizeof(counter_table) };
static counter_table old_counter = { native_get, native_add, native_describe, offsetof(counter_table, describe) };

counter_table* counter_native(void)
{
    native_total = 0;
    return &native_counter;
}

counter_table* counter_old(void)
{
    native_total = 0;
    return &old_counter;
}

static int has_describe(const counter_table* counter)
{
    return counter->describe != NULL && counter->size >= offsetof(counter_table, describe) + sizeof(counter->describe);
}

int counter_drive(counter_table* counter)
{
    int total = 0;
    counter->add(counter, 3, &total);
    counter->add(counter, 4, &total);
    int described = has_describe(counter) ? counter->describe(counter, "Z") : 1;
    return counter->get(counter) * 1000 + described;
}

static int sink_sum;
static int sink_urgent;

static void native_put(void* context, int value, int urgent)
{
    int* sum = context;
    *sum += value;
    sink_urgent += urgent;
}

static const sink_table native_sink = { native_put, NULL };

const sink_table* sink_native_table(void)
{
    return &native_sink;
}

void* sink_native_context(void)
{
    sink_sum = 0;
    sink_urgent = 0;
    return &sink_sum;
}

int sink_native_sum(void)
{
    return sink_sum;
}

int sink_native_urgent(void)
{
    return sink_urgent;
}

int sink_run(const sink_table* table, void* context, int count)
{
    for (int i = 0; i < count; i++)
    {
        table->put(context, i, i % 2);
    }

    return table->flush != NULL ? table->flush(context) : -1;
}

static int source_position;

static int native_read(void* object)
{
    (void)object;
    return ++source_position;
}

static int native_remaining(void* object)
{
    (void)object;
    return 3 - source_position;
}

static const source_table native_source_table = { native_read, native_remaining, NULL };
static source_object native_source_object = { &native_source_table };

source_object* source_open(void)
{
    source_position = 0;
    return &native_source_object;
}

int source_drain(source_object* reader)
{
    int sum = 0;
    while (reader->table->remaining(reader) > 0)
    {
        sum += reader->table->read(reader);
    }

    return sum * 10 + (reader->table->rewind != NULL ? reader->table->rewind(reader) : -1);
}

static int log_sum;

static void native_write(void* ctx, int value)
{
    *(int*)ctx += value;
}

static int native_flush(void* ctx)
{
    return *(int*)ctx * 10;
}

static log_table native_log = { &log_sum, native_write, native_flush };

log_table* log_native(void)
{
    log_sum = 0;
    return &native_log;
}

int log_native_sum(void)
{
    return log_sum;
}

int log_drive(log_table* log)
{
    log->write(log->ctx, 1);
    log->write(log->ctx, 2);
    log->write(log->ctx, 3);
    return log->flush != NULL ? log->flush(log->ctx) : -1;
}

void holder_make(bag_holder* made)
{
    made->bag = bag_native();
    made->tag = 5;
}

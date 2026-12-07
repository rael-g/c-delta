#include "tables.h"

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

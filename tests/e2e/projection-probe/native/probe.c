#include <stddef.h>
#include "probe.h"

#include <pthread.h>
#include <stdlib.h>
#include <string.h>

enum { DESC_TAIL = 10, NAME_ID = 7, NATIVE_AREA = 6, SHAPE_AREA_LIMIT = 100, SINK_STEP = 2, COLOR_COUNT = 3 };

enum { JOB_LIMIT = 16, WORKER_COUNT = 4, BATCH_LIMIT = 16 };

struct pr_box {
    int32_t value;
};

struct pr_counter {
    int32_t next;
};

struct pr_name {
    const char* text;
};

int32_t pr_global_counter = 5;

static int box_live;
static int ref_live;

enum pr_status pr_box_open(int32_t value, pr_box** out_box)
{
    if (value < 0) {
        *out_box = NULL;
        return PR_BAD;
    }

    *out_box = malloc(sizeof(pr_box));
    (*out_box)->value = value;
    box_live++;
    return PR_OK;
}

enum pr_status pr_box_close(pr_box* box)
{
    int gone = box->value == 0;
    free(box);
    box_live--;
    return gone ? PR_GONE : PR_OK;
}

int32_t pr_box_value(const pr_box* box)
{
    return box->value;
}

void pr_box_take(pr_box* box)
{
    free(box);
    box_live--;
}

int pr_box_live(void)
{
    return box_live;
}

int pr_box_sum(const pr_box* first, const pr_box* second)
{
    return first->value + (second ? second->value : 0);
}

pr_counter* pr_counter_new(int32_t start)
{
    pr_counter* counter = malloc(sizeof(pr_counter));
    counter->next = start;
    return counter;
}

void pr_counter_free(pr_counter* counter)
{
    free(counter);
}

int32_t pr_counter_next(pr_counter* counter)
{
    return counter->next++;
}

pr_name* pr_name_find(int32_t id)
{
    static const char* const texts = "seven";
    if (id != NAME_ID) {
        return NULL;
    }

    pr_name* name = malloc(sizeof(pr_name));
    name->text = texts;
    return name;
}

void pr_name_free(pr_name* name)
{
    free(name);
}

const char* pr_name_text(const pr_name* name)
{
    return name->text;
}

static void ref_release(int32_t value)
{
    ref_live -= value;
}

pr_ref pr_ref_make(int32_t value)
{
    pr_ref ref = { value, ref_release };
    ref_live += value;
    return ref;
}

int pr_ref_live(void)
{
    return ref_live;
}

int32_t pr_item_total(const pr_item* item)
{
    int32_t total = 0;
    for (size_t i = 0; i < item->value_count; i++) {
        total += item->values[i];
    }

    total += item->slots[0] + item->slots[3] + item->any.number;
    total = item->score ? item->score(total) : total;
    return item->enabled ? total + item->secret : -total;
}

static int32_t twice(int32_t value)
{
    return 2 * value;
}

void pr_item_fill(pr_item* item)
{
    static const int32_t values[] = { 10, 20 };
    item->name = "filled";
    item->note = NULL;
    item->values = values;
    item->value_count = 2;
    item->enabled = 1;
    item->secret = 0;
    item->color = PR_COLOR_BLUE;
    item->access = PR_ACCESS_ALL;
    item->slots[0] = 1;
    item->slots[1] = 2;
    item->slots[2] = 3;
    item->slots[3] = 4;
    item->score = twice;
    item->any.number = 5;
}

const char* pr_item_label(const pr_item* item)
{
    return item->note ? item->note : item->name;
}

int32_t pr_bits_low(const pr_bits* bits)
{
    return bits->low;
}

const char* pr_greeting(void)
{
    return "hi";
}

const char* pr_missing(int present)
{
    return present ? "here" : NULL;
}

size_t pr_text_length(const char* text)
{
    return text ? strlen(text) : 0;
}

size_t pr_text_bytes(const char* bytes, size_t length)
{
    size_t total = 0;
    for (size_t i = 0; i < length; i++) {
        total += (unsigned char)bytes[i];
    }

    return total;
}

size_t pr_join_names(const char* const* names, size_t count, uint8_t* out, size_t capacity)
{
    size_t used = 0;
    for (size_t i = 0; i < count; i++) {
        size_t length = strlen(names[i]);
        if (used + length > capacity) {
            break;
        }

        memcpy(out + used, names[i], length);
        used += length;
    }

    return used;
}

int pr_is_even(int value)
{
    return value % 2 == 0;
}

enum pr_color pr_mix(enum pr_color first, enum pr_color second)
{
    return first == second ? first : PR_COLOR_BLUE;
}

int pr_allows(int access, int wanted)
{
    return (access & wanted) == wanted;
}

void pr_scale(const float* source, float* target, size_t count, float factor)
{
    for (size_t i = 0; i < count; i++) {
        target[i] = source[i] * factor;
    }
}

size_t pr_fill(uint8_t* data, size_t* length)
{
    size_t capacity = *length;
    size_t produced = capacity < 3 ? capacity : 3;
    for (size_t i = 0; i < produced; i++) {
        data[i] = (uint8_t)(i + 1);
    }

    *length = produced;
    return capacity;
}

void pr_split(const int32_t* source, size_t count, int32_t* evens, size_t capacity, size_t* written)
{
    size_t used = 0;
    for (size_t i = 0; i < count && used < capacity; i++) {
        if (source[i] % 2 == 0) {
            evens[used++] = source[i];
        }
    }

    *written = used;
}

void pr_bump(int32_t* value)
{
    *value += 1;
}

void pr_divide(int32_t value, int32_t divisor, int32_t* quotient, int32_t* remainder)
{
    *quotient = value / divisor;
    *remainder = value % divisor;
}

enum pr_status pr_step(int32_t count, int32_t* total)
{
    if (count < 0) {
        return PR_BAD;
    }

    *total = count + 1;
    return count == 0 ? PR_MORE : PR_OK;
}

int pr_io(int32_t mode)
{
    return mode == 0 ? PR_IO_OK : mode == 1 ? PR_IO_AGAIN : PR_IO_FAIL;
}

enum pr_status pr_check(int32_t value)
{
    return value < 0 ? PR_GONE : PR_OK;
}

int32_t pr_each(int32_t count, pr_visit visit, void* user)
{
    int32_t visited = 0;
    for (int32_t i = 0; i < count; i++) {
        visited++;
        if (visit(i, user)) {
            break;
        }
    }

    return visited;
}

void pr_say(pr_log log, void* user)
{
    log("hello", user);
}

void pr_list(void (*sink)(void* user, int count, const char* const* names), void* user)
{
    static const char* const names[] = { "a", "bb", "ccc" };
    sink(user, 3, names);
}

void pr_visit_vec(void (*visit)(pr_vec* vec, void* user), void* user)
{
    pr_vec vec = { 3.0f, 4.0f };
    visit(&vec, user);
}

int32_t pr_desc_size(const pr_desc* desc)
{
    return desc->kind == PR_KIND_DESC ? desc->size : -1;
}

float pr_vec_length(const pr_vec* vec)
{
    return vec->x + vec->y;
}

int32_t pr_weigh(const void* value, size_t size)
{
    const unsigned char* bytes = value;
    int32_t total = 0;
    for (size_t i = 0; i < size; i++) {
        total += bytes[i];
    }

    return total;
}

void* pr_slot(int32_t id)
{
    static int32_t cells[4];
    return id >= 0 && id < 4 ? &cells[id] : NULL;
}

int32_t pr_default(int32_t value, int32_t factor)
{
    return value * factor;
}

enum pr_status pr_colors(uint32_t* count, enum pr_color* colors)
{
    static const enum pr_color all[] = { PR_COLOR_RED, PR_COLOR_GREEN, PR_COLOR_BLUE };
    if (colors == NULL) {
        *count = 3;
        return PR_OK;
    }

    uint32_t copied = *count < 3 ? *count : 3;
    memcpy(colors, all, copied * sizeof(all[0]));
    *count = copied;
    return copied < 3 ? PR_MORE : PR_OK;
}

void pr_primes_list(uint32_t* count, int32_t* primes)
{
    if (primes == NULL) {
        *count = 4;
        return;
    }

    uint32_t copied = *count < 4 ? *count : 4;
    memcpy(primes, pr_primes, copied * sizeof(pr_primes[0]));
    *count = copied;
}

static int32_t native_side = NATIVE_AREA;

static int32_t native_area(pr_shape* self)
{
    (void)self;
    return native_side;
}

static enum pr_status native_resize(pr_shape* self, int32_t factor, int32_t* area)
{
    (void)self;
    if (factor <= 0) {
        return PR_BAD;
    }

    *area = native_side * factor;
    return PR_OK;
}

static int32_t native_describe(pr_shape* self, const char* label)
{
    (void)self;
    return (int32_t)strlen(label);
}

pr_shape* pr_shape_native(void)
{
    static pr_shape shape = { native_area, native_resize, native_describe, sizeof(pr_shape) };
    return &shape;
}

int32_t pr_shape_drive(pr_shape* shape)
{
    int32_t resized = 0;
    if (shape->resize(shape, SHAPE_AREA_LIMIT, &resized) != PR_OK) {
        return -1;
    }

    int has = offsetof(pr_shape, describe) + sizeof(shape->describe) <= shape->size && shape->describe;
    return resized + (has ? shape->describe(shape, "label") : 0) * 1000;
}

static int32_t sink_sum;

static void sink_put(void* context, int32_t value, int urgent)
{
    (void)context;
    sink_sum += urgent ? value * SINK_STEP : value;
}

static int32_t sink_flush(void* context)
{
    (void)context;
    return sink_sum;
}

const pr_sink_table* pr_sink_native(void)
{
    static const pr_sink_table table = { sink_put, sink_flush };
    return &table;
}

void* pr_sink_native_context(void)
{
    return &sink_sum;
}

int32_t pr_sink_native_sum(void)
{
    return sink_sum;
}

int32_t pr_sink_run(const pr_sink_table* table, void* context, int32_t count)
{
    for (int32_t i = 0; i < count; i++) {
        table->put(context, i, i % 2);
    }

    return table->flush ? table->flush(context) : -1;
}

typedef struct counted_source {
    pr_source base;
    int32_t position;
} counted_source;

static int32_t source_read(void* object)
{
    return ++((counted_source*)object)->position;
}

static int32_t source_rewind(void* object)
{
    ((counted_source*)object)->position = 0;
    return 1;
}

pr_source* pr_source_open(void)
{
    static const pr_source_table table = { source_read, source_rewind };
    static counted_source source = { { NULL }, 0 };
    source.base.table = &table;
    return &source.base;
}

int32_t pr_source_drain(pr_source* reader)
{
    int32_t total = 0;
    total += reader->table->read(reader);
    total += reader->table->read(reader);
    if (reader->table->rewind) {
        total += reader->table->rewind(reader) * 100;
    }

    total += reader->table->read(reader) * 1000;
    return total;
}

static int32_t logger_sum;

static void logger_write(void* ctx, int32_t value)
{
    *(int32_t*)ctx += value;
}

static int32_t logger_flush(void* ctx)
{
    return *(int32_t*)ctx * 10;
}

pr_logger* pr_logger_native(void)
{
    static pr_logger logger = { &logger_sum, logger_write, logger_flush };
    return &logger;
}

int32_t pr_logger_native_sum(void)
{
    return logger_sum;
}

int32_t pr_logger_drive(pr_logger* logger)
{
    logger->write(logger->ctx, 4);
    logger->write(logger->ctx, 2);
    return logger->flush ? logger->flush(logger->ctx) : -1;
}

void pr_holder_make(pr_holder* made)
{
    made->shape = pr_shape_native();
    made->tag = NATIVE_AREA;
}

static int32_t stream_advance(pr_stream* self, int32_t count)
{
    self->position += count;
    return (int32_t)self->position;
}

void pr_stream_open(pr_stream* stream)
{
    stream->position = DESC_TAIL;
    stream->advance = stream_advance;
}

int32_t pr_node_run(const pr_node* node, pr_node_ctx* ctx)
{
    int32_t result = node->update(node->user, ctx, 3);
    if (node->finish) {
        node->finish(node->user);
    }

    return result;
}

void pr_node_blank(pr_node* node)
{
    static uint64_t own[8];
    node->name = "blank";
    node->update = NULL;
    node->finish = NULL;
    node->user = own;
}

int32_t pr_group_emit(const pr_group* group, int32_t value)
{
    int32_t result = group->boot(group->user);
    for (int32_t i = 0; i < group->handler_count; i++) {
        group->handlers[i].on(group->user, value);
    }

    return result;
}

static void* registry_mine;

static pr_source* registry_source(void)
{
    static const pr_source_table table = { source_read, source_rewind };
    static counted_source source = { { NULL }, 0 };
    source.base.table = &table;
    return &source.base;
}

void* pr_registry_get(const char* name)
{
    if (strcmp(name, "shape") == 0) {
        return pr_shape_native();
    }

    if (strcmp(name, "source") == 0) {
        return registry_source();
    }

    return strcmp(name, "mine") == 0 ? registry_mine : NULL;
}

void pr_registry_put(const char* name, void* table)
{
    (void)name;
    registry_mine = table;
}

enum pr_status pr_registry_find(const char* name, void** out)
{
    *out = pr_registry_get(name);
    return *out ? PR_OK : PR_GONE;
}

enum { HUB_HOOKS = 4, WATCH_SLOTS = 4 };

struct pr_hub {
    pr_hook hooks[HUB_HOOKS];
    void* users[HUB_HOOKS];
    int count;
};

pr_hub* pr_hub_new(void)
{
    return calloc(1, sizeof(pr_hub));
}

void pr_hub_free(pr_hub* hub)
{
    free(hub);
}

void pr_hub_on(pr_hub* hub, pr_hook hook, void* user)
{
    if (hub->count < HUB_HOOKS) {
        hub->hooks[hub->count] = hook;
        hub->users[hub->count] = user;
        hub->count++;
    }
}

void pr_hub_emit(pr_hub* hub, int32_t value)
{
    for (int i = 0; i < hub->count; i++) {
        hub->hooks[i](value, hub->users[i]);
    }
}

#define DEFERRED_BYTES 64

static pr_watch deferred;
static _Alignas(max_align_t) unsigned char deferred_user[DEFERRED_BYTES];
static pr_watch logger;
static void* logger_user;

void pr_defer(pr_watch watch, void* user, int32_t size)
{
    if (size > DEFERRED_BYTES) {
        abort();
    }

    deferred = watch;
    memcpy(deferred_user, user, (size_t)size);
    memset(user, 0, (size_t)size);
}

int32_t pr_defer_run(int32_t value)
{
    return deferred == NULL ? -1 : deferred(value, deferred_user);
}

void pr_set_log(pr_watch watch, void* user)
{
    logger = watch;
    logger_user = user;
}

int32_t pr_log_value(int32_t value)
{
    return logger == NULL ? -1 : logger(value, logger_user);
}

static pr_watch watches[WATCH_SLOTS];
static void* watch_users[WATCH_SLOTS];

void pr_watch_set(int32_t slot, pr_watch watch, void* user)
{
    watches[slot] = watch;
    watch_users[slot] = user;
}

void pr_watch_clear(int32_t slot)
{
    watches[slot] = NULL;
    watch_users[slot] = NULL;
}

int32_t pr_watch_fire(int32_t slot, int32_t value)
{
    return watches[slot] ? watches[slot](value, watch_users[slot]) : -1;
}

int pr_format(char* buffer, size_t size, const char* format, ...)
{
    (void)buffer;
    (void)size;
    (void)format;
    return 0;
}

void pr_keep(pr_vec* vec)
{
    (void)vec;
}

int pr_hidden_call(void)
{
    return 1;
}

int32_t pr_dup_first(void)
{
    return 1;
}

int32_t pr_dup_second(void)
{
    return 2;
}

int32_t* pr_raw_cursor(void)
{
    return &pr_global_counter;
}

void pr_paint(const enum pr_color* source, enum pr_color* target, size_t count)
{
    for (size_t i = 0; i < count; i++) {
        target[i] = (enum pr_color)((source[i] + 1) % COLOR_COUNT);
    }
}

int32_t pr_palette_sum(const pr_palette* palette)
{
    int32_t sum = 0;
    for (size_t i = 0; i < palette->count; i++) {
        sum += palette->colors[i];
    }

    return sum;
}

int32_t pr_tint_drive(pr_tinter* tinter)
{
    static const enum pr_color colors[] = { PR_COLOR_GREEN, PR_COLOR_BLUE };
    return tinter->tint(tinter, colors, 2);
}

static void teller_tell(pr_teller* self, pr_log log, void* user)
{
    (void)self;
    log("told", user);
}

static void teller_hear(pr_teller* self, void (*listen)(const char* word, void* user), void* user)
{
    (void)self;
    listen("heard", user);
}

pr_teller* pr_teller_native(void)
{
    static pr_teller teller = { teller_tell, teller_hear };
    return &teller;
}

void pr_relay(pr_log fn, void* user)
{
    fn("relayed", user);
}

int32_t pr_t_read(const pr_t* source)
{
    return source->value;
}

struct job {
    pr_done done;
    void* user;
    enum pr_job_state state;
};

struct batch {
    int32_t count;
    pr_body body;
    pr_done done;
    void* user;
};

struct worker {
    const struct batch* batch;
    int32_t first;
};

static struct job jobs[JOB_LIMIT];
static pthread_t batches[BATCH_LIMIT];
static int batch_count;

static void* job_finish(void* argument)
{
    const struct job* job = argument;
    job->done(job->state, job->user);
    return NULL;
}

static void job_complete(struct job job)
{
    pthread_t thread;
    pthread_create(&thread, NULL, job_finish, &job);
    pthread_join(thread, NULL);
}

enum pr_status pr_submit(int32_t job, pr_done done, void* user)
{
    if (job < 0 || job >= JOB_LIMIT || jobs[job].done) {
        return PR_BAD;
    }

    struct job submitted = { done, user, PR_JOB_DONE };
    if (job % 2 == 0) {
        job_complete(submitted);
    } else {
        jobs[job] = submitted;
    }

    return PR_OK;
}

static void job_end(int32_t job, enum pr_job_state state)
{
    struct job ended = jobs[job];
    if (!ended.done) {
        return;
    }

    jobs[job].done = NULL;
    ended.state = state;
    job_complete(ended);
}

void pr_job_cancel(int32_t job)
{
    job_end(job, PR_JOB_CANCELLED);
}

void pr_jobs_run(void)
{
    for (int32_t job = 0; job < JOB_LIMIT; job++) {
        job_end(job, PR_JOB_DONE);
    }
}

static void* worker_run(void* argument)
{
    const struct worker* worker = argument;
    for (int32_t item = worker->first; item < worker->batch->count; item += WORKER_COUNT) {
        worker->batch->body(item, worker->batch->user);
    }

    return NULL;
}

static void* batch_run(void* argument)
{
    struct batch* batch = argument;
    pthread_t threads[WORKER_COUNT];
    struct worker workers[WORKER_COUNT];
    for (int i = 0; i < WORKER_COUNT; i++) {
        workers[i] = (struct worker){ batch, i };
        pthread_create(&threads[i], NULL, worker_run, &workers[i]);
    }

    for (int i = 0; i < WORKER_COUNT; i++) {
        pthread_join(threads[i], NULL);
    }

    batch->done(PR_JOB_DONE, batch->user);
    free(batch);
    return NULL;
}

void pr_for_each(int32_t count, pr_body body, pr_done done, void* user)
{
    if (batch_count == BATCH_LIMIT) {
        pr_jobs_wait();
    }

    struct batch* batch = malloc(sizeof(struct batch));
    *batch = (struct batch){ count, body, done, user };
    pthread_create(&batches[batch_count], NULL, batch_run, batch);
    batch_count++;
}

void pr_jobs_wait(void)
{
    for (int i = 0; i < batch_count; i++) {
        pthread_join(batches[i], NULL);
    }

    batch_count = 0;
}

static enum pr_status pool_submit(pr_pool* self, int32_t job, pr_done done, void* user)
{
    (void)self;
    return pr_submit(job, done, user);
}

static void pool_for_each(pr_pool* self, int32_t count, pr_body body, pr_done done, void* user)
{
    (void)self;
    pr_for_each(count, body, done, user);
}

pr_pool* pr_pool_native(void)
{
    static pr_pool pool = { pool_submit, pool_for_each };
    return &pool;
}

#define VAULT_CELLS 2
#define VAULT_MARKS 3
#define VAULT_POKED 9
#define TENS 10
#define GALLERY_LENT 4
#define STALL_LENT 4
#define VAULT_WRITTEN 7.0f
#define VAULT_ABSENT (-1)
#define VAULT_SCALE 100

static pr_vec vault_cells[VAULT_CELLS] = { { 1.0f, 2.0f }, { 3.0f, 4.0f } };

static pr_vec* vault_at(pr_vault* self, int32_t index)
{
    (void)self;
    return &vault_cells[index];
}

static const pr_vec* vault_first(pr_vault* self)
{
    (void)self;
    return &vault_cells[0];
}

static int32_t vault_weigh(pr_vault* self, const pr_vec* vec)
{
    (void)self;
    return pr_vec_sum(vec);
}

static const int32_t vault_marks[VAULT_MARKS] = { 2, 3, 5 };

const int32_t* pr_vault_marks(uint32_t* count)
{
    *count = VAULT_MARKS;
    return vault_marks;
}

const void* pr_vault_blob(uint32_t* count)
{
    *count = 0;
    return NULL;
}

pr_vec* pr_vault_row(uint32_t count)
{
    return count ? vault_cells : NULL;
}

static const int32_t* vault_ids(pr_vault* self, uint32_t* count)
{
    (void)self;
    return pr_vault_marks(count);
}

static pr_vec* vault_row(pr_vault* self, int32_t count)
{
    (void)self;
    return pr_vault_row((uint32_t)count);
}

int32_t pr_vault_total(pr_vault* vault)
{
    uint32_t count = 0;
    const int32_t* ids = vault->ids(vault, &count);
    int32_t total = 0;
    for (uint32_t i = 0; i < count; i++)
        total += ids[i];
    return total * VAULT_SCALE + (int32_t)vault->cells(vault, VAULT_CELLS)[1].x;
}

static void vault_poke(pr_vault* self, void* data)
{
    (void)self;
    *(int32_t*)data = VAULT_POKED;
}

static int32_t vault_peek(pr_vault* self, const void* data)
{
    (void)self;
    return *(const int32_t*)data;
}

int32_t pr_vault_touch(pr_vault* vault)
{
    int32_t cell = 0;
    vault->poke(vault, &cell);
    return cell * VAULT_SCALE + vault->peek(vault, &cell);
}

pr_vault* pr_vault_native(void)
{
    static pr_vault vault = { vault_at, vault_first, vault_weigh, vault_ids, vault_row, vault_poke, vault_peek };
    return &vault;
}

int32_t pr_vault_drive(pr_vault* vault)
{
    vault->at(vault, 1)->y = VAULT_WRITTEN;
    return (int32_t)(vault->first(vault)->x + vault->at(vault, 1)->y);
}

int32_t pr_vec_sum(const pr_vec* vec)
{
    return vec ? (int32_t)(vec->x + vec->y) : VAULT_ABSENT;
}

int32_t pr_vault_weigh(pr_vault* vault)
{
    pr_vec given = { 2.0f, 3.0f };
    return vault->weigh(vault, &given) * VAULT_SCALE + vault->weigh(vault, NULL);
}

pr_vec* pr_vec_origin(void)
{
    static pr_vec origin;
    return &origin;
}

const pr_vec* pr_vec_unit(void)
{
    static const pr_vec unit = { 1.0f, 1.0f };
    return &unit;
}

pr_vec* pr_vec_find(int32_t id)
{
    return id >= 0 && id < VAULT_CELLS ? &vault_cells[id] : NULL;
}

void pr_vault_name(const char** name)
{
    *name = "vault";
}

enum pr_status pr_vault_title(int32_t id, const char** title)
{
    *title = id > 0 ? "title" : NULL;
    return id < 0 ? PR_BAD : PR_OK;
}

static void depot_label(pr_depot* self, const char** label)
{
    (void)self;
    *label = "depot";
}

struct pr_ticket {
    int32_t taken;
};

struct pr_coin {
    int32_t minted;
};

static int32_t depot_lent;

int32_t pr_depot_lent(void)
{
    return depot_lent;
}

static pr_ticket* depot_take(pr_depot* self)
{
    static pr_ticket ticket;
    (void)self;
    depot_lent++;
    return &ticket;
}

static void depot_drop(pr_depot* self, pr_ticket* ticket)
{
    (void)self;
    (void)ticket;
    depot_lent--;
}

static enum pr_status depot_mint(pr_depot* self, pr_coin** coin)
{
    static pr_coin minted;
    (void)self;
    depot_lent++;
    *coin = &minted;
    return PR_OK;
}

static enum pr_status depot_melt(pr_depot* self, pr_coin* coin)
{
    (void)self;
    (void)coin;
    depot_lent--;
    return PR_OK;
}

pr_depot* pr_depot_native(void)
{
    static pr_depot depot = { depot_label, depot_take, depot_drop, depot_mint, depot_melt };
    return &depot;
}

void pr_vault_lend(void** data)
{
    *data = vault_cells;
}

enum pr_status pr_vault_borrow(int32_t id, void** data)
{
    pr_vault_lend(data);
    return id < 0 ? PR_BAD : PR_OK;
}

static void lender_lend(pr_lender* self, void** data)
{
    (void)self;
    pr_vault_lend(data);
}

static enum pr_status lender_borrow(pr_lender* self, int32_t id, void** data)
{
    (void)self;
    return pr_vault_borrow(id, data);
}

pr_lender* pr_lender_native(void)
{
    static pr_lender lender = { lender_lend, lender_borrow };
    return &lender;
}

int32_t pr_lender_read(pr_lender* lender)
{
    void* lent = NULL;
    void* borrowed = NULL;
    lender->lend(lender, &lent);
    if (lender->borrow(lender, 0, &borrowed) != PR_OK)
        return VAULT_ABSENT;
    return (int32_t)(((pr_vec*)lent)->x * VAULT_SCALE + ((pr_vec*)borrowed)->y);
}

int32_t pr_vault_sum(pr_vault* const* vaults, uint32_t count)
{
    int32_t total = 0;
    for (uint32_t i = 0; i < count; i++)
        total += (int32_t)vaults[i]->first(vaults[i])->x;
    return total;
}

static int32_t gallery_sum(pr_gallery* self, pr_vault* const* vaults, uint32_t count)
{
    (void)self;
    return pr_vault_sum(vaults, count);
}

int32_t pr_gallery_drive(pr_gallery* gallery)
{
    pr_vault* vaults[] = { pr_vault_native(), pr_vault_native() };
    return gallery->sum(gallery, vaults, 2) * VAULT_SCALE + gallery->sum(gallery, NULL, 0);
}

struct pr_badge {
    int32_t mark;
};

static int32_t badges_out;

int32_t pr_badges_out(void)
{
    return badges_out;
}

static pr_badge* gallery_take(pr_gallery* self)
{
    static pr_badge badge;
    (void)self;
    badges_out++;
    return &badge;
}

static void gallery_drop(pr_gallery* self, pr_badge* badge)
{
    (void)self;
    (void)badge;
    badges_out--;
}

static const int32_t* gallery_ids(pr_gallery* self, uint32_t* count)
{
    (void)self;
    return pr_vault_marks(count);
}

static pr_vec* gallery_first(pr_gallery* self)
{
    (void)self;
    return &vault_cells[0];
}

static void gallery_lend(pr_gallery* self, void** data)
{
    static int32_t lent = GALLERY_LENT;
    (void)self;
    *data = &lent;
}

pr_gallery* pr_gallery_native(void)
{
    static pr_gallery gallery = { gallery_sum, gallery_take, gallery_drop, gallery_ids, gallery_first, gallery_lend };
    return &gallery;
}

int32_t pr_gallery_use(pr_gallery* gallery)
{
    uint32_t count = 0;
    const int32_t* ids = gallery->ids(gallery, &count);
    int32_t total = 0;
    void* lent = NULL;
    gallery->drop(gallery, gallery->take(gallery));
    for (uint32_t i = 0; i < count; i++)
        total += ids[i];
    gallery->lend(gallery, &lent);
    return total * VAULT_SCALE + (int32_t)gallery->first(gallery)->x * TENS + *(const int32_t*)lent;
}

struct pr_stamp {
    int32_t mark;
};

static int32_t stamps_out;

int32_t pr_stamps_out(void)
{
    return stamps_out;
}

static pr_stamp* stall_take(pr_stall* self)
{
    static pr_stamp stamp;
    (void)self;
    stamps_out++;
    return &stamp;
}

static void stall_drop(pr_stall* self, pr_stamp* stamp)
{
    (void)self;
    (void)stamp;
    stamps_out--;
}

static const int32_t* stall_ids(pr_stall* self, uint32_t* count)
{
    (void)self;
    return pr_vault_marks(count);
}

static pr_vec* stall_first(pr_stall* self)
{
    (void)self;
    return &vault_cells[0];
}

static void stall_lend(pr_stall* self, void** data)
{
    static int32_t lent = STALL_LENT;
    (void)self;
    *data = &lent;
}

pr_stall* pr_stall_native(void)
{
    static pr_stall stall = { stall_take, stall_drop, stall_ids, stall_first, stall_lend };
    return &stall;
}

int32_t pr_stall_use(pr_stall* stall)
{
    uint32_t count = 0;
    const int32_t* ids = stall->ids(stall, &count);
    int32_t total = 0;
    void* lent = NULL;
    stall->drop(stall, stall->take(stall));
    for (uint32_t i = 0; i < count; i++)
        total += ids[i];
    stall->lend(stall, &lent);
    return total * VAULT_SCALE + (int32_t)stall->first(stall)->x * TENS + *(const int32_t*)lent;
}

pr_gaps* pr_gaps_native(void)
{
    static pr_gaps gaps;
    return &gaps;
}

int32_t pr_sheet_sum(const pr_sheet* sheet)
{
    return (int32_t)(sheet->bytes * 1000 + sheet->one.size * 100 + sheet->two[0].size * 10 + sheet->two[1].size) + sheet->one.value;
}

int32_t pr_sized_value(pr_sized sized)
{
    return (int32_t)sized.size * 100 + sized.value;
}

int32_t pr_sized_or(const pr_sized* sized)
{
    return sized ? pr_sized_value(*sized) : -1;
}

pr_sized pr_sized_given(void)
{
    pr_sized given = { 99, 1 };
    return given;
}

void pr_sized_write(pr_sized* out)
{
    out->size = 77;
    out->value = 2;
}

void pr_sized_edit(pr_sized* sized)
{
    sized->value += 1;
}

int32_t pr_sized_total(const pr_sized* sized, uint32_t count)
{
    return count ? sized[0].value : 0;
}

static const pr_row rows[] = { { 10 }, { 20 }, { 30 } };
static const pr_row* const row_pointers[] = { &rows[0], &rows[1], &rows[2] };
static pr_peg pegs[] = { { 1 }, { 2 } };
static pr_peg* const peg_pointers[] = { &pegs[0], &pegs[1] };

const pr_row* const* pr_row_list(uint32_t* count)
{
    *count = 3;
    return row_pointers;
}

const pr_row* const* pr_row_first(uint32_t count)
{
    (void)count;
    return row_pointers;
}

const pr_row* const* pr_row_none(uint32_t* count)
{
    *count = 3;
    return NULL;
}

void pr_row_fill(const pr_row* const** out, size_t* count)
{
    *out = row_pointers;
    *count = 2;
}

enum pr_status pr_row_query(int32_t fail, const pr_row* const** out, uint32_t* count)
{
    if (fail)
        return PR_BAD;
    *out = row_pointers;
    *count = 3;
    return PR_OK;
}

pr_peg* const* pr_peg_list(uint32_t* count)
{
    *count = 2;
    return peg_pointers;
}

int32_t pr_row_take(const pr_row* const* list, uint32_t count)
{
    return count ? list[0]->key : 0;
}

int32_t pr_grower_drive(pr_grower* grower)
{
    const unsigned long older = offsetof(pr_grown, second);
    const unsigned long newer = sizeof(pr_grown) + 40;
    pr_grown kept = { older, -1, -7 };
    grower->fill(grower, &kept);
    if (kept.size != older || kept.first != 5 || kept.second != -7)
        return 1;
    kept.first = -1;
    if (grower->query(grower, 0, &kept) != PR_OK || kept.size != older || kept.first != 5 || kept.second != -7)
        return 2;
    if (grower->query(grower, 1, &kept) != PR_BAD || kept.size != older || kept.first != 0 || kept.second != -7)
        return 3;
    pr_grown longer = { newer, -1, -7 };
    grower->fill(grower, &longer);
    if (longer.size != newer || longer.first != 5 || longer.second != 6)
        return 4;
    pr_grown empty = { 0, -1, -7 };
    grower->fill(grower, &empty);
    return empty.size == 0 && empty.first == -1 && empty.second == -7 ? 0 : 5;
}

static pr_row open_rows[] = { { 5 }, { 6 } };
static pr_row* const open_row_pointers[] = { &open_rows[0], &open_rows[1] };

pr_row* const* pr_row_writable(uint32_t* count)
{
    *count = 2;
    return open_row_pointers;
}

static int32_t grown_visited;

int32_t pr_grown_visit(pr_grown_fill fill, void* user)
{
    const unsigned long older = offsetof(pr_grown, second);
    pr_grown kept = { older, -1, -7 };
    fill(user, &kept);
    grown_visited = kept.size == older && kept.second == -7 ? kept.first : -1;
    return grown_visited;
}

int32_t pr_grown_visited(void)
{
    return grown_visited;
}

static int pr_grown_is(const pr_grown* grown, unsigned long size, int32_t first, int32_t second)
{
    return grown->size == size && grown->first == first && grown->second == second;
}

int32_t pr_nest_drive(pr_grower* grower)
{
    const unsigned long older = offsetof(pr_grown, second);
    const pr_grown declared = { older, -1, -7 };
    pr_nest whole = { sizeof(pr_nest), declared, { declared, declared }, -9 };
    grower->nest(grower, &whole);
    if (whole.size != sizeof(pr_nest) || whole.tail != 3)
        return 1;
    if (!pr_grown_is(&whole.inner, older, 5, -7) || !pr_grown_is(&whole.pair[0], older, 5, -7)
        || !pr_grown_is(&whole.pair[1], older, 5, -7))
        return 2;
    const unsigned long cut = offsetof(pr_nest, pair);
    pr_nest early = { cut, declared, { declared, declared }, -9 };
    grower->nest(grower, &early);
    if (early.size != cut || early.tail != -9 || !pr_grown_is(&early.inner, older, 5, -7)
        || !pr_grown_is(&early.pair[0], older, -1, -7) || !pr_grown_is(&early.pair[1], older, -1, -7))
        return 3;
    pr_hold held = { declared, -9 };
    grower->hold(grower, &held);
    return held.tail == 3 && pr_grown_is(&held.inner, older, 5, -7) ? 0 : 4;
}

int32_t pr_grown_take(pr_grown_give give, void* user)
{
    const pr_grown given = give(user);
    return pr_grown_is(&given, sizeof(pr_grown), 5, 6) ? 0 : 1;
}

int32_t pr_make_drive(pr_grower* grower)
{
    const pr_grown made = grower->make(grower);
    if (!pr_grown_is(&made, sizeof(pr_grown), 5, 6))
        return 1;
    const pr_hold held = grower->held(grower);
    return held.tail == 3 && pr_grown_is(&held.inner, sizeof(pr_grown), 5, 6) ? 0 : 2;
}
